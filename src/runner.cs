using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;
class Runner {
 static void Main(string[] a){
 try{
 Integrity.VerifyFile(System.Windows.Forms.Application.ExecutablePath);
 if(a.Length==1 && a[0]=="--verify")return;
 bool manual = a.Length==5 && a[4]=="manual";
 var parent=Process.GetProcessById(int.Parse(a[0]));
 string app=parent.MainModule.FileName,title="Magic Keyboard Transfer";
 if(Path.GetFileName(app)!=title+".exe"||(!manual && !Updates.Enabled()))return;
 Integrity.VerifyFile(app);
 var match=System.Text.RegularExpressions.Regex.Match(a[1],@"^MagicKeyboardTransfer-(\d+\.\d+\.\d+)-Setup\.exe$");
 if(!match.Success || new Version(match.Groups[1].Value)<=new Version(FileVersionInfo.GetVersionInfo(app).FileVersion))return;
 string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Path.GetFileName(a[1]));
 using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
 if(!Updates.Valid(file,new Updates.Asset{digest=a[2],size=long.Parse(a[3])})||(!manual && !Updates.Enabled()))return;
 Integrity.Verify(file,a[1],File.ReadAllBytes(path+".sig"));
 string run=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",title,"") as string;
 string task=string.Equals((run??"").Trim('"'),app,StringComparison.OrdinalIgnoreCase)?"startup":"!startup";
 using(var stop=EventWaitHandle.OpenExisting(@"Local\ChenMacInputStop")){
 if(parent.HasExited||(!manual && !Updates.Enabled()))return;stop.Set();}
 if(!parent.WaitForExit(10000))return;
 try{
 var info=new ProcessStartInfo(path,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /TASKS="+task+" /DIR=\""+Path.GetDirectoryName(app)+"\""){UseShellExecute=false};
 using(var p=Process.Start(info)){p.WaitForExit();}
 }finally{Integrity.VerifyFile(app);Process.Start(new ProcessStartInfo(app){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(app)});}
 }
 File.Delete(path);File.Delete(path+".sig");
 }catch(Exception){Environment.ExitCode=9;}}
}


