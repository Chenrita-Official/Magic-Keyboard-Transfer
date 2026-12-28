using System;
using System.Collections.Generic;
using System.Windows.Forms;
using H=MagicKeyboardTransfer.Headsets;

class HeadsetTests {
    static void Check(bool result,string label){
        if(!result)throw new Exception(label);
    }
    [STAThread] static void Main(){
        const string a="112233445566";
        Func<string,string> id=svc=>@"BTHENUM\{0000"+svc+@"-0000-1000-8000-00805F9B34FB}_VID\9&123&0&"+a+"_C00000000";
        string sink=id("110B"),hf=id("111E"),hs=id("1108");
        var nodes=new[]{sink,hf,hs,id("111F"),id("110A"),id("1124"),hf.Replace(a,"111111111111")};
        var stereo=new List<Guid>{H.Service(0x110b)};
        var services=new List<Guid>(stereo){H.Service(0x111e),H.Service(0x1108),H.Service(0x111f)};
        Check(H.Match(a,"Phone",new[]{id("111F"),id("110A")},i=>1,services,0)==null,"phone");
        Check(H.Match(a,"LE",new[]{sink.Replace("BTHENUM","BTHLEDEVICE")},i=>1,services,0)==null,"LE");
        Check(H.Match(a,"unknown",nodes,i=>-1,services,0)==null,"fault");
        Check(H.Match(a,"speaker",nodes,i=>1,stereo,0)==null,"no hands-free");
        var t=H.Match(a,"AirPods Pro",nodes,i=>1,services,0);
        Check(t.roles==3&&t.mask==3&&H.Label(t,0,false)=="禁用 AirPods Pro 免提功能","on");
        var off=H.Match(a,"Bose QuietComfort Ultra",new[]{sink},i=>1,stereo,3);
        Check(!off.On&&H.Label(off,0,false)=="禁用 Bose QC Ultra 免提功能","off");
        foreach(string name in new[]{"AirPods 4 - Find My","AirPods Max","Unknown"}){
            var device=H.Match(a,name,nodes,i=>1,services,0);
            string expected=name=="Unknown"?"禁用蓝牙耳机免提功能":name=="AirPods Max"?"禁用 AirPods Max 免提功能":"禁用 AirPods 免提功能";
            using(var enabled=H.Item(0,new List<H.Target>{device})){
                device.mask=0;
                using(var disabled=H.Item(0,new List<H.Target>{device}))
                    Check(enabled.Text==expected&&disabled.Text==expected&&!enabled.Checked&&disabled.Checked,name);
            }
        }
        var log=new List<int>();
        Check(!H.Apply(t,(i,on)=>{log.Add(on?i:-i);return i!=0x1108;},on=>true)
            &&log.Count==3&&log[2]==0x111e,"rollback");
        log.Clear();
        Check(H.Apply(off,(i,on)=>{log.Add(i);return on;},on=>on)&&log.Count==2&&!log.Contains(0x110b),"enable");
        Check(H.Apply(t,(i,on)=>!on&&(i==0x111e||i==0x1108),on=>!on),"disable");
        Check(H.Execute("invalid")==2,"invalid argument");
        for(int l=0;l<5;l++){
            using(var none=H.Item(l,new List<H.Target>()))Check(!none.Enabled,"none");
            using(var one=H.Item(l,new List<H.Target>{t}))using(var disabled=H.Item(l,new List<H.Target>{off}))
                Check(one.Enabled&&!one.HasDropDownItems&&!one.Checked&&disabled.Checked&&one.Text.Contains("AirPods Pro")&&disabled.Text.Contains("Bose QC Ultra"),"single");
            using(var multiple=H.Item(l,new List<H.Target>{t,off})){
                Check(multiple.DropDownItems.Count==2&&!((ToolStripMenuItem)multiple.DropDownItems[0]).Checked&&((ToolStripMenuItem)multiple.DropDownItems[1]).Checked,"multi");
                multiple.DropDown.Dispose();
            }
        }
        Console.WriteLine("PASS: profile isolation, states, rollback, menu x5");
    }
}
