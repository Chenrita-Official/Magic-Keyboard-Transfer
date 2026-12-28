using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class MagicKeyboardTransfer {
 internal static class Headsets {
    const string Bt="bthprops.cpl", Cm="cfgmgr32.dll";
    [StructLayout(LayoutKind.Sequential)]
    struct Search {
        public int size, authenticated, remembered, unknown, connected, inquiry;
        public byte timeout;
        public IntPtr radio;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Device {
        public int size;
        public ulong address;
        public int deviceClass, connected, remembered, authenticated;
        // Two SYSTEMTIME values
        public long seen1,seen2,used1,used2;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=248)] public string name;
    }
    [DllImport(Bt,SetLastError=true)] static extern IntPtr BluetoothFindFirstDevice(ref Search query,ref Device device);
    [DllImport(Bt,SetLastError=true)] static extern bool BluetoothFindNextDevice(IntPtr cursor,ref Device device);
    [DllImport(Bt)] static extern bool BluetoothFindDeviceClose(IntPtr cursor);
    [DllImport(Cm,CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_ID_List_SizeW(out int length,string filter,uint flags);
    [DllImport(Cm,CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_ID_ListW(string filter,[Out] char[] ids,int length,uint flags);
    [DllImport(Cm,CharSet=CharSet.Unicode)] static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport(Cm)] static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);
    internal class Target {
        public string address,name,stereo;
        public int roles;
        public int mask;
        public string Token {get{return address+"-"+roles+"-"+mask;}}
        public bool On {get{return mask!=0;}}
    }
    static string[] Nodes(){
        const int presentEnumerator=0x101;
        for(int i=0;i<3;i++){
            int length;
            if(CM_Get_Device_ID_List_SizeW(out length,"BTHENUM",presentEnumerator)!=0)break;
            var buffer=new char[length];
            if(CM_Get_Device_ID_ListW("BTHENUM",buffer,length,presentEnumerator)==0)
                return new string(buffer).Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
        }
        throw new InvalidOperationException();
    }
    // Only accept remote audio sink, hands-free unit and headset roles.
    internal static int Profile(string id,string address){
        string[] parts=id.ToUpperInvariant().Split('\\');
        if(parts.Length!=3||parts[0]!="BTHENUM"||!parts[2].Contains("&"+address+"_"))return 0;
        foreach(int service in new[]{0x110b,0x111e,0x1108,0x1131})
            if(parts[1].StartsWith("{0000"+service.ToString("X4")+"-0000-1000-8000-00805F9B34FB}",StringComparison.Ordinal))
                return service;
        return 0;
    }
    static int Status(string id){
        uint node;
        uint status,problem;
        if(CM_Locate_DevNodeW(out node,id,0)!=0||CM_Get_DevNode_Status(out status,out problem,node,0)!=0)return -1;
        if(problem==22)return 0; // CM_PROB_DISABLED
        return problem==0&&(status&8)!=0 ? 1 : -1; // DN_STARTED
    }
    static readonly int[] Roles={0x111e,0x1108,0x1131};
    const string History=PrefPath+@"\HeadsetProfiles";
    // Only remember which roles can be restored. Never infer live state from history.
    static int Known(string address){
        try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(History,address,0))&7;}
        catch(Exception){return 0;}
    }
    internal static Target Match(string address,string name,string[] nodes,Func<string,int> state,List<Guid> services,int known){
        var t=new Target{address=address,name=name};
        if(!services.Contains(Service(0x110b)))return null;
        foreach(string id in nodes){
            int profile=Profile(id,address);
            if(profile==0x110b&&state(id)==1)t.stereo=id;
        }
        if(t.stereo==null)return null;
        for(int i=0;i<Roles.Length;i++)
            if(services.Contains(Service(Roles[i])))t.mask|=1<<i;
        t.roles=t.On?t.mask:known;
        return t.roles==0?null:t;
    }
    internal static List<Target> Read(){
        var result=new List<Target>();
        var q=new Search{size=Marshal.SizeOf(typeof(Search)),connected=1};
        var d=new Device{size=Marshal.SizeOf(typeof(Device))};
        IntPtr cursor=BluetoothFindFirstDevice(ref q,ref d);
        if(cursor==IntPtr.Zero){
            int error=Marshal.GetLastWin32Error();
            if(error!=259&&error!=1168&&error!=0)throw new System.ComponentModel.Win32Exception(error);
            return result;
        }
        try{
            string[] ids=Nodes();
            do {
                if(d.connected==0)continue;
                string address=d.address.ToString("X12");
                if(!Array.Exists(ids,id=>Profile(id,address)==0x110b))continue;
                var item=Match(address,d.name,ids,Status,Installed(IntPtr.Zero,d),Known(address));
                if(item!=null&&!result.Exists(t=>t.address==address))result.Add(item);
            }while(BluetoothFindNextDevice(cursor,ref d));
            int error=Marshal.GetLastWin32Error();
            if(error!=259&&error!=0)throw new System.ComponentModel.Win32Exception(error);
        }finally{BluetoothFindDeviceClose(cursor);}
        return result;
    }

    [DllImport(Bt,SetLastError=true)] static extern IntPtr BluetoothFindFirstRadio(ref int size,out IntPtr radio);
    [DllImport(Bt)] static extern bool BluetoothFindNextRadio(IntPtr find,out IntPtr radio);
    [DllImport(Bt)] static extern bool BluetoothFindRadioClose(IntPtr find);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport(Bt)] static extern uint BluetoothGetDeviceInfo(IntPtr radio,ref Device d);
    [DllImport(Bt)] static extern uint BluetoothEnumerateInstalledServices(IntPtr radio,ref Device d,ref int count,[Out] Guid[] services);
    [DllImport(Bt)] static extern uint BluetoothSetServiceState(IntPtr radio,ref Device d,ref Guid service,int flags);
    internal static Guid Service(int id){return new Guid("0000"+id.ToString("X4")+"-0000-1000-8000-00805F9B34FB");}
    static List<Guid> Installed(IntPtr radio,Device d){
        var values=new Guid[128];
        int count=values.Length;
        uint rc=BluetoothEnumerateInstalledServices(radio,ref d,ref count,values);
        if(rc!=0)throw new System.ComponentModel.Win32Exception((int)rc);
        return new List<Guid>(values).GetRange(0,count);
    }
    static int WithRadio(string address,Func<IntPtr,Device,int> use){
        int size=4;
        IntPtr radio;
        IntPtr find=BluetoothFindFirstRadio(ref size,out radio);
        if(find==IntPtr.Zero)return 2;
        try{
            do{
                try{
                    var d=new Device{size=Marshal.SizeOf(typeof(Device)),address=Convert.ToUInt64(address,16)};
                    if(BluetoothGetDeviceInfo(radio,ref d)==0&&d.connected!=0)return use(radio,d);
                }finally{CloseHandle(radio);}
            }while(BluetoothFindNextRadio(find,out radio));
        }finally{BluetoothFindRadioClose(find);}
        return 2;
    }
    internal static bool Apply(Target t,Func<int,bool,bool> set,Func<bool,bool> verify){
        var changed=new Stack<int>();
        bool done=false;
        try{
            for(int i=0;i<Roles.Length;i++){
                if((t.roles&(1<<i))==0)continue;
                if(!set(Roles[i],!t.On))return false;
                changed.Push(Roles[i]);
            }
            done=verify(!t.On);
            return done;
        }finally{
            if(!done)while(changed.Count>0)set(changed.Pop(),t.On);
        }
    }
    internal static int Execute(string token){
        // Only three fixed remote call roles are allowed; never accept a device path.
        var parts=token.Split('-');
        int roles;
        if(parts.Length!=3||parts[0].Length!=12||!int.TryParse(parts[1],out roles)||roles<1||roles>7)return 2;
        return WithRadio(parts[0],delegate(IntPtr radio,Device d){
            var t=Match(d.address.ToString("X12"),d.name,Nodes(),Status,Installed(radio,d),roles);
            if(t==null||t.Token!=token)return 2;
            return Apply(t,delegate(int role,bool on){
                Guid service=Service(role);
                return BluetoothSetServiceState(radio,ref d,ref service,on?1:0)==0;
            },delegate(bool on){
                for(int attempt=0;attempt<20;attempt++){
                    var services=Installed(radio,d);
                    bool ok=services.Contains(Service(0x110b))&&Status(t.stereo)==1;
                    for(int i=0;i<Roles.Length;i++){
                        bool expected=on&&(t.roles&(1<<i))!=0;
                        if(services.Contains(Service(Roles[i]))!=expected)ok=false;
                    }
                    if(ok)return true;
                    Thread.Sleep(150);
                }
                return false;
            })?0:3;
        });
    }
    static readonly string[][] labels={
        new[]{"蓝牙耳机","Bluetooth headset","Bluetooth ヘッドセット","Bluetooth 헤드셋","藍牙耳機"},
        new[]{"禁用{0}免提功能","Disable hands-free audio for {0}","{0} のハンズフリーを無効にする","{0} 핸즈프리 기능 사용 안 함","停用{0}免持功能"},
        new[]{"已恢复免提功能","Hands-free audio restored","ハンズフリーを復元しました","핸즈프리 기능 복원됨","已恢復免持功能"},
        new[]{"已禁用免提功能","Hands-free audio disabled","ハンズフリーを無効にしました","핸즈프리 기능 비활성화됨","已停用免持功能"},
        new[]{"切换失败，请检查权限及耳机连接后重试。","Switch failed. Check permissions and reconnect the headset.","切り替え失敗。権限と接続を確認してください。","전환 실패. 권한과 연결을 확인하세요.","切換失敗，請檢查權限及耳機連線。"},
        new[]{"状态已变化，请重新打开菜单。","State changed. Reopen the menu.","状態が変わりました。メニューを開き直してください。","상태 변경됨. 메뉴를 다시 여세요.","狀態已變更，請重新開啟選單。"},
        new[]{"无法读取","Unavailable","取得不可","확인 불가","無法讀取"}
    };
    internal static string Label(Target t,int lang,bool multiple){
        string model=labels[0][lang];
        string n=(t==null?"":t.name??"").ToUpperInvariant().Replace(" ","").Replace("-","");
        if(n.Contains("AIRPODS"))model=n.Contains("AIRPODSPRO")?"AirPods Pro":n.Contains("AIRPODSMAX")?"AirPods Max":"AirPods";
        else if(n.Contains("QCULTRA")||n.Contains("QUIETCOMFORTULTRA"))model="Bose QC Ultra";
        if(multiple&&t!=null)return model+" · "+t.address.Substring(8);
        if((lang==0||lang==4)&&model!=labels[0][lang])model=" "+model+" ";
        return String.Format(labels[1][lang],model);
    }
    static bool busy;
    static async void Toggle(Target t,int lang){
        if(busy)return;
        busy=true;
        string message=labels[4][lang];
        try{
            await Task.Delay(200);
            if(t.On)Microsoft.Win32.Registry.SetValue(History,t.address,t.roles,Microsoft.Win32.RegistryValueKind.DWord);
            int code=await Task.Run(delegate{
                var info=new ProcessStartInfo(Application.ExecutablePath,"--headset "+t.Token){
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden,
                    WorkingDirectory=Environment.SystemDirectory};
                using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}
            });
            if(code==2)message=labels[5][lang];
            if(code==0){
                Target current=await Task.Run(()=>Read().Find(x=>x.address==t.address));
                if(current!=null&&current.On!=t.On)message=Label(current,lang,true)+"\n"+labels[current.On?2:3][lang];
                else message=labels[5][lang];
            }
        }catch(System.ComponentModel.Win32Exception e){if(e.NativeErrorCode==1223)return;}
        catch(Exception){}
        finally{busy=false;}
        AppDialog.Show(message,Title);
    }
    internal static ToolStripMenuItem Item(int lang,List<Target> list){
        bool multi=list!=null&&list.Count>1;
        Target one=list!=null&&list.Count==1?list[0]:null;
        var item=new ToolStripMenuItem(Label(one,lang,false)){Enabled=!busy&&(multi||one!=null),Checked=one!=null&&!one.On};
        if(list==null)item.ToolTipText=labels[6][lang];
        if(one!=null)item.Click+=delegate{Toggle(one,lang);};
        if(multi){
            var sub=new Popup();
            item.DropDown=sub;
            foreach(var entry in list){
                Target t=entry;
                var row=new ToolStripMenuItem(Label(t,lang,true)){Checked=!t.On};
                row.Click+=delegate{Toggle(t,lang);};
                sub.Items.Add(row);
            }
        }
        return item;
    }
 }
}
