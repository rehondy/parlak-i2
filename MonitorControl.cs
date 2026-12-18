using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Open fresh handles for each request. The mapping can change on unplug or resume.
static class MonitorControl
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Physical
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
    }

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("dxva2.dll")]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll")]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] Physical[] monitors);
    [DllImport("dxva2.dll")]
    static extern bool DestroyPhysicalMonitor(IntPtr monitor);
    [DllImport("dxva2.dll")]
    static extern bool GetMonitorBrightness(IntPtr handle, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")]
    static extern bool SetMonitorBrightness(IntPtr handle, uint value);
    [DllImport("dxva2.dll")]
    static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr handle, byte code, IntPtr type, out uint value, out uint max);
    [DllImport("dxva2.dll")]
    static extern bool SetVCPFeature(IntPtr handle, byte code, uint value);
    public enum Kind
    {
        Pending,
        Ddc,
        Vcp,
        Internal,
        Shade
    }

    public sealed class Result
    {
        public Kind Type;
        public int Value;
        public Result(Kind type, int value)
        {
            Type = type;
            Value = value;
        }
    }

    static string Instance(string deviceId)
    {
        var parts = deviceId.Split('#');
        return parts.Length < 3 ? "" : @"DISPLAY\" + parts[1] + @"\" + parts[2];
    }

    public static string Model(string deviceId, string fallback)
    {
        string instance = Instance(deviceId);
        if (instance == "")
            return fallback;
        try
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + instance + @"\Device Parameters"))
            {
                var edid = key == null ? null : key.GetValue("EDID") as byte[];
                if (edid != null && edid.Length >= 128)
                {
                    for (int i = 54; i <= 108; i += 18)
                    {
                        if (edid[i] != 0 || edid[i + 1] != 0 || edid[i + 3] != 0xfc)
                            continue;
                        string model = Encoding.ASCII.GetString(edid, i + 5, 13).Trim('\0', ' ', '\n', '\r');
                        if (model.Length > 0 && model.All(c => c >= 32 && c < 127))
                            return model;
                    }
                }
            }
        }
        catch (Exception)
        {
        }

        return instance.Split('\\')[1];
    }

    public static int Percent(uint min, uint current, uint max)
    {
        if (max <= min || current < min || current > max)
            return -1;
        return (int)Math.Round(100.0 * (current - min) / (max - min));
    }

    public static uint Raw(uint min, uint max, int value)
    {
        return min + (uint)Math.Round((max - min) * (Math.Max(0, Math.Min(100, value)) / 100.0));
    }

    // Do not target a mirrored group when a single physical screen cannot be identified.
    static Result External(Display d, Kind request, int value)
    {
        Rectangle r = d.Screen.Bounds;
        IntPtr monitor = MonitorFromPoint(new Point(r.Left + r.Width / 2, r.Top + r.Height / 2), 0);
        uint count;
        if (monitor == IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out count) || count != 1)
            return null;
        var devices = new Physical[1];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, 1, devices))
            return null;
        IntPtr h = devices[0].Handle;
        try
        {
            uint min, current, max;
            if (request == Kind.Pending || request == Kind.Ddc)
            {
                if (GetMonitorBrightness(h, out min, out current, out max) && Percent(min, current, max) >= 0)
                {
                    if (request == Kind.Pending)
                        return new Result(Kind.Ddc, Percent(min, current, max));
                    if (!d.Current() || !SetMonitorBrightness(h, Raw(min, max, value)))
                        return null;
                    return new Result(Kind.Ddc, value);
                }
            }

            if (request == Kind.Pending || request == Kind.Vcp)
            {
                if (GetVCPFeatureAndVCPFeatureReply(h, 0x10, IntPtr.Zero, out current, out max) && Percent(0, current, max) >= 0)
                {
                    if (request == Kind.Pending)
                        return new Result(Kind.Vcp, Percent(0, current, max));
                    if (!d.Current() || !SetVCPFeature(h, 0x10, Raw(0, max, value)))
                        return null;
                    return new Result(Kind.Vcp, value);
                }
            }

            return null;
        }
        finally
        {
            DestroyPhysicalMonitor(h);
        }
    }

    static Result Laptop(Display d, int value)
    {
        string key = Instance(d.Id);
        if (key == "")
            return null;
        string name = value < 0 ? "WmiMonitorBrightness" : "WmiMonitorBrightnessMethods";
        using (var search = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM " + name + " WHERE Active=True"))
        using (var items = search.Get())
        {
            foreach (ManagementObject item in items)
                using (item)
                {
                    string id = Convert.ToString(item["InstanceName"]);
                    if (!id.StartsWith(key + "_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (value < 0)
                        return new Result(Kind.Internal, Convert.ToInt32(item["CurrentBrightness"]));
                    if (!d.Current())
                        return null;
                    object result = item.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)value });
                    if (Convert.ToUInt32(result) == 0)
                        return new Result(Kind.Internal, value);
                }
        }

        return null;
    }

    static readonly object Hardware = new object ();
    public static Result Run(Display d, Kind kind, int value)
    {
        lock (Hardware)
        {
            if (!d.Current())
                return null;
            if (kind == Kind.Pending || kind == Kind.Internal)
            {
                try
                {
                    Result result = Laptop(d, value);
                    if (result != null)
                        return result;
                }
                catch (Exception)
                {
                }
            }

            if (kind != Kind.Internal)
            {
                try
                {
                    return External(d, kind, value);
                }
                catch (Exception)
                {
                }
            }

            return null;
        }
    }
}
