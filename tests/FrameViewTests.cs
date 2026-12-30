using System;
using F=MagicKeyboardTransfer.FrameView;
class FrameViewTests {
    static void Check(bool value){if(!value)throw new Exception("FrameView check failed");}
    static void Main(){
        Check(F.NvidiaDisplay(@"PCI\VEN_10DE&DEV_2C59"));
        Check(!F.NvidiaDisplay(@"PCI\VEN_1002&DEV_150E"));
        Check(!F.NvidiaDisplay(@"ROOT\DISPLAY\0000"));
        var s=new F.Status{pid=42,state=3};
        Check(F.Phase(s,42,1999)==0);
        Check(F.Phase(s,42,2000)==1);
        Check(F.Phase(s,42,2999)==1);
        Check(F.Phase(s,42,3000)==2);
        Check(F.Phase(s,43,5000)==0);
        s.state=4;Check(F.Phase(s,42,4000)!=2);
        s.state=1;Check(F.Phase(s,42,4000)==0);
        s.state=2;Check(F.Phase(s,42,4000)==0);
        Console.WriteLine("PASS: NVIDIA filter, 2s/3s thresholds, PID replacement, service states");
    }
}
