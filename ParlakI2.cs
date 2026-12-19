using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: System.Reflection.AssemblyTitle("parlak i2")]
[assembly: System.Reflection.AssemblyProduct("parlak i2")]
[assembly: System.Reflection.AssemblyVersion("1.6.0.0")]
class Native
{
    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateDC(string driver, string device, string output, IntPtr config);
    [DllImport("gdi32.dll")]
    static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] data);
    [DllImport("gdi32.dll")]
    static extern bool SetDeviceGammaRamp(IntPtr dc, [In] ushort[] data);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Device
    {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string description;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string key;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool EnumDisplayDevices(string dev, int i, ref Device d, int flags);
    public static string Identity(string dev)
    {
        Device d = new Device();
        d.size = Marshal.SizeOf(d);
        return EnumDisplayDevices(dev, 0, ref d, 1) ? d.id : dev;
    }

    public static ushort[] Read(string dev)
    {
        IntPtr h = CreateDC("DISPLAY", dev, null, IntPtr.Zero);
        if (h == IntPtr.Zero)
            return null;
        try
        {
            ushort[] a = new ushort[768];
            return GetDeviceGammaRamp(h, a) && a[255] > 10000 && a[511] > 10000 && a[767] > 10000 ? a : null;
        }
        finally
        {
            DeleteDC(h);
        }
    }

    public static bool Write(string dev, ushort[] a)
    {
        IntPtr h = CreateDC("DISPLAY", dev, null, IntPtr.Zero);
        if (h == IntPtr.Zero)
            return false;
        try
        {
            return SetDeviceGammaRamp(h, a);
        }
        finally
        {
            DeleteDC(h);
        }
    }

    public static bool Same(ushort[] a, ushort[] b)
    {
        if (a == null || b == null)
            return false;
        for (int i = 0; i < 768; i++)
            if (Math.Abs(a[i] - b[i]) > 350)
                return false;
        return true;
    }

    public static ushort[] Warm(ushort[] src, int amount)
    {
        ushort[] a = (ushort[])src.Clone();
        double t = amount / 100.0;
        for (int i = 256; i < 768; i++)
            a[i] = (ushort)Math.Round(src[i] * (1 - t * (i < 512 ? .225 : .47)));
        return a;
    }
}

class Shade : Form
{
    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }

    public Shade(Rectangle bounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = bounds;
        TopMost = true;
        BackColor = Color.FromArgb(255, 121, 12);
        Opacity = 0;
    }
}

class Pref
{
    public int Power = 50, Mode = 0, Begin = 21, End = 7;
    public bool Night(int hour)
    {
        return Begin < End ? hour >= Begin && hour < End : hour >= Begin || hour < End;
    }

    public bool Active()
    {
        return Mode == 1;
    }
}

class Display
{
    public Screen Screen;
    public string Id, Name, Number;
    public int Brightness = -1;
    public Pref P = new Pref();
    public ushort[] Original, Last;
    public Shade Filter;
    public int Applied = 0;
    public string Status = "";
    public Display(Screen s)
    {
        Screen = s;
        Id = Native.Identity(s.DeviceName);
        Number = Regex.Match(s.DeviceName, @"\d+$").Value;
        Name = MonitorControl.Model(Id, "Monitör " + Number);
    }

    public void MoveTo(Screen screen)
    {
        Screen = screen;
        if (Filter != null && Filter.Bounds != screen.Bounds) Filter.Bounds = screen.Bounds;
        if (Dimmer != null && Dimmer.Bounds != screen.Bounds) Dimmer.Bounds = screen.Bounds;
    }

    public MonitorControl.Kind Driver;
    public Shade Dimmer;
    public void Dim(int percent)
    {
        Brightness = percent;
        if (percent == 100)
        {
            if (Dimmer != null)
            {
                Dimmer.Dispose();
                Dimmer = null;
            }

            return;
        }

        if (Dimmer == null)
        {
            Dimmer = new Shade(Screen.Bounds);
            Dimmer.BackColor = Color.Black;
            Dimmer.Show();
        }

        Dimmer.Opacity = (100 - percent) * 0.008;
    }

    public void Release()
    {
        Restore();
        Dim(100);
    }

    string Dev
    {
        get
        {
            return Screen.DeviceName;
        }
    }

    public bool Current()
    {
        return Native.Identity(Dev) == Id;
    }

    public void Restore()
    {
        if (Filter != null)
        {
            Filter.Close();
            Filter.Dispose();
            Filter = null;
        }

        if (Last != null && Current() && Native.Same(Native.Read(Dev), Last))
            Native.Write(Dev, Original);
        Original = Last = null;
        Applied = 0;
    }

    public void Apply(bool verify = false)
    {
        int a = P.Active() ? P.Power : 0;
        if (a == Applied && (!verify || Last == null))
            return;
        if (a == 0)
        {
            Restore();
            return;
        }

        if (!Current())
            return;
        if (Filter == null)
        {
            var current = Native.Read(Dev);
            // A mode switch can temporarily make the gamma table unreadable.
            // Never discard our baseline or add an overlay on top of an unknown ramp.
            if (Last != null && current == null)
                return;
            if (a == Applied && Native.Same(current, Last))
                return;
            if (Last == null || !Native.Same(current, Last))
                Original = current;
            if (Original != null)
            {
                var desired = Native.Warm(Original, a);
                var others = Screen.AllScreens.Where(s => s.DeviceName != Dev).ToDictionary(s => s.DeviceName, s => Native.Read(s.DeviceName));
                bool ok = Native.Write(Dev, desired);
                var result = Native.Read(Dev);
                bool shared = others.Any(o => o.Value != null && !Native.Same(o.Value, Native.Read(o.Key)));
                if (ok && !shared && Native.Same(result, desired))
                {
                    Last = result;
                    Applied = a;
                    return;
                }

                if (shared || !Native.Same(result, Original))
                    Native.Write(Dev, Original);
                if (shared)
                    foreach (var o in others)
                        if (o.Value != null && !Native.Same(o.Value, Native.Read(o.Key)))
                            Native.Write(o.Key, o.Value);
            }

            Last = Original = null;
            Filter = new Shade(Screen.Bounds);
            Filter.Show();
        }

        Filter.Opacity = .30 * a / 100;
        Applied = a;
    }
}

static class Art
{
    public static Color C(int v)
    {
        return Color.FromArgb(255, (v >> 16) & 255, (v >> 8) & 255, v & 255);
    }

    public static Color Bg = C(0x11151D), Panel = C(0x1C2330), Text = C(0xF4F5F8), Muted = C(0xAAB7CB), Gold = C(0xFFBB78), Blue = C(0x8BBFFE), Rail = C(0x364255);
    public static Font F(float size, bool bold = false)
    {
        return new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static GraphicsPath Box(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        int d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Round(Graphics g, Rectangle r, int rad, Color c)
    {
        using (var b = new SolidBrush(c))
        using (var p = Box(r, rad))
            g.FillPath(b, p);
    }

    public static void Txt(Graphics g, string s, int x, int y, int w, int h, float size, Color col, bool bold = false, bool center = false)
    {
        using (var f = F(size, bold))
            TextRenderer.DrawText(g, s, f, new Rectangle(x, y, w, h), col, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
    }

    public static void Moon(Graphics g, int x, int y, int s, Color bg)
    {
        using (var b = new SolidBrush(Gold))
            g.FillEllipse(b, x, y, s, s);
        using (var b = new SolidBrush(bg))
            g.FillEllipse(b, x + s * .32f, y - s * .12f, s * .86f, s * .86f);
    }
}

class Chip : Button
{
    public bool Active;
    public Color Accent = Art.Gold, Ink = Art.Text;
    bool hover;
    public Chip(Control owner, string label, int x, int y, int w, int h, Action act)
    {
        Text = label;
        AccessibleName = label;
        Bounds = new Rectangle(x, y, w, h);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Click += delegate
        {
            act();
        };
        MouseEnter += delegate
        {
            hover = true;
            Invalidate();
        };
        MouseLeave += delegate
        {
            hover = false;
            Invalidate();
        };
        owner.Controls.Add(this);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent.BackColor);
        var r = ClientRectangle;
        r.Inflate(-1, -1);
        Art.Round(g, r, 9, Active ? Accent : hover ? Art.Rail : Art.C(0x2A3445));
        Art.Txt(g, Text, 0, 0, Width, Height, 14, Active ? Art.Bg : Ink, true, true);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, new Rectangle(5, 5, Width - 10, Height - 10));
    }
}

class Bar : Control
{
    public int Value;
    public bool Warm;
    public Action<int> Changed;
    public Bar(Control owner, int y, bool warm, int value)
    {
        Warm = warm;
        Value = value;
        Bounds = new Rectangle(21, y, 318, 34);
        TabStop = true;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        AccessibleName = warm ? "Gece ışığı şiddeti" : "Monitör parlaklığı";
        AccessibleRole = AccessibleRole.Slider;
        owner.Controls.Add(this);
    }

    public void Set(int val)
    {
        val = Math.Max(Warm ? 1 : 0, Math.Min(100, val));
        if (val != Value && Enabled)
        {
            Value = val;
            Invalidate();
            Changed(val);
        }
    }

    void MoveTo(int x)
    {
        Set((int)Math.Round((x - 11) * 100.0 / (Width - 22)));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            Focus();
            Capture = true;
            MoveTo(e.X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (Capture && e.Button == MouseButtons.Left)
            MoveTo(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        Capture = false;
    }

    protected override bool IsInputKey(Keys k)
    {
        return k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Right)
            Set(Value + 1);
        if (e.KeyCode == Keys.Left)
            Set(Value - 1);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Art.Panel);
        var r = new Rectangle(10, 13, Width - 20, 8);
        int x = 11 + (Width - 22) * Value / 100;
        Art.Round(g, r, 4, Art.Rail);
        if (!Enabled)
            return;
        if (Warm)
        {
            using (var b = new LinearGradientBrush(r, Art.C(0xDDEAFF), Art.C(0xFF8B3B), 0f))
            using (var p = Art.Box(r, 4))
                g.FillPath(b, p);
        }
        else if (x > 17)
            Art.Round(g, new Rectangle(10, 13, x - 9, 8), 4, Art.Blue);
        using (var b = new SolidBrush(Art.Panel))
            g.FillEllipse(b, x - 11, 6, 22, 22);
        g.FillEllipse(Brushes.White, x - 8, 9, 16, 16);
        if (Focused && ShowFocusCues)
            g.DrawEllipse(Pens.White, x - 11, 6, 22, 22);
    }
}

partial class Card : UserControl
{
    public Display D;
    public Bar heat, light;
    public Chip off, on;
    Chip[] levels;
    Timer delay = new Timer
    {
        Interval = 390
    };
    Timer color = new Timer
    {
        Interval = 60
    };
    Home home;
    public Card(Home h, Display d, int x)
    {
        D = d;
        home = h;
        BackColor = Art.Panel;
        DoubleBuffered = true;
        Bounds = new Rectangle(x, 143, 360, 536);
        off = new Chip(this, "Kapalı", 24, 99, 152, 37, delegate
        {
            Mode(0);
        });
        on = new Chip(this, "Açık", 184, 99, 152, 37, delegate
        {
            Mode(1);
        });
        AddScheduleControls();
        heat = new Bar(this, 185, true, D.P.Power);
        heat.Changed = delegate (int v)
        {
            D.P.Power = v;
            if (!D.P.Active())
                D.P.Mode = 1;
            UpdateState();
            if (!color.Enabled)
                color.Start();
        };
        color.Tick += delegate
        {
            color.Stop();
            Commit();
        };
        levels = new Chip[3];
        string[] names =
        {
            "Hafif",
            "Okuma",
            "Gece"
        };
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            levels[i] = new Chip(this, names[i], 24 + i * 106, 225, 100, 33, delegate
            {
                heat.Value = new[]
                {
                    25,
                    50,
                    85
                }[j];
                heat.Invalidate();
                D.P.Power = heat.Value;
                Mode(1);
            });
        }

        light = new Bar(this, 322, false, 100);
        light.Enabled = false;
        if (D.Brightness >= 0 && D.Driver != MonitorControl.Kind.Pending)
        {
            light.Value = D.Brightness;
            light.Enabled = true;
        }
        light.Changed = delegate (int v)
        {
            pendingMode = -1;
            delay.Stop();
            delay.Start();
            home.ManualEdit();
            Invalidate();
        };
        delay.Tick += delegate
        {
            delay.Stop();
            WriteLight();
        };
        UpdateState();
    }

    int request;
    bool busy;
    string DriverLabel()
    {
        if (!String.IsNullOrEmpty(D.Status))
            return D.Status;
        switch (D.Driver)
        {
            case MonitorControl.Kind.Ddc:
            case MonitorControl.Kind.Vcp:
                return "Monitör parlaklığı  ·  DDC/CI";
            case MonitorControl.Kind.Internal:
                return "Dahili ekran  ·  Windows";
            case MonitorControl.Kind.Shade:
                return "Yazılımla karartma  ·  %100 normal";
            default:
                return "Parlaklık desteği aranıyor…";
        }
    }

    // Keep potentially slow monitor calls off the UI thread.
    public async void Detect()
    {
        if (Home.Test || busy || delay.Enabled || light.Capture || D.Dimmer != null || IsDisposed)
            return;
        int ticket = ++request;
        busy = true;
        var result = await Task.Run(() => MonitorControl.Run(D, MonitorControl.Kind.Pending, -1));
        busy = false;
        if (IsDisposed || delay.Enabled || light.Capture) return;
        if (ticket != request && pendingMode < 0) return;
        if (result == null && D.Driver != MonitorControl.Kind.Pending) { FlushMode(); return; }
        D.Driver = result == null ? MonitorControl.Kind.Shade : result.Type;
        D.Brightness = result == null ? 100 : result.Value;
        D.Status = "";
        light.Value = D.Brightness;
        home.RememberBrightness(this);
        light.Enabled = true;
        FlushMode();
        home.UpdateSelection();
        Invalidate(true);
    }

    async void WriteLight()
    {
        int target = light.Value;
        if (Home.Test) { D.Brightness = target; return; }
        if (D.Driver == MonitorControl.Kind.Shade)
        {
            D.Dim(target);
            D.Status = "";
            Invalidate();
            return;
        }

        if (busy)
        {
            delay.Start();
            return;
        }

        int ticket = ++request;
        busy = true;
        var kind = D.Driver;
        var result = await Task.Run(delegate
        {
            var write = MonitorControl.Run(D, kind, target);
            if (write == null && kind == MonitorControl.Kind.Ddc)
                write = MonitorControl.Run(D, MonitorControl.Kind.Vcp, target);
            Thread.Sleep(200);
            var read = MonitorControl.Run(D, MonitorControl.Kind.Pending, -1);
            if (read != null && read.Value == D.Brightness && Math.Abs(target - read.Value) > 2)
            {
                Thread.Sleep(240);
                read = MonitorControl.Run(D, MonitorControl.Kind.Pending, -1);
            }

            return read;
        });
        busy = false;
        if (IsDisposed || FlushMode() || ticket != request || delay.Enabled || light.Capture)
            return;
        if (result == null || (result.Value == D.Brightness && Math.Abs(target - result.Value) > 2))
        {
            D.Driver = MonitorControl.Kind.Shade;
            D.Brightness = 100;
            light.Value = 100;
            D.Status = "Donanım yanıt vermedi · Yazılımla karart";
        }
        else
        {
            D.Brightness = result.Value;
            light.Value = result.Value;
            D.Status = Math.Abs(target - result.Value) > 2 ? "Ekranın bildirdiği değer gösteriliyor" : "";
        }

        home.UpdateSelection();
        Invalidate(true);
    }

    public void Mode(int mode)
    {
        D.P.Mode = mode;
        color.Stop();
        Commit();
    }

    void Commit()
    {
        if (!Home.Test) D.Apply();
        home.ManualEdit();
        home.Save();
        UpdateState();
    }

    public void UpdateState()
    {
        off.Active = D.P.Mode == 0;
        on.Active = D.P.Mode == 1;
        off.Accent = Art.C(0xD4DFEE);
        for (int i = 0; i < 3; i++)
            levels[i].Active = heat.Value == new[]
            {
                25,
                50,
                85
            }[i] && D.P.Active();
        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            delay.Dispose();
            color.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Art.Bg);
        Art.Round(g, ClientRectangle, 20, Art.Panel);
        var s = D.Screen;
        bool vert = s.Bounds.Height > s.Bounds.Width;
        bool active = D.P.Active();
        var tone = active ? Art.Gold : Art.Blue;
        var r = vert ? new Rectangle(33, 20, 32, 48) : new Rectangle(22, 26, 54, 35);
        Art.Round(g, r, 5, tone);
        r.Inflate(-3, -3);
        Art.Round(g, r, 3, Art.Panel);
        Art.Txt(g, D.Number, r.X, r.Y, r.Width, r.Height, 18, tone, true, true);
        Art.Round(g, new Rectangle(38, 71, 22, 3), 1, tone);
        Art.Txt(g, D.Name, 91, 16, 249, 30, 20, Art.Text, true);
        Art.Txt(g, (s.Primary ? "Ana ekran" : "Ek ekran") + "  ·  " + (vert ? "Dikey" : "Yatay") + "  ·  " + s.Bounds.Width + " × " + s.Bounds.Height, 91, 47, 255, 24, 13, Art.Muted);
        Art.Txt(g, "Gece ışığı", 25, 151, 200, 29, 17, Art.Text, true);
        Art.Txt(g, "%" + heat.Value, 273, 151, 66, 29, 18, Art.Gold, true, true);
        using (var pen = new Pen(Art.Rail))
        {
            g.DrawLine(pen, 25, 278, 335, 278);
            g.DrawLine(pen, 25, 390, 335, 390);
        }

        Art.Txt(g, "Parlaklık", 25, 289, 198, 29, 17, Art.Text, true);
        Art.Txt(g, light.Enabled ? "%" + light.Value : "—", 273, 289, 66, 29, 18, Art.Blue, true, true);
        Art.Txt(g, DriverLabel(), 25, 354, 313, 24, 13, Art.Muted);
        string txt = active ? (D.Filter != null ? "Etkin  ·  Renk katmanı" : "Gece ışığı etkin") : "Gece ışığı kapalı";
        using (var b = new SolidBrush(active ? Art.Gold : Art.Muted))
            g.FillEllipse(b, 26, 504, 8, 8);
        Art.Txt(g, txt, 43, 494, 290, 26, 14, active ? Art.Gold : Art.Muted);
    }
}

class LabelWindow : Form
{
    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }

    public LabelWindow(Display d)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        var b = d.Screen.Bounds;
        Bounds = new Rectangle(b.X + (b.Width - 360) / 2, b.Y + (b.Height - 140) / 2, 360, 140);
        BackColor = Art.Bg;
        Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Art.Gold, Font = Art.F(25, true), Text = "Ekran " + d.Number + Environment.NewLine + d.Name });
        var t = new Timer
        {
            Interval = 2000
        };
        t.Tick += delegate
        {
            t.Stop();
            t.Dispose();
            Close();
        };
        t.Start();
        Show();
    }
}

partial class Home : Form
{
    bool startHidden;

    // Run the normal form message loop, including session end and display events,
    // but suppress its first show when launched from the Windows Startup folder.
    protected override void SetVisibleCore(bool value)
    {
        if (value && startHidden)
        {
            startHidden = false;
            var handle = Handle;
            base.SetVisibleCore(false);
            return;
        }
        base.SetVisibleCore(value);
    }

    void Settings()
    {
        using (var dialog = new LaunchSettings())
        {
            if (Visible) dialog.ShowDialog(this);
            else dialog.ShowDialog();
        }
    }

    public static JavaScriptSerializer Json = new JavaScriptSerializer();
    static string DataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParlakI2", "ekranlar.json");
    Dictionary<string, Pref> prefs = new Dictionary<string, Pref>();
    public List<Card> Cards = new List<Card>();
    NotifyIcon tray;
    Timer clock = new Timer
    {
        Interval = 1000
    }, rebuild = new Timer
    {
        Interval = 1300
    };
    bool quitting, saveError;
    public static bool Test;
    public Home()
    {
        Text = "parlak i2";
        BackColor = Art.Bg;
        Font = Art.F(14);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        try
        {
            if (!Test && File.Exists(DataPath))
                prefs = Json.Deserialize<Dictionary<string, Pref>>(File.ReadAllText(DataPath)) ?? prefs;
        }
        catch
        {
        }

        // Freeze old live timers at their current state once. No background
        // screen timer remains after migrating to explicit mode schedules.
        var legacyTimers = prefs.Values.Where(p => p != null && p.Mode == 2).ToArray();
        int hour = DateTime.Now.Hour;
        foreach (var pref in legacyTimers) pref.Mode = pref.Night(hour) ? 1 : 0;
        if (legacyTimers.Length != 0) Save();
        ReadModes();
        var initialMode = PendingMode(DateTime.Now);
        Build(initialMode);
        if (Test)
            return;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Paneli aç", null, delegate
        {
            Open();
        });
        quickModes = new ToolStripMenuItem("Modlar");
        menu.Items.Add(quickModes);
        FillTray();
        UpdateSelection();
        menu.Items.Add("Ayarlar", null, delegate { Settings(); });
        SetupUpdates(menu);
        menu.Items.Add("Tüm gece ışıklarını kapat", null, delegate
        {
            ResetLights();
        });
        menu.Items.Add("Çıkış", null, delegate
        {
            quitting = true;
            Close();
        });
        tray = new NotifyIcon
        {
            Icon = Icon,
            Text = "parlak i2",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.MouseClick += delegate (object sender, MouseEventArgs args)
        {
            if (args.Button == MouseButtons.Left)
                Open();
        };
        clock.Tick += delegate { CheckSchedule(DateTime.Now); };
        clock.Start();
        rebuild.Tick += delegate
        {
            rebuild.Stop();
            Build();
        };
        SystemEvents.DisplaySettingsChanged += Changed;
        Activated += delegate
        {
            foreach (var c in Cards)
                c.Detect();
        };
        Shown += delegate
        {
            foreach (var c in Cards)
                c.Detect();
        };
    }

    int page, columns;
    Chip next;
    void LayoutPage()
    {
        int pages = Math.Max(1, (Cards.Count + columns - 1) / columns);
        page = page % pages;
        for (int i = 0; i < Cards.Count; i++)
        {
            Cards[i].Visible = i / columns == page;
        }

        if (next != null)
        {
            next.Text = (page + 1) + " / " + pages + "  ›";
            next.Invalidate();
        }
    }

    IntPtr foreground;
    int followUp;
    // The existing tray timer also catches games that reset gamma without
    // changing resolution. Check on focus changes, never write continuously.
    void CheckFocus()
    {
        if (!Cards.Any(c => c.D.Last != null)) return;
        var window = Native.GetForegroundWindow();
        if (window != foreground)
        {
            foreground = window;
            followUp = 3;
        }
        else if (followUp == 0 || --followUp > 0)
            return;
        VerifyLights();
    }

    void VerifyLights()
    {
        if (Test || IsDisposed || Disposing) return;
        foreach (var c in Cards)
        {
            if (c.D.Last == null) continue;
            c.D.Apply(true);
            if (c.D.Last == null) c.UpdateState();
        }
    }

    void Changed(object sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed)
            BeginInvoke((Action)delegate
            {
                if (IsDisposed || Disposing) return;
                rebuild.Stop();
                rebuild.Start();
                VerifyLights();
            });
    }

    int pendingScan;
    void Build(SavedMode initialMode = null)
    {
        var screens = Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToArray();
        // During a switch Windows can briefly return only a device name.
        // Let the monitor ID settle before treating it as a new display.
        if (Cards.Count > 0 && pendingScan < 2 && (screens.Length == 0 ||
            screens.Any(s => Cards.Any(c => c.D.Screen.DeviceName == s.DeviceName &&
                c.D.Id != s.DeviceName && Native.Identity(s.DeviceName) == s.DeviceName))))
        {
            pendingScan++;
            rebuild.Start();
            return;
        }
        pendingScan = 0;
        if (screens.Length == 0) return;
        // A resolution/refresh change is not a disconnect. Keep gamma ownership,
        // dimmer windows and in-flight brightness changes for the same output.
        var previous = Cards.Select(c => c.D).ToList();
        var displays = new List<Display>();
        foreach (var screen in screens)
        {
            var d = previous.FirstOrDefault(x => x.Screen.DeviceName == screen.DeviceName && x.Current());
            if (d == null) d = new Display(screen);
            else
            {
                previous.Remove(d);
                d.MoveTo(screen);
            }
            displays.Add(d);
        }
        var area = Screen.FromControl(this).WorkingArea;
        int newColumns = screens.Length > 1 && area.Width >= 820 ? 2 : 1;
        bool reuse = columns == newColumns && Cards.Select(c => c.D).SequenceEqual(displays);
        columns = newColumns;
        int w = 30 + 378 * columns;
        AutoScroll = true;
        int height = Math.Min(750, Math.Max(400, area.Height - 54));
        ClientSize = new Size(w + (height < 750 ? SystemInformation.VerticalScrollBarWidth : 0), height);
        AutoScrollMinSize = new Size(0, 750);
        if (reuse)
        {
            VerifyLights();
            foreach (var c in Cards) c.UpdateState();
            return;
        }

        foreach (var removed in previous) removed.Release();
        Cards.Clear();
        AutoScrollPosition = Point.Empty;
        while (Controls.Count > 0)
            Controls[0].Dispose();
        next = null;
        for (int i = 0; i < screens.Length; i++)
        {
            var d = displays[i];
            Pref p;
            if (prefs.TryGetValue(d.Id, out p) && p != null && p.Power >= 1 && p.Power <= 100 && p.Mode >= 0 && p.Mode <= 1 && p.Begin >= 0 && p.Begin < 24 && p.End >= 0 && p.End < 24)
                d.P = p;
            prefs[d.Id] = d.P;
            var c = new Card(this, d, 24 + (i % columns) * 378);
            Cards.Add(c);
            Controls.Add(c);
            if (!Test && (initialMode == null || initialMode.For(d.Id) == null)) d.Apply(true);
            c.UpdateState();
        }

        InitModeRow(w);
        if (initialMode != null) StartTimerMode(initialMode);
        bool compact = w < 500;
        int identifyX = compact ? w - 91 : w - 159;
        int settingsX = identifyX - (compact ? 86 : 105);
        new Chip(this, "Ayarlar", settingsX, 29, identifyX - settingsX - 7, 39, Settings);
        if (screens.Length > columns)
            next = new Chip(this, "", settingsX - (compact ? 68 : 83), 29, compact ? 61 : 76, 39, delegate
            {
                page++;
                LayoutPage();
            });
        LayoutPage();
        if (IsHandleCreated)
            foreach (var c in Cards)
                c.Detect();
        new Chip(this, compact ? "Tanı" : "Ekranları tanı", identifyX, 29, w - identifyX - 23, 39, delegate
        {
            foreach (var c in Cards)
                new LabelWindow(c.D);
        });
        int bw = compact ? 115 : 140;
        int gap = compact ? 7 : 8;
        int right = w - 24 - bw;
        new Chip(this, "Işıkları kapat", right, 694, bw, 37, ResetLights);
        new Chip(this, "Tepsiye gizle", right - bw - gap, 694, bw, 37, Hide);
        Chip remove = null;
        remove = new Chip(this, "Modu sil", right - 2 * (bw + gap), 694, bw, 37, delegate { DeleteMenu(remove); });
        remove.Ink = Art.C(0xFFAAA6);
        Invalidate();
    }

    void ResetLights()
    {
        foreach (var c in Cards)
            c.Mode(0);
    }

    void Open()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    public void Save()
    {
        if (Test)
            return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DataPath));
            File.WriteAllText(DataPath, Json.Serialize(prefs));
            saveError = false;
        }
        catch
        {
            saveError = true;
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int dy = AutoScrollPosition.Y;
        Art.Moon(g, 26, 23 + dy, 42, BackColor);
        Art.Txt(g, "parlak i2", 79, 23 + dy, ClientSize.Width > 500 ? 155 : 88, 42, ClientSize.Width > 500 ? 27 : 19, Art.Text, true);
        if (saveError || hint.Length > 0)
            Art.Txt(g, saveError ? "Ayarlar kaydedilemedi." : hint, 25, (ClientSize.Width < 500 ? 667 : 695) + dy, ClientSize.Width < 500 ? 359 : 281, ClientSize.Width < 500 ? 26 : 36, 13, Art.Muted);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!Test && !quitting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= Changed;
            updateTimer.Dispose();
            clock.Dispose();
            rebuild.Dispose();
            modeTips.Dispose();
            if (tray != null)
            {
                var menu = tray.ContextMenuStrip;
                tray.Dispose();
                if (menu != null) menu.Dispose();
            }
            foreach (var c in Cards)
                c.D.Release();
        }

        base.Dispose(disposing);
    }

    [STAThread]
    static void Main(string[] args)
    {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Test = args.Length > 0 && args[0] == "--test";
        if (Test)
        {
            Environment.ExitCode = Check();
            return;
        }

        bool trayLaunch = args.Any(a => String.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
        string launch = null; bool hidden = false;
        bool created;
        using (var mutex = new Mutex(true, @"Local\ParlakI2_Instance", out created))
        using (var evt = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ParlakI2_Show"))
        {
            if (!created)
            {
                if (!trayLaunch) evt.Set();
                return;
            }

            using (var h = new Home())
            using (var watch = new Timer
            {
                Interval = 400
            }

            )
            {
                watch.Tick += delegate
                {
                    if (evt.WaitOne(0))
                        h.Open();
                    h.CheckFocus();
                };
                h.startHidden = trayLaunch;
                watch.Start();
                Application.Run(h);
                launch = h.restartPath; hidden = h.restartHidden;
            }
        }
        if (launch != null) System.Diagnostics.Process.Start(launch,hidden ? "--tray" : "");
    }

    // Non-invasive tests: no changes to displays, settings or startup entries.
    static int Check()
    {
        try
        {
            var p = new Pref();
            if (p.Night(20) || !p.Night(21) || !p.Night(0) || !p.Night(6) || p.Night(7))
                return 1;
            p.Begin = 8;
            p.End = 18;
            if (p.Night(7) || !p.Night(8) || p.Night(18))
                return 2;
            if (MonitorControl.Percent(10, 60, 110) != 50 || MonitorControl.Percent(0, 0, 0) != -1 || MonitorControl.Raw(10, 110, 50) != 60)
                return 3;
            var linear = Enumerable.Range(0, 768).Select(x => (ushort)((x % 256) * 257)).ToArray();
            var warm = Native.Warm(linear, 100);
            if (warm[255] != 65535 || warm[511] >= 65535 || warm[767] >= warm[511] || !Native.Same(linear, Native.Warm(linear, 0)))
                return 4;
            using (var h = new Home())
            {
                if (h.Text != "parlak i2" || h.Cards.Count != Screen.AllScreens.Length)
                    return 5;
                if (!h.CheckModes()) return 6;
                var before = h.Cards.ToArray();
                h.Build();
                if (!h.Cards.SequenceEqual(before) || h.Cards[0].light.Value != 35) return 7;
                if (!h.Controls.OfType<Chip>().Any(b => b.Text == "Ayarlar")) return 8;
                h.startHidden = true;
                h.Show();
                if (h.Visible || !h.IsHandleCreated || h.startHidden) return 9;
            }
            if (!LaunchSettings.CheckLinks()) return 11;
            if (!CheckScheduleRules()) return 12;

            return 0;
        }
        catch
        {
            return 10;
        }
    }
}

// Each link is its own setting. Only links created by this app may be changed.
sealed class LaunchSettings : Form
{
    enum LinkState { Off, On, Moved, Other }
    const string Marker = "parlak i2 | ";
    static LinkState Link(string path, bool startup, bool? enable)
    {
        string exe = Application.ExecutablePath;
        string args = startup ? "--tray" : "";
        string description = Marker + (startup ? "Windows Startup" : "Desktop");
        if (!File.Exists(path) && enable != true) return LinkState.Off;
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        dynamic link = null;
        try
        {
            link = shell.CreateShortcut(path);
            if (File.Exists(path))
            {
                if ((string)link.Description != description) return LinkState.Other;
                if (enable == false)
                {
                    File.Delete(path);
                    return LinkState.Off;
                }
                if (enable == null)
                    return String.Equals((string)link.TargetPath, exe, StringComparison.OrdinalIgnoreCase)
                        && (string)link.Arguments == args ? LinkState.On : LinkState.Moved;
            }
            link.TargetPath = exe;
            link.WorkingDirectory = Path.GetDirectoryName(exe);
            link.Arguments = args;
            link.Description = description;
            link.IconLocation = exe + ",0";
            link.Save();
            return LinkState.On;
        }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
            Marshal.ReleaseComObject(shell);
        }
    }

    public LaunchSettings()
    {
        Text = "parlak i2 · Ayarlar";
        BackColor = Art.Bg;
        ForeColor = Art.Text;
        Font = Art.F(14);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(466, 292);
        Caption("Başlangıç ve kısayollar", 22, 20, 426, 32, 20, true);
        AddSetting(true, 68, "Windows ile başlat", "Oturum açtığında yalnızca tepside çalışır.");
        AddSetting(false, 150, "Masaüstü kısayolu", "Kısayola çift tıklayınca panel açılır.");
        var done = new Chip(this, "Kapat", 340, 235, 104, 38, Close);
        CancelButton = done;
    }

    void Caption(string text, int x, int y, int width, int height, int size, bool title)
    {
        Controls.Add(new Label { Text = text, Bounds = new Rectangle(x,y,width,height),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = title ? Art.Text : Art.Muted,
            Font = Art.F(size, title), UseMnemonic = false });
    }

    void AddSetting(bool startup, int top, string title, string detail)
    {
        Caption(title, 22, top, 306, 26, 16, true);
        Caption(detail, 22, top + 27, 310, 34, 13, false);
        var button = new Chip(this, "", 340, top + 8, 104, 39, delegate { });
        Action<bool> refresh = delegate(bool toggle)
        {
            try
            {
                var folder = startup ? Environment.SpecialFolder.Startup : Environment.SpecialFolder.DesktopDirectory;
                string dir = Environment.GetFolderPath(folder);
                if (String.IsNullOrEmpty(dir)) throw new DirectoryNotFoundException();
                string path = Path.Combine(dir, "parlak i2.lnk");
                var status = Link(path, startup, null);
                if (toggle)
                {
                    if (status == LinkState.Other)
                    {
                        MessageBox.Show(this, "Bu klasörde aynı adlı başka bir kısayol var. Önce onu yeniden adlandır.\n" + path,
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    bool turnOn = status != LinkState.On;
                    Link(path, startup, turnOn);
                    status = Link(path, startup, null);
                    if (status != (turnOn ? LinkState.On : LinkState.Off))
                        throw new IOException("Kısayol doğrulanamadı.");
                }
                button.Active = status == LinkState.On;
                button.Text = status == LinkState.On ? "Açık" : status == LinkState.Off ? "Kapalı" :
                    status == LinkState.Moved ? "Güncelle" : "Çakışma";
            }
            catch (Exception ex)
            {
                button.Text = "Tekrar dene";
                button.Active = false;
                if (toggle) MessageBox.Show(this, "Kısayol ayarlanamadı.\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            button.AccessibleName = title + ", " + button.Text;
            button.Invalidate();
        };
        button.Click += delegate { refresh(true); };
        refresh(false);
    }

    public static bool CheckLinks()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ParlakI2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string boot = Path.Combine(dir, "Boot.lnk"), desk = Path.Combine(dir, "Desk.lnk");
        try
        {
            Link(boot, true, true);
            Link(desk, false, true);
            if (Link(boot, true, null) != LinkState.On || Link(desk, false, null) != LinkState.On) return false;
            if (Link(desk, true, false) != LinkState.Other || !File.Exists(desk)) return false;
            Link(boot, true, false);
            if (File.Exists(boot) || Link(desk, false, null) != LinkState.On) return false;
            Link(desk, false, false);
            return !File.Exists(desk);
        }
        finally
        {
            File.Delete(boot);
            File.Delete(desk);
            Directory.Delete(dir);
        }
    }
}
