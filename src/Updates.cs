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
 timer.Interval=30000;timer.Tick+=delegate{timer.Interval=21600000;Check();};timer.Start();}
 static void Check(){
 if(!Enabled()||System.Threading.Interlocked.Exchange(ref busy,1)!=0)return;
 System.Threading.ThreadPool.QueueUserWorkItem(delegate{
 try{Run();}catch(Exception ex){Status(ex.GetType().Name);}finally{System.Threading.Interlocked.Exchange(ref busy,0);}});}
 static void Status(string message){try{Registry.SetValue(Pref,"UpdateStatus",DateTime.UtcNow.ToString("u")+" "+message);}catch{}}
 static HttpWebResponse Fetch(string url){
 var r=(HttpWebRequest)WebRequest.Create(url);r.UserAgent="MagicKeyboardTransfer/1.1.0";r.Timeout=30000;r.ReadWriteTimeout=30000;r.MaximumAutomaticRedirections=4;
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
 public static void Download(Asset a,string path){
 using(var r=Fetch(a.browser_download_url))using(var input=r.GetResponseStream())using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
 byte[] buf=new byte[65536];int n;while((n=input.Read(buf,0,buf.Length))>0){if(!Enabled()||f.Length+n>a.size)throw new IOException();f.Write(buf,0,n);}
 if(!Valid(f,a))throw new InvalidDataException();}}
 static void Run(){
 string app=System.Windows.Forms.Application.ExecutablePath;
 var current=new Version(FileVersionInfo.GetVersionInfo(app).FileVersion);
 var release=Latest();Asset asset=Choose(release,current);
 if(asset==null){Status("No eligible update: "+release.tag_name);return;}
 string dir=Path.Combine(Path.GetTempPath(),"MKT-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 var path=Path.Combine(dir,asset.name);var runner=Path.Combine(dir,"Update.exe");
 bool handed=false;
 try{Download(asset,path);if(!Enabled())return;
 using(var src=typeof(Updates).Assembly.GetManifestResourceStream("Update.exe"))using(var dst=File.Open(runner,FileMode.CreateNew))src.CopyTo(dst);
 if(!Enabled())return;
 Status("Installing "+release.tag_name);
 var info=new ProcessStartInfo(runner,Process.GetCurrentProcess().Id+" "+asset.name+" "+asset.digest+" "+asset.size){UseShellExecute=false,WorkingDirectory=dir};
 using(var p=Process.Start(info))handed=p!=null;
 }finally{if(!handed){File.Delete(path);File.Delete(runner);}}}
}
