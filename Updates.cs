using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

static class Updates
{
    const string Api = "https://api.github.com/repos/rehondy/parlak-i2/releases/latest";
    const string Download = "https://github.com/rehondy/parlak-i2/releases/download/";
    const string Package = "parlak-i2-windows-x64.zip";
    public const string Releases = "https://github.com/rehondy/parlak-i2/releases/latest";
    public static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParlakI2");
    public static string Flag(string name) { return Path.Combine(Folder,name); }
    public class Release {
        public string tag_name {get;set;}
        public bool? draft {get;set;}
        public bool? prerelease {get;set;}
        public Asset[] assets {get;set;}
    }
    public class Asset {
        public string name {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
        public int size {get;set;}
        public Version Target;
    }

    static byte[] Read(Stream input,int max)
    {
        using(var output=new MemoryStream()){
            var block=new byte[16384];
            int n;
            while((n=input.Read(block,0,block.Length))!=0){
                if(output.Length+n>max) throw new InvalidDataException("Boyut sınırı aşıldı.");
                output.Write(block,0,n);
            }
            return output.ToArray();
        }
    }

    static byte[] Fetch(string url,int max)
    {
        // The legacy framework compiler can default to TLS 1.0 on older PCs.
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var uri=new Uri(url);
        for(int i=0;i<4;i++){
            if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
               !(uri.Host=="github.com" || uri.Host=="api.github.com" || uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com"))
                throw new InvalidDataException("Geçersiz yönlendirme.");
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.UserAgent="ParlakI2/"+Current.ToString(3);
            req.Timeout=req.ReadWriteTimeout=20000;
            req.AllowAutoRedirect=false;
            using(var res=(HttpWebResponse)req.GetResponse()){
                if(res.StatusCode==HttpStatusCode.OK){
                    using(var input=res.GetResponseStream())return Read(input,max);
                }
                if((int)res.StatusCode<300 || (int)res.StatusCode>=400 || res.Headers["Location"]==null)
                    throw new IOException("GitHub isteği başarısız.");
                uri=new Uri(uri,res.Headers["Location"]);
            }
        }
        throw new IOException("Yönlendirme sınırı aşıldı.");
    }

    internal static Asset Parse(string json,Version installed)
    {
        var r=new JavaScriptSerializer().Deserialize<Release>(json);
        if(r==null || r.draft!=false || r.prerelease!=false || !Regex.IsMatch(r.tag_name??"", @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException("Kararlı sürüm bilgisi alınamadı.");
        var v=new Version(r.tag_name.Substring(1)+".0");
        if(v<=installed)return null;
        var a=r.assets.Single(x=>x.name==Package);
        if(a.browser_download_url!=Download+r.tag_name+"/"+Package ||
            !Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-f]{64}\z") || a.size<1 || a.size>8388608)
            throw new InvalidDataException("Paket bilgisi doğrulanamadı.");
        a.Target=v;
        return a;
    }

    public static Asset Latest(){return Parse(Encoding.UTF8.GetString(Fetch(Api,1048576)),Current);}
    public static string Hash(byte[] bytes){
        using(var sha=SHA256.Create())return "sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }

    internal static void Stage(byte[] bytes, Asset a,string dir)
    {
        if(bytes.Length!=a.size || Hash(bytes)!=a.digest)throw new InvalidDataException("SHA-256 uyuşmuyor.");
        Directory.CreateDirectory(dir);
        using(var z=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
            string[] names={"parlak i2.exe","Kullanim.txt","LICENSE.md"};
            if(z.Entries.Count!=names.Length)throw new InvalidDataException("Beklenmeyen paket içeriği.");
            foreach(string name in names){
                var entry=z.Entries.Single(e=>e.FullName==name);
                using(var stream=entry.Open())
                using(var file=new FileStream(Path.Combine(dir,name),FileMode.CreateNew,FileAccess.Write))
                {
                    var data=Read(stream,8388608);
                    if(data.Length==0 || data.Length!=entry.Length)throw new InvalidDataException();
                    file.Write(data,0,data.Length);
                }
            }
        }
        var id=AssemblyName.GetAssemblyName(Path.Combine(dir,"parlak i2.exe"));
        if(id.Name!=Assembly.GetExecutingAssembly().GetName().Name || id.Version!=a.Target)
            throw new InvalidDataException("Uygulama adı veya sürümü yanlış.");
    }

    public static string Prepare(Asset a)
    {
        var bytes=Fetch(a.browser_download_url,a.size);
        var dir=Path.Combine(Application.StartupPath,"parlak-i2-update-"+Guid.NewGuid().ToString("N"));
        Stage(bytes,a,dir);
        return dir;
    }

    // Use a same-volume rename so the running executable can finish normally.
    internal static void Swap(string dir,string exe)
    {
        var old=Path.Combine(dir,"previous.exe");
        File.Move(exe,old);
        try { File.Move(Path.Combine(dir,"parlak i2.exe"),exe); }
        catch { File.Move(old,exe);throw; }
        foreach(var name in new[]{"Kullanim.txt","LICENSE.md"}){
            try {
                var dest=Path.Combine(Path.GetDirectoryName(exe),name);
                var src=Path.Combine(dir,name);
                if(File.Exists(dest)) File.Replace(src,dest,Path.Combine(dir,name+".bak"));
                else File.Move(src,dest);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

partial class Home
{
    readonly Timer updateTimer=new Timer {Interval=12000};
    ToolStripMenuItem checkItem;
    bool updating;
    string restartPath;
    bool restartHidden;

    void SetupUpdates(ContextMenuStrip menu)
    {
        var settings=new ToolStripMenuItem("Güncellemeler · v"+Updates.Current.ToString(3));
        menu.Items.Add(settings);
        checkItem=new ToolStripMenuItem("Şimdi kontrol et",null,delegate{CheckUpdate(true);});
        settings.DropDownItems.Add(checkItem);
        var daily=new ToolStripMenuItem("Otomatik kontrol et"){Checked=!File.Exists(Updates.Flag("checks.off"))};
        var auto=new ToolStripMenuItem("Otomatik kur ve yeniden başlat"){Checked=File.Exists(Updates.Flag("install.on")),Enabled=daily.Checked};
        settings.DropDownItems.Add(daily);
        settings.DropDownItems.Add(auto);
        daily.Click+=delegate{
            if(ChangeFlag("checks.off",daily.Checked)){
                daily.Checked=!daily.Checked;
                auto.Enabled=daily.Checked;
                if(daily.Checked){updateTimer.Stop();updateTimer.Interval=12000;updateTimer.Start();}
            }
        };
        auto.Click+=delegate{
            if(!auto.Checked && MessageBox.Show("GitHub’daki yeni kararlı sürümler SHA-256 kontrolünden sonra otomatik kurulacak. Uygulama yeniden başlayacak. Windows yayıncı imzası yok. Açılsın mı?",
              "Otomatik kurulum",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            if(ChangeFlag("install.on",!auto.Checked))auto.Checked=!auto.Checked;
        };
        settings.DropDownItems.Add("Sürüm sayfası",null,delegate{System.Diagnostics.Process.Start(Updates.Releases);});
        updateTimer.Tick+=delegate{updateTimer.Interval=12*60*60*1000;if(daily.Checked)CheckUpdate(false);};
        updateTimer.Start();
    }

    bool ChangeFlag(string name,bool set)
    {
        try{
            Directory.CreateDirectory(Updates.Folder);
            if(set)File.WriteAllText(Updates.Flag(name),"1");else File.Delete(Updates.Flag(name));
            return true;
        }catch(Exception){MessageBox.Show("Güncelleme tercihi kaydedilemedi.");return false;}
    }

    async void CheckUpdate(bool manual)
    {
        if(updating || quitting || Test)return;
        updating=true;
        checkItem.Enabled=false;
        checkItem.Text="Kontrol ediliyor…";
        try{
            var a=await Task.Run(()=>Updates.Latest());
            if(IsDisposed || quitting || (!manual && File.Exists(Updates.Flag("checks.off"))))return;
            if(a==null){if(manual) MessageBox.Show("Güncel sürümü kullanıyorsun.","parlak i2");return;}
            var text="v"+a.Target.ToString(3)+" hazır.";
            if(!manual && !File.Exists(Updates.Flag("install.on"))){
                tray.ShowBalloonTip(7000,"parlak i2",text+" Ay simgesine sağ tıkla → Güncellemeler → Şimdi kontrol et.",ToolTipIcon.Info);
                return;
            }
            if(manual && MessageBox.Show(text+" GitHub’dan indirip kurmak ve yeniden başlatmak istiyor musun?","parlak i2",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            if(OwnedForms.Length>0 || System.Windows.Forms.Application.OpenForms.Cast<Form>().Any(f=>f.Modal)){
                tray.ShowBalloonTip(6000,"parlak i2","Açık iletişim penceresini kapatıp yeniden dene.",ToolTipIcon.Info);return;
            }
            checkItem.Text="Paket doğrulanıyor…";
            var dir=await Task.Run(()=>Updates.Prepare(a));
            if(IsDisposed || quitting || Application.OpenForms.Cast<Form>().Any(f=>f.Modal) ||
               (!manual && (File.Exists(Updates.Flag("checks.off")) || !File.Exists(Updates.Flag("install.on")))))return;
            var exe=Application.ExecutablePath;
            Updates.Swap(dir,exe);
            restartPath=exe;
            restartHidden=!Visible;
            quitting=true;
            Close();
        }catch(Exception ex){
            if(!IsDisposed && !quitting){
                if(manual)MessageBox.Show("Güncelleme tamamlanamadı. "+ex.Message+" Sürüm sayfasından elle kurabilirsin.","parlak i2");
                else if(checkItem.Text.StartsWith("Paket")) tray.ShowBalloonTip(6000,"parlak i2","Kurulum tamamlanamadı. Güncellemeler menüsünden yeniden dene.",ToolTipIcon.Warning);
            }
        }finally{
            updating=false;
            if(!IsDisposed){checkItem.Enabled=true;checkItem.Text="Şimdi kontrol et";}
        }
    }
}
