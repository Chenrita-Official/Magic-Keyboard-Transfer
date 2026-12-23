using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Microsoft.Win32;
class Updates {
 const string Repo="Chenrita-Official/Magic-Keyboard-Transfer";
 const string Pref=@"HKEY_CURRENT_USER\Software\Magic Keyboard Transfer";
 public class Asset {public string name,digest,browser_download_url;public long size;}
 public class Release {public string tag_name;public bool draft,prerelease;public Asset[] assets;}
 public static bool Enabled(){try{return Convert.ToInt32(Registry.GetValue(Pref,"AutoUpdate",1)??1)!=0;}catch{return false;}}
 public static void Set(bool enabled){Registry.SetValue(Pref,"AutoUpdate",enabled?1:0,RegistryValueKind.DWord);if(enabled)Check();}
 static readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 static int busy;
 public static void Start(){
     timer.Interval = 30000;
     timer.Tick += delegate {
         timer.Interval = 60000;
         Check();
     };
     timer.Start();
 }
 internal static bool Due(long last, long now) {
     return last <= 0 || last > now || now - last >= TimeSpan.FromDays(7).Ticks;
 }
 static void Check(){
 if(!Enabled()||System.Threading.Interlocked.Exchange(ref busy,1)!=0)return;
 try {
     long now = DateTime.UtcNow.Ticks;
     long last = Convert.ToInt64(Registry.GetValue(Pref,"LastUpdateCheckUtc",0));
     if (!Due(last,now)) {
         System.Threading.Interlocked.Exchange(ref busy,0);
         return;
     }
     Registry.SetValue(Pref,"LastUpdateCheckUtc",now,RegistryValueKind.QWord);
 } catch (Exception ex) {
     Status(ex.GetType().Name);
     System.Threading.Interlocked.Exchange(ref busy,0);
     return;
 }
 System.Threading.ThreadPool.QueueUserWorkItem(delegate{
 try{Run();}catch(Exception ex){Status(ex.GetType().Name);}finally{System.Threading.Interlocked.Exchange(ref busy,0);}});}
 static void Status(string message){try{Registry.SetValue(Pref,"UpdateStatus",DateTime.UtcNow.ToString("u")+" "+message);}catch{}}
 static HttpWebResponse Fetch(string url){
 var r=(HttpWebRequest)WebRequest.Create(url);r.UserAgent="MagicKeyboardTransfer/1.2.0";r.Timeout=30000;r.ReadWriteTimeout=30000;r.MaximumAutomaticRedirections=4;
 var resp=(HttpWebResponse)r.GetResponse();
 if(resp.ResponseUri.Scheme!="https"||resp.StatusCode!=HttpStatusCode.OK){resp.Dispose();throw new IOException();}
 return resp;}
 public static Release Latest(){
 ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
 using(var r=Fetch("https://api.github.com/repos/"+Repo+"/releases/latest"))
 using(var reader=new StreamReader(r.GetResponseStream()))return new JavaScriptSerializer().Deserialize<Release>(reader.ReadToEnd());}
 public static Asset Choose(Release r,Version current){
 if(r==null||r.draft||r.prerelease||r.assets==null||!System.Text.RegularExpressions.Regex.IsMatch(r.tag_name??"",@"^v?[0-9]+\.[0-9]+\.[0-9]+$"))return null;
 Version v;if(!Version.TryParse(r.tag_name.TrimStart('v'),out v)||v<=current)return null;
 string file="MagicKeyboardTransfer-"+v+"-Setup.exe";
 foreach(var a in r.assets)if(a.name==file&&a.browser_download_url=="https://github.com/"+Repo+"/releases/download/"+r.tag_name+"/"+file&&a.size>0&&a.size<104857600&&System.Text.RegularExpressions.Regex.IsMatch(a.digest??"","^sha256:[0-9a-f]{64}$"))return a;
 return null;}
 public static bool Valid(Stream f,Asset a){
 f.Position=0;using(var sha=SHA256.Create())return f.Length==a.size&&"sha256:"+BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()==a.digest;}
 public static void Download(Asset a,string path,bool manual=false){
 using(var r=Fetch(a.browser_download_url))using(var input=r.GetResponseStream())using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
 byte[] buf=new byte[65536];int n;while((n=input.Read(buf,0,buf.Length))>0){if((!manual&&!Enabled())||f.Length+n>a.size)throw new IOException();f.Write(buf,0,n);}
 if(!Valid(f,a))throw new InvalidDataException();}}
 const string Title="Magic Keyboard Transfer";
 static readonly string[][] Messages={
     new[]{"已是最新版","发现新版本 {0}，现在下载、安装并重启软件吗？","更新检查或下载失败，请稍后重试。","正在检查或下载更新。"},
     new[]{"You’re up to date","Version {0} is available. Download, install and restart now?","Update check or download failed. Try again later.","An update check or download is in progress."},
     new[]{"最新バージョンです","{0} をインストールして再起動しますか？","更新に失敗しました。後で再試行してください。","更新を確認中です。"},
     new[]{"최신 버전입니다","{0} 버전을 설치하고 다시 시작할까요?","업데이트에 실패했습니다. 나중에 다시 시도하세요.","업데이트 확인 중입니다."},
     new[]{"已是最新版本","發現新版本 {0}，立即下載、安裝並重新啟動軟體嗎？","更新檢查或下載失敗，請稍後重試。","正在檢查或下載更新。"}
 };
 public static void Manual(int lang){
     if (System.Threading.Interlocked.Exchange(ref busy,1)!=0){
         AppDialog.Show(Messages[lang][3],Title);
         return;
     }
     System.Threading.ThreadPool.QueueUserWorkItem(delegate {
         try { Run(lang); }
         catch(Exception ex) {
             Status(ex.GetType().Name);
             AppDialog.Show(Messages[lang][2],Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
         }
         finally { System.Threading.Interlocked.Exchange(ref busy,0); }
     });
 }
 static void Run(int lang = -1){
 bool manual=lang>=0;
 string app=System.Windows.Forms.Application.ExecutablePath;
 var current=new Version(FileVersionInfo.GetVersionInfo(app).FileVersion);
 var release=Latest();Asset asset=Choose(release,current);
 if (manual) {
     Version latest;
     if(release.draft || release.prerelease || !Version.TryParse(release.tag_name.TrimStart('v'),out latest))
         throw new InvalidDataException();
     if(latest<=current){
         AppDialog.Show(Messages[lang][0]+" · v"+current.ToString(3),Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
         return;
     }
     if(asset==null)throw new InvalidDataException();
     if(AppDialog.Show(string.Format(Messages[lang][1],release.tag_name),Title,
         MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 }
 if(asset==null){Status("No eligible update: "+release.tag_name);return;}
 string dir=Path.Combine(Path.GetTempPath(),"MKT-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 var path=Path.Combine(dir,asset.name);var runner=Path.Combine(dir,"Update.exe");
 bool handed=false;
 try{Download(asset,path,manual);if(!manual&&!Enabled())return;
 using(var src=typeof(Updates).Assembly.GetManifestResourceStream("Update.exe"))using(var dst=File.Open(runner,FileMode.CreateNew))src.CopyTo(dst);
 if(!manual&&!Enabled())return;
 Status("Installing "+release.tag_name);
 var info=new ProcessStartInfo(runner,Process.GetCurrentProcess().Id+" "+asset.name+" "+asset.digest+" "+asset.size+(manual?" manual":"")){UseShellExecute=false,WorkingDirectory=dir};
 using(var p=Process.Start(info))handed=p!=null;
 }finally{if(!handed){File.Delete(path);File.Delete(runner);}}}
}



internal static class AppDialog {
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int key, ref int value, int length);

    internal static int Language = 1;
    static readonly string[][] Buttons = {
        new[]{"确定","是","否"}, new[]{"OK","Yes","No"}, new[]{"OK","はい","いいえ"},
        new[]{"확인","예","아니요"}, new[]{"確定","是","否"}
    };

    internal static bool Dark() {
        const string path = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        return !SystemInformation.HighContrast && Convert.ToInt32(Registry.GetValue(path,"AppsUseLightTheme",1) ?? 1)==0;
    }

    internal static void Apply(Form form, bool dark) {
        if (SystemInformation.HighContrast) return;
        int value = dark ? 1 : 0;
        if (DwmSetWindowAttribute(form.Handle,20,ref value,4)!=0)
            DwmSetWindowAttribute(form.Handle,19,ref value,4);
        form.BackColor = dark ? Color.FromArgb(37,37,39) : Color.FromArgb(249,249,250);
        form.ForeColor = dark ? Color.WhiteSmoke : Color.FromArgb(30,30,32);
        foreach (Control item in form.Controls) {
            Button button = item as Button;
            if (button == null) continue;
            bool primary = button.DialogResult==DialogResult.Yes || button.DialogResult==DialogResult.OK;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = primary ? Color.FromArgb(0,100,184) : dark ? Color.FromArgb(57,57,60) : Color.White;
            button.ForeColor = primary ? Color.White : form.ForeColor;
            button.FlatAppearance.BorderColor = primary ? button.BackColor : dark ? Color.DimGray : Color.LightGray;
        }
    }

    internal static DialogResult Show(string text,string title,MessageBoxButtons buttons=MessageBoxButtons.OK,
        MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton focus=MessageBoxDefaultButton.Button1) {
        return Show(null,text,title,buttons,icon,focus);
    }

    internal static DialogResult Show(Form owner,string text,string title,MessageBoxButtons buttons=MessageBoxButtons.OK,
        MessageBoxIcon icon=MessageBoxIcon.None,MessageBoxDefaultButton focus=MessageBoxDefaultButton.Button1) {
        if (SystemInformation.HighContrast)
            return MessageBox.Show(owner,text,title,buttons,icon,focus);
        using (var form=new Form()) {
            form.Text=title;
            form.StartPosition=owner==null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
            form.FormBorderStyle=FormBorderStyle.FixedDialog;
            form.MaximizeBox=form.MinimizeBox=false;
            form.ShowInTaskbar=owner==null;
            form.AutoScaleMode=AutoScaleMode.None;
            float scale;
            using(var graphics=form.CreateGraphics()) scale=graphics.DpiX/96f;
            Func<int,int> px=n=>(int)Math.Round(n*scale);
            using(var font=new Font(SystemFonts.MessageBoxFont.FontFamily,14*scale,GraphicsUnit.Pixel)) {
                form.Font=font;
                int width=px(400), margin=px(22);
                int height=Math.Max(px(32),TextRenderer.MeasureText(text,font,new Size(width-2*margin,0),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+px(10));
                form.Controls.Add(new Label{Text=text,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
                    Bounds=new Rectangle(margin,margin,width-2*margin,height)});
                int y=height+2*margin;
                form.ClientSize=new Size(width,y+px(54));
                bool ask=buttons==MessageBoxButtons.YesNo;
                var labels=Buttons[Language];
                var ok=new Button{Text=labels[ask?1:0],DialogResult=ask?DialogResult.Yes:DialogResult.OK,
                    Bounds=new Rectangle(width-margin-px(92),y,px(92),px(33))};
                form.Controls.Add(ok);
                form.AcceptButton=form.CancelButton=ok;
                if(ask) {
                    var no=new Button{Text=labels[2],DialogResult=DialogResult.No,
                        Bounds=new Rectangle(width-margin-px(194),y,px(92),px(33))};
                    form.Controls.Add(no);
                    form.CancelButton=no;
                    if(focus==MessageBoxDefaultButton.Button2) {form.AcceptButton=no; form.ActiveControl=no;}
                }
                Apply(form,Dark());
                return form.ShowDialog(owner);
            }
        }
    }
}
