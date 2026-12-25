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
 public class Asset {public string name,digest,browser_download_url; public Asset proof;public long size;}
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
 var r=(HttpWebRequest)WebRequest.Create(url);r.UserAgent="MagicKeyboardTransfer/1.3.1";r.Timeout=30000;r.ReadWriteTimeout=30000;r.MaximumAutomaticRedirections=4;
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
 foreach(var a in r.assets)if(a.name==file&&a.browser_download_url=="https://github.com/"+Repo+"/releases/download/"+r.tag_name+"/"+file&&a.size>0&&a.size<104857600&&System.Text.RegularExpressions.Regex.IsMatch(a.digest??"","^sha256:[0-9a-f]{64}$")) {
     foreach(var proof in r.assets) {
         if(proof.name==file+".sig" && proof.size==384 &&
            proof.browser_download_url==a.browser_download_url+".sig" &&
            System.Text.RegularExpressions.Regex.IsMatch(proof.digest??"","^sha256:[0-9a-f]{64}$")) {
             a.proof=proof;
             return a;
         }
     }
 }
 return null;}
 public static bool Valid(Stream f,Asset a){
 f.Position=0;using(var sha=SHA256.Create())return f.Length==a.size&&"sha256:"+BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant()==a.digest;}
 public static void Download(Asset a,string path,bool manual=false){
 using(var r=Fetch(a.browser_download_url))using(var input=r.GetResponseStream())using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
 byte[] buf=new byte[65536];int n;while((n=input.Read(buf,0,buf.Length))>0){if((!manual&&!Enabled())||f.Length+n>a.size)throw new IOException();f.Write(buf,0,n);}
 if(!Valid(f,a))throw new InvalidDataException();}}
 const string Title="Magic Keyboard Transfer";
 static readonly string[][] Messages={
     new[]{"已是最新版","发现新版本 {0}，现在下载、安装并重启软件吗？","更新检查或下载失败，请稍后重试。"},
     new[]{"You’re up to date","Version {0} is available. Download, install and restart now?","Update check or download failed. Try again later."},
     new[]{"最新バージョンです","{0} をインストールして再起動しますか？","更新に失敗しました。後で再試行してください。"},
     new[]{"최신 버전입니다","{0} 버전을 설치하고 다시 시작할까요?","업데이트에 실패했습니다. 나중에 다시 시도하세요."},
     new[]{"已是最新版本","發現新版本 {0}，立即下載、安裝並重新啟動軟體嗎？","更新檢查或下載失敗，請稍後重試。"}
 };
 static UpdateWindow window;
 static readonly string[] Checking={"正在检查更新","Checking for updates","更新を確認中","업데이트 확인 중","正在檢查更新"};
 static readonly string[] Downloading={"正在下载并校验更新","Downloading and verifying update","更新をダウンロードして確認中","업데이트 다운로드 및 확인 중","正在下載並驗證更新"};
 static readonly string[] Installing={"正在启动安装程序","Starting installer","インストーラーを起動中","설치 프로그램 시작 중","正在啟動安裝程式"};
 static readonly object windowLock = new object();
 static bool opening;
 public static void Manual(int lang) {
     Status("Manual check requested");
     lock (windowLock) {
         var existing = window;
         if (existing != null && !existing.IsDisposed && existing.IsHandleCreated) {
             try { existing.BeginInvoke((MethodInvoker)existing.Present); return; }
             catch (InvalidOperationException) { }
         }
         if (opening) return;
         opening = true;
     }
     var ui = new System.Threading.Thread(delegate() {
         try {
             using (var form = new UpdateWindow(lang)) {
                 form.Shown += delegate {
                     lock (windowLock) { window = form; opening = false; }
                     Status("Update window shown");
                     form.CheckNow();
                 };
                 form.Present();
                 if(!form.IsDisposed)Application.Run(form);
             }
         } catch (Exception error) {
             Status("Update window: " + error.GetType().Name);
             MessageBox.Show(Messages[lang][2],Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
         } finally {
             lock (windowLock) { window = null; opening = false; }
         }
     });
     ui.IsBackground = true;
     ui.SetApartmentState(System.Threading.ApartmentState.STA);
     ui.Start();
 }
 sealed class UpdateWindow:Form {
     readonly int lang;
     readonly Label message=new Label();
     readonly Button primary=new Button();
     readonly Button cancel=new Button();
     readonly Timer animation=new Timer{Interval=320};
     string action;
     int step;
     Asset pending;
     string tag;
     public UpdateWindow(int language){
         lang=language;
         Text=Title;
         StartPosition=FormStartPosition.CenterScreen;
         FormBorderStyle=FormBorderStyle.FixedDialog;
         MinimizeBox=MaximizeBox=false;
         AutoScaleMode=AutoScaleMode.None;
         float scale;
         using(var g=CreateGraphics())scale=g.DpiX/96f;
         Func<int,int> px=n=>(int)Math.Round(n*scale);
         Font=new Font(SystemFonts.MessageBoxFont.FontFamily,14*scale,GraphicsUnit.Pixel);
         ClientSize=new Size(px(410),px(150));
         message.Bounds=new Rectangle(px(22),px(12),px(366),px(72));
         message.TextAlign=ContentAlignment.MiddleLeft;
         primary.Name="primary";primary.Bounds=new Rectangle(px(296),px(96),px(92),px(33));
         cancel.Bounds=new Rectangle(px(194),px(96),px(92),px(33));
         Controls.AddRange(new Control[]{message,primary,cancel});
         cancel.Click+=delegate{Close();};
         primary.Click+=delegate{if(pending==null)Close();else Install();};
         animation.Tick+=delegate{message.Text=action+new string('.',1+(step++%3));};
         FormClosed+=delegate{animation.Dispose();};
         Progress(Checking[lang]);
         AppDialog.Apply(this,AppDialog.Dark());
     }
     internal void Present() {
         if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
         Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
         StartPosition = FormStartPosition.Manual;
         Location = new Point(area.Left + Math.Max(0,(area.Width-Width)/2),
                              area.Top + Math.Max(0,(area.Height-Height)/2));
         TopMost = true;
         if (!Visible) Show();
         BringToFront();
         Activate();
         Refresh();
         TopMost = true;
     }
     void Progress(string text){
         action=text;
         message.Text=text+"…";
         primary.Visible=cancel.Visible=false;
         AcceptButton=CancelButton=null;
         animation.Start();
     }
     void Result(string text,Asset asset=null){
         if(IsDisposed)return;
         animation.Stop();
         Status(text);
         pending=asset;
         message.Text=text;
         primary.Text=AppDialog.Buttons[lang][asset==null?0:1];
         cancel.Text=AppDialog.Buttons[lang][2];
         primary.Visible=true;
         cancel.Visible=asset!=null;
         AcceptButton=CancelButton=asset==null?primary:cancel;
         ActiveControl=asset==null?primary:cancel;
     }
     async System.Threading.Tasks.Task<bool> Acquire(){
         while(!IsDisposed){
             if(System.Threading.Interlocked.CompareExchange(ref busy,1,0)==0)return true;
             await System.Threading.Tasks.Task.Delay(200);
         }
         return false;
     }
     public async void CheckNow(){
         Progress(Checking[lang]);
         if(!await Acquire())return;
         try{
             var release=await System.Threading.Tasks.Task.Run(()=>Latest());
             if(IsDisposed)return;
             Version latest;
             if(release.draft||release.prerelease||!Version.TryParse(release.tag_name.TrimStart('v'),out latest))
                 throw new InvalidDataException();
             var current=new Version(FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion);
             if(latest<=current){
                 Result(Messages[lang][0]+" · v"+current.ToString(3));
                 return;
             }
             var asset=Choose(release,current);
             if(asset==null)throw new InvalidDataException();
             tag=release.tag_name;
             Result(string.Format(Messages[lang][1],tag),asset);
         }catch(Exception ex){Status(ex.GetType().Name);Result(Messages[lang][2]);}
         finally{System.Threading.Interlocked.Exchange(ref busy,0);}
     }
     async void Install(){
         var asset=pending;
         pending=null;
         Progress(Downloading[lang]);
         if(!await Acquire())return;
         try{
             await System.Threading.Tasks.Task.Run(()=>InstallAsset(asset,tag,true));
             if(!IsDisposed)Result(Installing[lang]);
         }catch(Exception ex){Status(ex.GetType().Name);Result(Messages[lang][2]);}
         finally{System.Threading.Interlocked.Exchange(ref busy,0);}
     }
 }
 static void Run(){
     var release=Latest();
     var current=new Version(FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion);
     var asset=Choose(release,current);
     if(asset==null){Status("No eligible update: "+release.tag_name);return;}
     InstallAsset(asset,release.tag_name,false);
 }
 static void InstallAsset(Asset asset,string tag,bool manual){

     string dir=Path.Combine(Path.GetTempPath(),"MKT-"+Guid.NewGuid().ToString("N"));
     Directory.CreateDirectory(dir);
     Integrity.RestrictDirectory(dir);
     string path=Path.Combine(dir,asset.name);
     string runner=Path.Combine(dir,"Update.exe");
     bool handed=false;
     try {
         Download(asset.proof,path+".sig",manual);
         Download(asset,path,manual);
         Integrity.VerifyFile(path);
         foreach(string name in new[]{"Update.exe","Update.exe.sig"}) {
             using(var src=typeof(Updates).Assembly.GetManifestResourceStream(name))
             using(var dst=File.Open(Path.Combine(dir,name),FileMode.CreateNew)) src.CopyTo(dst);
         }
         using(var locked=File.Open(runner,FileMode.Open,FileAccess.Read,FileShare.Read)){
             Integrity.Verify(locked,"Update.exe",File.ReadAllBytes(runner+".sig"));
             if(!manual&&!Enabled())return;
             Status("Installing "+tag);
             string args=Process.GetCurrentProcess().Id+" "+asset.name+" "+asset.digest+" "+asset.size+(manual?" manual":"");
             using(var p=Process.Start(new ProcessStartInfo(runner,args){UseShellExecute=false,WorkingDirectory=dir}))
                 handed=p!=null;
         }
     } finally {
         if(!handed)foreach(var file in new[]{path,path+".sig",runner,runner+".sig"}) File.Delete(file);
     }
 }
}
internal static class AppDialog {
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int key, ref int value, int length);

    internal static int Language = 1;
    internal static readonly string[][] Buttons = {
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
            bool primary = button.Name=="primary" || button.DialogResult==DialogResult.Yes || button.DialogResult==DialogResult.OK;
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




