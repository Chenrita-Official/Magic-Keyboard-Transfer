using System;
using System.Diagnostics;
using System.IO;
[assembly:System.Reflection.AssemblyFileVersion("1.3.5.0")]
[assembly:System.Reflection.AssemblyTitle("Magic Tray Tool Upgrade Launcher")]
[assembly:System.Reflection.AssemblyProduct("Magic Tray Tool")]
class LegacyLauncher {
    static int Main(string[] args){
        try{
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            Integrity.VerifyFile(System.Windows.Forms.Application.ExecutablePath);
            string app=Path.Combine(dir,"Magic Tray Tool.exe");
            Integrity.VerifyFile(app);
            if(args.Length==1&&args[0]=="--verify")return 0;
            if(args.Length>0&&(args.Length!=1||args[0]!="stop"))return 2;
            using(var p=Process.Start(new ProcessStartInfo(app,args.Length==0?"":"stop"){
                UseShellExecute=false,WorkingDirectory=dir
            }))return 0;
        }catch(Exception){return 9;}
    }
}
