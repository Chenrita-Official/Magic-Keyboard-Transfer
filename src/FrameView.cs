using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO;
using System.ComponentModel;

partial class MagicKeyboardTransfer {
 internal static class FrameView {
    const string Scm="advapi32.dll", Kernel="kernel32.dll";
    const int Stopped=1, Starting=2, Stopping=3, Running=4;
    const int Ok=0, Waiting=20003, Denied=5, Missing=1060, Unsafe=20001, Timeout=20002;
    static bool busy;
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_List_SizeW(out int length,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] ids,int length,uint flags);
    internal static bool NvidiaDisplay(string id){
        return id.StartsWith(@"PCI\VEN_10DE&",StringComparison.OrdinalIgnoreCase);
    }
    internal static bool Supported(){
        const string display="{4d36e968-e325-11ce-bfc1-08002be10318}";
        const uint presentClass=0x300;
        for(int i=0;i<3;i++){
            int size;
            if(CM_Get_Device_ID_List_SizeW(out size,display,presentClass)!=0||size<2)return false;
            char[] ids=new char[size];
            if(CM_Get_Device_ID_ListW(display,ids,size,presentClass)==0)
                return Array.Exists(new string(ids).Split('\0'),NvidiaDisplay);
        }
        return false;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Status {
        public int type,state,controls,exit,specific,checkpoint,hint,pid,flags;
    }
    [DllImport(Scm,SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr OpenSCManager(string host,string db,int access);
    [DllImport(Scm,SetLastError=true,CharSet=CharSet.Unicode)] static extern IntPtr OpenService(IntPtr manager,string name,int access);
    [DllImport(Scm)] static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport(Scm,SetLastError=true)] static extern bool QueryServiceStatusEx(IntPtr svc,int level,out Status status,int size,out int bytes);
    [DllImport(Scm,SetLastError=true)] static extern bool ControlService(IntPtr svc,int control,out Status status);
    [DllImport(Scm,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool StartService(IntPtr svc,int count,IntPtr args);
    [DllImport(Kernel,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,int flags,System.Text.StringBuilder path,ref int size);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Entry {
        public int size,usage,pid;
        public UIntPtr heap;
        public int module,threads,parent,priority,flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string name;
    }
    [DllImport(Kernel)] static extern IntPtr CreateToolhelp32Snapshot(int flags,int pid);
    [DllImport(Kernel,CharSet=CharSet.Unicode)] static extern bool Process32First(IntPtr snapshot,ref Entry entry);
    [DllImport(Kernel,CharSet=CharSet.Unicode)] static extern bool Process32Next(IntPtr snapshot,ref Entry entry);
    [DllImport(Kernel)] static extern bool CloseHandle(IntPtr handle);
    static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\FrameViewSDK");
    static readonly string mainPath=Path.Combine(root,"nvfvsdksvc_x64.exe");
    static readonly string childPath=Path.Combine(root,@"bin\PresentMon_x64.exe");
    static bool Image(Process p,string path){
        int size=32768;
        var buf=new System.Text.StringBuilder(size);
        return !p.HasExited&&QueryFullProcessImageName(p.Handle,0,buf,ref size)&&
            String.Equals(buf.ToString(),path,StringComparison.OrdinalIgnoreCase);
    }
    static bool IsChild(int pid,int parent){
        IntPtr snap=CreateToolhelp32Snapshot(2,0);
        if(snap==new IntPtr(-1))return false;
        try{
            Entry e=new Entry{size=Marshal.SizeOf(typeof(Entry))};
            for(bool more=Process32First(snap,ref e);more;more=Process32Next(snap,ref e))
                if(e.pid==pid)return e.parent==parent;
            return false;
        }finally{CloseHandle(snap);}
    }
    static Process Collector(Process owner){
        if(!Image(owner,mainPath))return null;
        IntPtr snap=CreateToolhelp32Snapshot(2,0);
        if(snap==new IntPtr(-1))return null;
        try{
            Entry e=new Entry{size=Marshal.SizeOf(typeof(Entry))};
            for(bool more=Process32First(snap,ref e);more;more=Process32Next(snap,ref e)){
                if(e.parent!=owner.Id||!String.Equals(e.name,"PresentMon_x64.exe",StringComparison.OrdinalIgnoreCase))continue;
                Process child=null;
                try{
                    child=Process.GetProcessById(e.pid);
                    if(Image(child,childPath)&&IsChild(child.Id,owner.Id)&&child.StartTime.ToUniversalTime()>=owner.StartTime.ToUniversalTime()&&!owner.HasExited){
                        Process found=child;child=null;return found;
                    }
                }catch(ArgumentException){}catch(InvalidOperationException){}catch(Win32Exception){}
                finally{if(child!=null)child.Dispose();}
            }
        }finally{CloseHandle(snap);}
        return null;
    }
    static Status Read(IntPtr svc){
        Status s;int bytes;
        if(!QueryServiceStatusEx(svc,0,out s,Marshal.SizeOf(typeof(Status)),out bytes))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if((s.type&0x30)!=0x10)throw new Win32Exception(Unsafe);
        return s;
    }
    internal static int Phase(Status s,int oldPid,long elapsed){
        if(s.pid!=oldPid||oldPid<=0||elapsed<2000)return 0;
        if(s.state==Stopping)return elapsed>=3000?2:1;
        return s.state==Running?1:0;
    }
    static int Cycle(IntPtr svc){
        var clock=Stopwatch.StartNew();
        Status s=Read(svc);
        while(s.state==Starting&&clock.ElapsedMilliseconds<10000){Thread.Sleep(100);s=Read(svc);}
        if(s.state!=Running&&s.state!=Stopping&&s.state!=Stopped)return Unsafe;
        Process old=null;
        Task<int> stop=null;
        try{
            if(s.state!=Stopped){
                if(s.pid<=0)return Unsafe;
                old=Process.GetProcessById(s.pid);
                // Hold the original process handle throughout the stop, including PID rechecks.
                if(!Image(old,mainPath)||Read(svc).pid!=old.Id)return Unsafe;
                clock.Restart();
                if(s.state==Running){
                    // ControlService can block while the service handles STOP.
                    stop=Task.Run(delegate{
                        Status ignored;
                        return ControlService(svc,1,out ignored)?0:Marshal.GetLastWin32Error();
                    });
                }
                bool childTried=false,mainTried=false;
                long childAt=0;
                while(true){
                    s=Read(svc);
                    if(s.state==Stopped||s.state==Starting||s.pid!=old.Id||old.HasExited)break;
                    if(stop!=null&&stop.IsCompleted&&stop.Result!=0&&s.state==Running)return stop.Result;
                    long elapsed=clock.ElapsedMilliseconds;
                    if(elapsed>15000)return Timeout;
                    int phase=Phase(s,old.Id,elapsed);
                    if(!childTried&&phase>=1&&(s.state==Stopping||(stop!=null&&!stop.IsCompleted))){
                        childTried=true;
                        using(var child=Collector(old)){
                            if(child!=null&&Phase(Read(svc),old.Id,elapsed)>0&&!old.HasExited&&!child.HasExited&&
                               (stop==null||!stop.IsCompleted||stop.Result==0)){
                                try{child.Kill();}catch(InvalidOperationException){}catch(Win32Exception){if(!child.HasExited)throw;}
                            }
                        }
                        childAt=clock.ElapsedMilliseconds;
                    }else if(phase==2&&childTried&&!mainTried&&elapsed-childAt>=1000){
                        mainTried=true;
                        if(Image(old,mainPath)&&Phase(Read(svc),old.Id,elapsed)==2&&!old.HasExited){
                            try{old.Kill();}catch(InvalidOperationException){}catch(Win32Exception){if(!old.HasExited)throw;}
                        }
                    }
                    Thread.Sleep(50);
                }
            }
            clock.Restart();
            bool started=false;
            while(clock.ElapsedMilliseconds<20000){
                s=Read(svc);
                if(s.state==Stopped&&!started){
                    started=true;
                    if(!StartService(svc,0,IntPtr.Zero)){
                        int error=Marshal.GetLastWin32Error();
                        if(error!=1056)return error; // automatic recovery won the race
                    }
                }
                if(s.state==Running&&s.pid>0&&(old==null||s.pid!=old.Id)){
                    using(var current=Process.GetProcessById(s.pid)){
                        if(!Image(current,mainPath))return Unsafe;
                        for(int i=0;i<30;i++){
                            s=Read(svc);
                            if(s.state!=Running||s.pid!=current.Id||current.HasExited)break;
                            using(var child=Collector(current)){
                                if(child!=null&&!child.HasExited)return Ok;
                            }
                            Thread.Sleep(200);
                        }
                        s=Read(svc);
                        if(s.state==Running&&s.pid==current.Id&&!current.HasExited)return Waiting;
                    }
                }
                Thread.Sleep(100);
            }
            return Timeout;
        }finally{
            if(old!=null)old.Dispose();
            if(stop!=null)stop.Wait();
        }
    }
    internal static int Execute(){
        if(!Supported())return Unsafe;
        IntPtr manager=OpenSCManager(null,null,1);
        if(manager==IntPtr.Zero)return Marshal.GetLastWin32Error();
        try{
            IntPtr svc=OpenService(manager,"FvSvc",4|16|32);
            if(svc==IntPtr.Zero)return Marshal.GetLastWin32Error();
            try{return Cycle(svc);}
            finally{CloseServiceHandle(svc);}
        }catch(Win32Exception e){return e.NativeErrorCode==Denied?Unsafe:e.NativeErrorCode;}
        catch(Exception){return Unsafe;}
        finally{CloseServiceHandle(manager);}
    }
    static int Run(){
        int code=Execute();
        if(code!=Denied)return code;
        using(var proc=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--restart-frameview"){
            UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory
        })){
            proc.WaitForExit();return proc.ExitCode;
        }
    }
    static string Result(int code,int lang){
        if(code==Ok)return new[]{"NVIDIA 性能监控已重启，采集进程运行正常。","NVIDIA performance monitoring and capture restarted.","NVIDIA パフォーマンス監視と収集を再起動しました。","NVIDIA 성능 모니터링 및 수집을 다시 시작했습니다.","NVIDIA 效能監控已重新啟動，採集程序運作正常。"}[lang];
        if(code==Waiting)return new[]{"FvSvc 已运行，尚未检测到采集进程。","FvSvc is running. Capture has not been detected yet.","FvSvc は実行中ですが、収集プロセスは未検出です。","FvSvc 실행 중, 수집 프로세스가 감지되지 않았습니다.","FvSvc 已執行，尚未偵測到採集程序。"}[lang];
        string reason=code==Missing?new[]{"未安装 NVIDIA FrameView SDK 服务。","NVIDIA FrameView SDK service is not installed.","NVIDIA FrameView SDK サービスがありません。","NVIDIA FrameView SDK 서비스가 없습니다.","未安裝 NVIDIA FrameView SDK 服務。"}[lang]:
            code==Unsafe?new[]{"无法确认服务或进程归属。","Service or process identity could not be verified.","サービスまたはプロセスを確認できません。","서비스 또는 프로세스를 확인할 수 없습니다.","無法確認服務或程序歸屬。"}[lang]:
            code==Timeout?new[]{"等待服务状态变化超时。","Timed out waiting for FvSvc.","FvSvc がタイムアウトしました。","FvSvc 응답 시간 초과.","等待服務狀態變更逾時。"}[lang]:
            new Win32Exception(code).Message;
        return new[]{"NVIDIA 性能监控重启失败","NVIDIA performance monitor restart failed","NVIDIA パフォーマンス監視の再起動に失敗","NVIDIA 성능 모니터링 재시작 실패","NVIDIA 效能監控重新啟動失敗"}[lang]+"\n"+reason;
    }
    internal static async void Restart(ToolStripMenuItem item,int lang){
        if(busy)return;
        busy=true;item.Enabled=false;
        string message;
        try{message=Result(await Task.Run((Func<int>)Run),lang);}
        catch(Win32Exception e){if(e.NativeErrorCode==1223)return;message=Result(e.NativeErrorCode,lang);}
        catch(Exception e){message=e.Message;}
        finally{busy=false;if(!item.IsDisposed)item.Enabled=true;}
        AppDialog.Show(message,Title);
    }
 }
}
