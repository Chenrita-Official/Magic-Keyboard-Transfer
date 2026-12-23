using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;
class Runner {
 static void Main(string[] a){
 try{
 bool manual = a.Length==5 && a[4]=="manual";
 var parent=Process.GetProcessById(int.Parse(a[0]));
 string app=parent.MainModule.FileName,title="Magic Keyboard Transfer";
 if(Path.GetFileName(app)!=title+".exe"||(!manual && !Updates.Enabled()))return;
 string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Path.GetFileName(a[1]));
 using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
 if(!Updates.Valid(file,new Updates.Asset{digest=a[2],size=long.Parse(a[3])})||(!manual && !Updates.Enabled()))return;
 string run=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run",title,"") as string;
 string task=string.Equals((run??"").Trim('"'),app,StringComparison.OrdinalIgnoreCase)?"startup":"!startup";
 using(var stop=EventWaitHandle.OpenExisting(@"Local\ChenMacInputStop")){
 if(parent.HasExited||(!manual && !Updates.Enabled()))return;stop.Set();}
 if(!parent.WaitForExit(10000))return;
 try{
 var info=new ProcessStartInfo(path,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /TASKS="+task+" /DIR=\""+Path.GetDirectoryName(app)+"\""){UseShellExecute=false};
 using(var p=Process.Start(info)){p.WaitForExit();}
 }finally{if(File.Exists(app))Process.Start(new ProcessStartInfo(app){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(app)});}
 }
 File.Delete(path);
 }catch(Exception){}}
}

