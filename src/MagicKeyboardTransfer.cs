using System.Drawing;
using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
[assembly:System.Reflection.AssemblyFileVersion("1.3.5.0")]
[assembly:System.Reflection.AssemblyTitle("Magic Tray Tool")]
[assembly:System.Reflection.AssemblyProduct("Magic Tray Tool")]
partial class MagicKeyboardTransfer {
 delegate IntPtr Hook(int n,IntPtr w,IntPtr l);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int k,Hook h,IntPtr m,uint t);
 [DllImport("user32.dll",SetLastError=true)] static extern bool UnhookWindowsHookEx(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int n,IntPtr w,IntPtr l);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string s);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern void keybd_event(byte k,byte scan,uint flags,UIntPtr extra);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,IntPtr p);
 [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint t);
 const string Title="Magic Tray Tool", RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 [DllImport("kernel32.dll")] static extern int GetUserGeoID(int kind);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetGeoInfoW(int id,int kind,System.Text.StringBuilder result,int length,int lang);
 [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();
 static double Coord(int id,int kind){
 var b=new System.Text.StringBuilder(64);double x;
 return GetGeoInfoW(id,kind,b,64,0)>0&&double.TryParse(b.ToString(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out x)?x*Math.PI/180:double.NaN;}
 static int Language(string code,int geo){
 switch(code){case "zh":return 0;case "en":return 1;case "ja":return 2;case "ko":return 3;}
 double lat=Coord(geo,2),lon=Coord(geo,3),best=-2;int choice=1;
 string[] groups={"CN TW HK MO","GB US CA AU NZ IE SG IN PH ZA NG KE GH PK MY JM TT BS BZ FJ PG UG TZ BW ZM ZW MT","JP","KR KP"};
 for(int j=0;j<groups.Length;j++)foreach(string country in groups[j].Split(' ')){
 try{int id=new System.Globalization.RegionInfo(country).GeoId;
 double a=Coord(id,2),b=Coord(id,3);
 double score=Math.Sin(lat)*Math.Sin(a)+Math.Cos(lat)*Math.Cos(a)*Math.Cos(lon-b);
 if(score>best){best=score;choice=j;}}catch(ArgumentException){}}
 return choice;}
 static string[][] labels={
 new[]{"开机启动","退出","无法更改开机启动设置。"},
 new[]{"Start at sign-in","Quit","Could not change the startup setting."},
 new[]{"ログイン時に起動","終了","起動設定を変更できませんでした。"},
 new[]{"로그인 시 자동 실행","종료","자동 실행 설정을 변경할 수 없습니다."},
 new[]{"開機啟動","結束","無法變更開機啟動設定。"}};
 static int Preference(string name,int fallback){
     try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(PrefPath,name,fallback)??fallback);}
     catch(Exception){return fallback;}
 }
 static void SaveOption(string name,int value){
     Microsoft.Win32.Registry.SetValue(PrefPath,name,value,Microsoft.Win32.RegistryValueKind.DWord);
 }
 // Zero follows Windows. Explicit choices use the locale index plus one.
 static int LanguageChoice(){
     int choice=Preference("MenuLanguage",0);
     return choice>=1&&choice<=labels.Length?choice:0;
 }
 static int Locale(){
     int choice=LanguageChoice();
     return choice==0?SystemLocale():choice-1;
 }
 static int SystemLocale(){
 try{var c=System.Globalization.CultureInfo.GetCultureInfo(GetUserDefaultUILanguage());
 if(c.Parent.Name=="zh-Hant"||c.Name=="zh-Hant")return 4;
 return Language(c.TwoLetterISOLanguageName,GetUserGeoID(16));}catch(ArgumentException){return 1;}}
 static bool EnabledState(){
 return string.Equals((Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\"+RunPath,Title,"") as string??"").Trim('"'),Application.ExecutablePath,StringComparison.OrdinalIgnoreCase);}
 static void Toggle(){
 using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunPath)){
 if(EnabledState())key.DeleteValue(Title,false);else key.SetValue(Title,"\""+Application.ExecutablePath+"\"");}}
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pt,uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int mode,out uint x,out uint y);
 class Skin:ToolStripRenderer {
 public float scale;public Color bg,fg,line,hover,accent;
 public int D(int v){return (int)Math.Round(v*scale);}
 public void Theme(bool dark){
 bg=dark?Color.FromArgb(38,38,38):Color.FromArgb(252,252,252);
 fg=dark?Color.WhiteSmoke:Color.FromArgb(28,28,28);
 line=dark?Color.FromArgb(84,84,84):Color.FromArgb(210,210,210);
 hover=dark?Color.FromArgb(62,62,62):Color.FromArgb(232,232,232);
 accent=dark?Color.FromArgb(115,205,255):Color.FromArgb(0,95,160);
 if(SystemInformation.HighContrast){bg=SystemColors.Menu;fg=SystemColors.MenuText;hover=SystemColors.Highlight;line=accent=fg;}}
 public Font secondary;
 public ToolStripItem pressed;public bool lit;public Bitmap glass;
 [DllImport("dwmapi.dll")]static extern int DwmGetColorizationColor(out uint value,out bool opaque);
 static readonly double[] weights=GaussianWeights();
 static double[] GaussianWeights(){
     var values=new double[21];
     for(int k=-10;k<=10;k++)values[k+10]=Math.Exp(-k*k/32.0);
     return values;
 }
 // Preserve the original two passes, edge replication and per-pass truncation.
 // Menu rendering is synchronous. Reuse small buffers on the UI thread only.
 [ThreadStatic] static int[] scratch;
 internal static void Blur(Bitmap small){
     int w=small.Width,h=small.Height;
     int lengthNeeded=checked(w*h+Math.Max(w,h)+20);
     if(lengthNeeded<=16384&&(scratch==null||scratch.Length<lengthNeeded))scratch=new int[lengthNeeded];
     var pixels=lengthNeeded<=16384?scratch:new int[lengthNeeded];
     int line=w*h;
     double sum=0;
     foreach(double weight in weights)sum+=weight;
     var data=small.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadWrite,
                             System.Drawing.Imaging.PixelFormat.Format32bppArgb);
     try{
         for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),pixels,y*w,w);
         for(int pass=0;pass<2;pass++){
             int length=pass==0?w:h,count=pass==0?h:w,step=pass==0?1:w;
             for(int n=0;n<count;n++){
                 int start=pass==0?n*w:n;
                 for(int i=0;i<length;i++)pixels[line+i+10]=pixels[start+i*step];
                 for(int k=0;k<10;k++){
                     pixels[line+k]=pixels[line+10];
                     pixels[line+length+10+k]=pixels[line+length+9];
                 }
                 for(int i=0;i<length;i++){
                     double r=0,g=0,b=0;
                     for(int k=0;k<weights.Length;k++){
                         int c=pixels[line+i+k];double weight=weights[k];
                         r+=((c>>16)&255)*weight;g+=((c>>8)&255)*weight;b+=(c&255)*weight;
                     }
                     pixels[start+i*step]=unchecked((int)0xff000000)|((int)(r/sum)<<16)|((int)(g/sum)<<8)|(int)(b/sum);
                 }
             }
         }
         for(int y=0;y<h;y++)Marshal.Copy(pixels,y*w,IntPtr.Add(data.Scan0,y*data.Stride),w);
     }finally{
         small.UnlockBits(data);
         Array.Clear(pixels,0,lengthNeeded);
     }
 }
 public void Frost(Rectangle rect,bool dark){
 if(glass!=null){glass.Dispose();glass=null;}
 if(SystemInformation.HighContrast)return;
 uint color;bool opaque;
 if(DwmGetColorizationColor(out color,out opaque)==0)hover=Color.FromArgb(255,Color.FromArgb((int)color));
 if(Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1))==0)return;
 try{
 int w=rect.Width,h=rect.Height;
 using(var src=new Bitmap(w,h))using(var small=new Bitmap( Math.Max(1,w/D(3)),Math.Max(1,h/D(3)))){
 using(var g=Graphics.FromImage(src))g.CopyFromScreen(rect.Location,Point.Empty,rect.Size);
 using(var g=Graphics.FromImage(small)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.DrawImage(src,0,0,small.Width,small.Height);}
 Blur(small);
 glass=new Bitmap(w,h);
 using(var g=Graphics.FromImage(glass))using(var tint=new SolidBrush(Color.FromArgb(dark?161:183,bg))){
 g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(small,0,0,w,h);g.FillRectangle(tint,0,0,w,h);}
 }}catch(System.ComponentModel.Win32Exception){}}
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){
 e.Graphics.Clear(bg);
 if(glass!=null)e.Graphics.DrawImageUnscaled(glass,0,0);}

 public System.Drawing.Drawing2D.GraphicsPath Round(float x,float y,float w,float h,float diameter){
 var path=new System.Drawing.Drawing2D.GraphicsPath();
 path.AddArc(x,y,diameter,diameter,180,90);path.AddArc(x+w-diameter,y,diameter,diameter,270,90);
 path.AddArc(x+w-diameter,y+h-diameter,diameter,diameter,0,90);path.AddArc(x,y+h-diameter,diameter,diameter,90,90);path.CloseFigure();return path;}
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var p=new Pen(line))using(var path=Round(0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1,D(16)))e.Graphics.DrawPath(p,path);}
 protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var p=new Pen(line))e.Graphics.DrawLine(p,D(8)-e.Item.Bounds.Left,e.Item.Height/2,e.ToolStrip.Width-D(8)-1-e.Item.Bounds.Left,e.Item.Height/2);}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){
 // WinForms positions arrows against the measured text column, before our minimum width.
 var owner=e.Item.Owner;
 if(owner!=null){
     int width=D(10);
     e.ArrowRectangle=new Rectangle(owner.ClientSize.Width-e.Item.Bounds.Left-D(9)-width,0,width,e.Item.Height);
 }
 e.ArrowColor=e.Item.Selected?SystemColors.HighlightText:fg;
 base.OnRenderArrow(e);}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
 var i=e.Item;var g=e.Graphics;bool title=i.Text==Title,hot=i.Enabled&&!title&&(pressed==null?i.Selected:pressed==i&&lit);
 int row=i.Height-(i.Margin.Bottom==0&&i==i.Owner.Items[i.Owner.Items.Count-1]?Math.Max(0,D(5)-2):0);int inset=D(5);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias; if(glass!=null)g.DrawImageUnscaled(glass,-i.Bounds.X,-i.Bounds.Y); if(hot)using(var b=new SolidBrush(hover))using(var path=Round(inset-i.Bounds.Left,0,i.Owner.Width-2*inset-1,row-1,D(9)))g.FillPath(b,path);
 int left=D(title?13:32);bool hc=hot;Color ink=SystemInformation.HighContrast?SystemColors.HighlightText:(hover.R*299+hover.G*587+hover.B*114>160000?Color.Black:Color.White);
 TextRenderer.DrawText(g,i.Text,i.Font,new Rectangle(left,0,i.Width-left-D(6),row),!title&&!i.Enabled?SystemColors.GrayText:hc?ink:fg,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
 var translation=i.Tag as string;
 if(translation!=null&&secondary!=null){
     int x=left+TextRenderer.MeasureText(g,i.Text,i.Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width+D(8);
     var color=hc?ink:fg;
     using(var brush=new SolidBrush(Color.FromArgb(SystemInformation.HighContrast?255:166,color)))
     using(var format=new StringFormat(StringFormat.GenericTypographic)){
         format.LineAlignment=StringAlignment.Center;
         format.FormatFlags|=StringFormatFlags.NoWrap;
         var saved=g.Save();
         g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
         g.DrawString(translation,secondary,brush,new RectangleF(x,0,i.Width-x-D(6),row),format);
         g.Restore(saved);
     }
 }
 if(!title&&((ToolStripMenuItem)i).Checked){
 var state=g.Save();g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 using(var p=new Pen(hc?ink:accent,2*scale))g.DrawLines(p,new[]{new Point(D(14),i.Height/2),new Point(D(18),i.Height/2+D(4)),new Point(D(26),i.Height/2-D(5))});g.Restore(state);}
 }}
 static class SpeakerRepair {
     const string DeviceId = @"ACPI\CSC3556\1";
     const string MediaClass = "{4d36e96c-e325-11ce-bfc1-08002be10318}";
     static bool running;

     [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
     static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
     [DllImport("cfgmgr32.dll")]
     static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);

     internal static bool SameModel(string maker, string product) {
         return String.Equals(maker, "ASUSTeK COMPUTER INC.", StringComparison.OrdinalIgnoreCase)
             && String.Equals(product, "ROG Zephyrus G14 GA403WW_GA403WW", StringComparison.OrdinalIgnoreCase);
     }

     internal static bool Supported() {
         try {
             using (var bios = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                 @"HARDWARE\DESCRIPTION\System\BIOS")) {
                 if (bios == null || !SameModel(bios.GetValue("SystemManufacturer") as string,
                                               bios.GetValue("SystemProductName") as string)) return false;
             }
             uint node;
             return Find(out node);
         } catch (System.Security.SecurityException) { return false; }
           catch (UnauthorizedAccessException) { return false; }
           catch (System.IO.IOException) { return false; }
     }

     internal static bool Find(out uint node) {
         node = 0;
         using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
             @"SYSTEM\CurrentControlSet\Enum\" + DeviceId)) {
             if (key == null ||
                 !String.Equals(key.GetValue("Service") as string,"csaudio",StringComparison.OrdinalIgnoreCase) ||
                 !String.Equals(key.GetValue("ClassGUID") as string,MediaClass,StringComparison.OrdinalIgnoreCase))
                 return false;
         }
         return CM_Locate_DevNodeW(out node, DeviceId, 0) == 0;
     }

     internal static bool Ready() {
         uint node, status, problem;
         return Find(out node) && CM_Get_DevNode_Status(out status,out problem,node,0)==0
             && (status & 8)!=0 && problem==0;
     }

     internal static ProcessStartInfo Command() {
         string system = Environment.SystemDirectory;
         if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
             system = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Sysnative");
         return new ProcessStartInfo(System.IO.Path.Combine(system,"pnputil.exe"),
             "/restart-device \"" + DeviceId + "\"") {
             UseShellExecute=true, Verb="runas", WindowStyle=ProcessWindowStyle.Hidden,
             WorkingDirectory=Environment.SystemDirectory
         };
     }

     internal static async void Restart(int lang) {
         if (running) return;
         running=true;
         string result=null;
         try {
             await System.Threading.Tasks.Task.Delay(350);
             if (!Supported()) {
                 result=new[]{"未找到对应的 Cirrus 功放。","Cirrus amplifier not found.","Cirrus アンプが見つかりません。","Cirrus 앰프를 찾지 못했습니다.","找不到對應的 Cirrus 功放。"}[lang];
             } else {
                 int code=await System.Threading.Tasks.Task.Run(delegate {
                     using (var proc=Process.Start(Command())) {
                         proc.WaitForExit();
                         return proc.ExitCode;
                     }
                 });
                 if (code==3010) {
                     result=new[]{"Windows 提示需要重启电脑才能完成。","Windows requires a restart.","PC の再起動が必要です。","PC를 다시 시작해야 합니다.","Windows 提示需要重新啟動電腦。"}[lang];
                 } else if (code!=0) {
                     throw new System.ComponentModel.Win32Exception(code);
                 } else {
                     for(int i=0;i<20;i++){
                         await System.Threading.Tasks.Task.Delay(300);
                         if(Ready())break;
                     }
                     result=Ready()
                         ? new[]{"Cirrus 功放已重启，设备状态正常。","Cirrus amplifier restarted and ready.","Cirrus アンプを再起動しました。","Cirrus 앰프가 다시 시작되었습니다.","Cirrus 功放已重新啟動，裝置狀態正常。"}[lang]
                         : new[]{"重启命令已完成，功放尚未就绪。","Restart completed, but amplifier is not ready.","アンプはまだ準備中です。","앰프가 아직 준비되지 않았습니다.","重新啟動命令已完成，功放尚未就緒。"}[lang];
                 }
             }
         } catch (Exception error) {
             var winError=error as System.ComponentModel.Win32Exception;
             if(winError!=null && winError.NativeErrorCode==1223)return;
             result=new[]{"功放重启失败","Amplifier restart failed","アンプの再起動に失敗","앰프 재시작 실패","功放重新啟動失敗"}[lang]+"\n"+error.Message;
         } finally { running=false; }
         if(result!=null) AppDialog.Show(result,Title);
     }
 }

 class Popup:ContextMenuStrip {
 readonly bool submenu;
 // Keep the submenu layered across shows so revealing it never recreates its window.
 [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd,uint key,byte alpha,uint flags);
 protected override CreateParams CreateParams {
     get{
         var cp=base.CreateParams;
         if(submenu)cp.ExStyle|=0x80000; // WS_EX_LAYERED
         return cp;
     }
 }
 void SubmenuAlpha(byte alpha){
     if(!SetLayeredWindowAttributes(Handle,0,alpha,2)&&alpha==255)
         Invalidate();
 }
 public bool SuppressOpen;
 protected override void OnOpening(System.ComponentModel.CancelEventArgs e){
     if(SuppressOpen){e.Cancel=true;return;}
     base.OnOpening(e);
 }
 public Popup(){
     submenu=true;ShowImageMargin=false;ShowCheckMargin=false;Renderer=skin;
     SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
     Opening+=delegate{
         if(fade!=null&&!fade.IsDisposed)fade.Finish();
         PerformLayout();Size=GetPreferredSize(Size.Empty);
         ClipCorners();
         SubmenuAlpha(0);
         var parent=OwnerItem;
         if(parent==null||parent.Owner==null)return;
         var root=parent.Owner as Popup;
         workArea=root!=null&&root.placed?root.workArea:Screen.FromControl(parent.Owner).WorkingArea;
         parentRect=parent.Owner.Bounds;
         rowRect=parent.Owner.RectangleToScreen(parent.Bounds);
         PreparePosition(BackColor.GetBrightness()<0.5f);
     };
     Closed+=delegate{if(skin.glass!=null){skin.glass.Dispose();skin.glass=null;}};
 }
 Skin skin=new Skin();Font normal,bold;
 // Move the hidden window first, so WM_DPICHANGED runs before manual font and row sizing.
 void FitOnMonitor(Rectangle area,float scale,bool dark){
     if(!Visible&&MonitorFromWindow(Handle,2)!=MonitorFromPoint(area.Location,2)){
         int x=area.Left+Math.Max(0,(area.Width-Width)/2);
         int y=area.Top+Math.Max(0,(area.Height-Height)/2);
         SetWindowPos(Handle,IntPtr.Zero,x,y,0,0,0x15);
     }
     Fit(scale,dark);
 }
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
 public void Fit(float scale,bool dark){
 skin.scale=scale;skin.Theme(dark);BackColor=skin.bg;
 if(normal!=null){normal.Dispose();bold.Dispose();skin.secondary.Dispose();}
 normal=new Font(SystemFonts.MenuFont.FontFamily,12*scale,FontStyle.Regular,GraphicsUnit.Pixel);
 bold=new Font(normal,FontStyle.Bold);
 skin.secondary=new Font(normal.FontFamily,11*scale,FontStyle.Regular,GraphicsUnit.Pixel);
 int width=skin.D(212);
 foreach(ToolStripItem i in Items){i.Font=!submenu&&i==Items[0]?bold:normal;int extra=i.Tag is string?skin.D(8)+TextRenderer.MeasureText((string)i.Tag,skin.secondary).Width:0;
 width=Math.Max(width,extra+TextRenderer.MeasureText(i.Text,i.Font).Width+skin.D(i is ToolStripMenuItem&&((ToolStripMenuItem)i).HasDropDownItems?60:40));}
 MinimumSize=new Size(width+2,0);Padding=new Padding(1,skin.D(5),1,skin.D(5));
 foreach(ToolStripItem i in Items){
     i.AutoSize=false;
     int gap=Math.Max(0,skin.D(5)-2);
     // WinForms resets the dropdown padding to two pixels during layout.
     if(submenu)i.Margin=new Padding(0,i==Items[0]?gap:0,0,i==Items[Items.Count-1]?gap:0);
     i.Size=new Size(width,i is ToolStripSeparator?skin.D(7):skin.D(29)+(!submenu&&i==Items[Items.Count-1]?gap:0));
 }
 }
 protected override void Dispose(bool disposing){if(disposing)blink.Dispose();base.Dispose(disposing);if(disposing&&normal!=null){normal.Dispose();bold.Dispose();skin.secondary.Dispose();normal=null;}}
 void ClipCorners(){
 if(skin==null||skin.scale<=0||Width<skin.D(16)||Height<skin.D(16))return;
 using(var path=skin.Round(0,0,Width,Height,skin.D(16)))Region=new Region(path);}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);ClipCorners();}
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 Point anchor;
 Point? pressedAt;
 Rectangle workArea,parentRect,rowRect;
 bool placed;
 public void CaptureClick(Point point){pressedAt=point;}
 public void ClearClick(){pressedAt=null;}
 [StructLayout(LayoutKind.Sequential)]
 struct WindowPos {
     public IntPtr hwnd,after;
     public int x,y,cx,cy;
     public uint flags;
 }
 static int Clamp(int value,int min,int max){
     return Math.Max(min,Math.Min(value,max));
 }
 public static Point Place(Rectangle area,Point pt,Size size,int gap){
     int x=pt.X-size.Width;
     int y=pt.Y-size.Height-gap;
     if(y<area.Top+gap)y=pt.Y+gap;
     return new Point(Clamp(x,area.Left+gap,area.Right-size.Width-gap),
                      Clamp(y,area.Top+gap,area.Bottom-size.Height-gap));
 }
 public static Point PlaceChild(Rectangle area,Rectangle parent,Rectangle row,Size size,int gap,int inset){
     int right=area.Right-gap-parent.Right,left=parent.Left-area.Left-gap;
     bool useRight=right>=size.Width||(left<size.Width&&right>=left);
     int x=useRight?parent.Right:parent.Left-size.Width;
     // Align the first row, or the last one when expanding upwards.
     int y=row.Top-inset;
     if(y+size.Height>area.Bottom-gap)y=row.Bottom+inset-size.Height;
     return new Point(Clamp(x,area.Left+gap,area.Right-size.Width-gap),
                      Clamp(y,area.Top+gap,area.Bottom-size.Height-gap));
 }
 Point PositionFor(Size size){
     return submenu?PlaceChild(workArea,parentRect,rowRect,size,skin.D(6),skin.D(5)):
         Place(workArea,anchor,size,skin.D(6));
 }
 void PreparePosition(bool dark){
     placed=true;
     PositionWindow();
     skin.Frost(new Rectangle(PositionFor(Size),Size),dark);
 }
 void PositionWindow(){
     if(!placed||IsDisposed)return;
     var pos=PositionFor(Size);
     SetWindowPos(Handle,new IntPtr(-1),pos.X,pos.Y,0,0,0x11);
 }
 protected override void WndProc(ref Message m){
     base.WndProc(ref m);
     // WinForms may reposition the dropdown again after Opening, including on a DPI change.
     if(m.Msg!=0x46||!placed||m.LParam==IntPtr.Zero)return; // WM_WINDOWPOSCHANGING
     var wp=(WindowPos)Marshal.PtrToStructure(m.LParam,typeof(WindowPos));
     if((wp.flags&3)==3||(wp.flags&0x80)!=0)return;
     Size size=(wp.flags&1)!=0||wp.cx<=0||wp.cy<=0?Size:new Size(wp.cx,wp.cy);
     Point pt=PositionFor(size);
     wp.x=pt.X;wp.y=pt.Y;wp.flags&=~2u;
     Marshal.StructureToPtr(wp,m.LParam,false);
 }
 protected override void OnOpened(EventArgs e){
     try{
         PositionWindow();
         ClipCorners();
         base.OnOpened(e);
         if(Visible)Refresh();
     }finally{if(submenu&&IsHandleCreated&&!IsDisposed)SubmenuAlpha(255);}
 }
 sealed class FadeLayer:IDisposable{
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string text,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr arg);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
 [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,ref Point pos,ref Size size,IntPtr src,ref Point origin,uint key,ref uint blend,uint flags);
 readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer{Interval=15};
 readonly Stopwatch clock=new Stopwatch();
 IntPtr hwnd,dc,bmp,old;Point pos,origin;Size size;
 public bool exitAfter,IsDisposed;
 public double Opacity;
 public FadeLayer(Popup menu){
 pos=menu.Location;size=menu.Size;
 try{
 using(var image=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
 menu.DrawToBitmap(image,new Rectangle(Point.Empty,size));bmp=image.GetHbitmap();}
 dc=CreateCompatibleDC(IntPtr.Zero);old=SelectObject(dc,bmp);
 hwnd=CreateWindowEx(0x080800A8,"STATIC","",unchecked((int)0x80000000),pos.X,pos.Y,size.Width,size.Height,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
 if(hwnd==IntPtr.Zero||old==IntPtr.Zero)throw new InvalidOperationException();
 if(menu.Region!=null)using(var g=menu.CreateGraphics()){IntPtr region=menu.Region.GetHrgn(g);if(SetWindowRgn(hwnd,region,false)==0)DeleteObject(region);}
 frames.Tick+=delegate{double t=clock.Elapsed.TotalMilliseconds/150.0;
 if(t>=1||!Paint(1-t*t*(3-2*t)))Finish();};
 }catch{Dispose();throw;}}
 bool Paint(double alpha){Opacity=alpha;uint blend=((uint)Math.Round(alpha*255))<<16;
 return UpdateLayeredWindow(hwnd,IntPtr.Zero,ref pos,ref size,dc,ref origin,0,ref blend,2);}
 public void Play(){
 if(!Paint(1)||!SetWindowPos(hwnd,new IntPtr(-1),pos.X,pos.Y,size.Width,size.Height,0x50))throw new InvalidOperationException();
 clock.Start();frames.Start();}
 public void Finish(){if(IsDisposed)return;Dispose();if(exitAfter)Application.Exit();}
 public void Dispose(){if(IsDisposed)return;IsDisposed=true;frames.Dispose();
 if(hwnd!=IntPtr.Zero)DestroyWindow(hwnd);
 if(old!=IntPtr.Zero)SelectObject(dc,old);if(dc!=IntPtr.Zero)DeleteDC(dc);if(bmp!=IntPtr.Zero)DeleteObject(bmp);}
 }
 FadeLayer fade;
 void BeginFade(){
 if(!Visible||Width<=0||Height<=0)return;
 try{if(fade!=null&&!fade.IsDisposed)fade.Finish();fade=new FadeLayer(this);fade.Play();}
 catch(Exception){if(fade!=null)fade.Dispose();fade=null;}}

 readonly System.Windows.Forms.Timer blink=new System.Windows.Forms.Timer{Interval=65};
 ToolStripMenuItem updateItem;
 int updateLanguage;
 bool checkQueued;
 void RequestUpdate() {
     if (checkQueued) return;
     checkQueued = true;
     var delay = new System.Windows.Forms.Timer { Interval = 190 };
     delay.Tick += delegate {
         delay.Dispose();
         checkQueued = false;
         if (Visible) Close(ToolStripDropDownCloseReason.CloseCalled);
         Updates.Manual(updateLanguage);
     };
     delay.Start();
 }
 bool quitAfter,acted; bool Accept(ToolStripItem item){if(skin.pressed==null)return true;if(acted||skin.pressed!=item)return false;acted=true;return true;}
 protected override void OnMouseUp(MouseEventArgs e){ if (skin.pressed != null) return;
 if (e.Button == MouseButtons.Left && GetItemAt(e.Location) == updateItem)
     RequestUpdate();
 base.OnMouseUp(e);} protected override bool ProcessCmdKey(ref Message m,Keys k){if(skin.pressed!=null&&k!=Keys.Escape)return true;return base.ProcessCmdKey(ref m,k);} protected override void OnItemClicked(ToolStripItemClickedEventArgs e){
 if(skin.pressed!=null)return;
 if(!submenu&&Visible&&e.ClickedItem.Enabled&&e.ClickedItem is ToolStripMenuItem&&!((ToolStripMenuItem)e.ClickedItem).HasDropDownItems){
 acted=false;skin.pressed=e.ClickedItem;skin.lit=false;quitAfter=e.ClickedItem==Items[Items.Count-1];
 Refresh();blink.Start();}
 base.OnItemClicked(e);}
 protected override void OnClosing(ToolStripDropDownClosingEventArgs e){
 base.OnClosing(e);
 if(blink.Enabled&&skin.pressed!=null&&e.CloseReason==ToolStripDropDownCloseReason.ItemClicked)e.Cancel=true;if(!e.Cancel)BeginFade();}
 protected override void OnClosed(ToolStripDropDownClosedEventArgs e){
 placed=false;blink.Stop();skin.pressed=null;bool quit=quitAfter;quitAfter=false;
 base.OnClosed(e);
 if(quit){if(fade!=null&&!fade.IsDisposed)fade.exitAfter=true;else Application.Exit();}}
 void Pulse(object sender,EventArgs args){
 if(!skin.lit){skin.lit=true;Refresh();return;}
 blink.Stop();Close(ToolStripDropDownCloseReason.ItemClicked);}

 static readonly string[][] languageNames={
     new[]{"简体中文","英语","日语","韩语","繁体中文"},
     new[]{"Simplified Chinese","English","Japanese","Korean","Traditional Chinese"},
     new[]{"中国語（簡体字）","英語","日本語","韓国語","中国語（繁体字）"},
     new[]{"중국어 간체","영어","일본어","한국어","중국어 번체"},
     new[]{"簡體中文","英語","日語","韓語","繁體中文"}
 };
 static ToolStripMenuItem Localized(int lang,params string[] text){
     return new ToolStripMenuItem(text[lang]){Tag=text};
 }
 static void SettingError(int lang){
     AppDialog.Show(new[]{"无法更改设置。","Could not change the setting.","設定を変更できません。","설정을 변경할 수 없습니다.","無法變更設定。"}[lang],Title);
 }
 public Popup(int lang){blink.Tick+=Pulse;
 var t=labels[lang];ShowImageMargin=false;ShowCheckMargin=false;Renderer=skin;
 var effects=Localized(lang,"动态托盘图标","Dynamic tray icon","トレイアイコンの変化","동적 트레이 아이콘","動態系統匣圖示");effects.Checked=dynamicIcon;
 effects.Click+=delegate{if(!Accept(effects))return;
 try{Microsoft.Win32.Registry.SetValue(PrefPath,"DynamicIcon",dynamicIcon?0:1,Microsoft.Win32.RegistryValueKind.DWord);}
 catch(Exception){AppDialog.Show(new[]{"无法保存图标设置。","Could not save icon settings.","アイコン設定を保存できません。","아이콘 설정을 저장할 수 없습니다.","無法儲存圖示設定。"}[lang],Title);return;}
 dynamicIcon=!dynamicIcon;effects.Checked=dynamicIcon;RefreshIcon();};
 var updates=Localized(lang,"自动更新","Automatic updates","自動更新","자동 업데이트","自動更新");updates.Checked=Updates.Enabled();
 updates.Click+=delegate{if(!Accept(updates))return;
 try{Updates.Set(!updates.Checked);updates.Checked=Updates.Enabled();}
 catch(Exception){AppDialog.Show(new[]{"无法保存更新设置。","Could not save update settings.","更新設定を保存できません。","업데이트 설정을 저장할 수 없습니다.","無法儲存更新設定。"}[lang],Title);}};
 var checkNow = Localized(lang,"检查更新…","Check for updates…","アップデートを確認…","업데이트 확인…","檢查更新…");
 updateItem=checkNow; updateLanguage=lang;
 checkNow.Click += delegate {
     if (!Accept(checkNow)) return;
     RequestUpdate();

 };
 var repair=Localized(lang,"重启 Cirrus 功放","Restart Cirrus amp","Cirrus アンプを再起動","Cirrus 앰프 재시작","重新啟動 Cirrus 功放");
 repair.Click+=delegate { if(Accept(repair))SpeakerRepair.Restart(lang); };
 var mapping=Localized(lang,"键位转移","Key remapping","キー割り当ての変更","키 매핑","鍵位轉移");
 mapping.Checked=hook!=IntPtr.Zero;
 mapping.Click+=delegate{
     if(!Accept(mapping))return;
     try{
         bool enable=hook==IntPtr.Zero;
         SetMapping(enable);
         try{SaveOption("KeyRemapping",enable?1:0);}
         catch{SetMapping(!enable);throw;}
     }catch(Exception){SettingError(lang);}
     mapping.Checked=hook!=IntPtr.Zero;
 };
 var start=new ToolStripMenuItem(t[0]){Checked=EnabledState()};
 Items.AddRange(new ToolStripItem[]{new ToolStripMenuItem(Title){Enabled=false},new ToolStripSeparator(),mapping,start,effects,updates,checkNow});
 if (SpeakerRepair.Supported()) {
     Items.Add(new ToolStripSeparator());
     Items.Add(repair);
 } else {
     repair.Dispose();
     Items.Add(new ToolStripSeparator());
 }
 if(FrameView.Supported()){
     var monitor=Localized(lang,"重启 NVIDIA 性能监控","Restart NVIDIA performance monitor","NVIDIA パフォーマンス監視を再起動","NVIDIA 성능 모니터링 재시작","重新啟動 NVIDIA 效能監控");
     monitor.Click+=delegate{if(Accept(monitor))FrameView.Restart(monitor,lang);};
     Items.Add(monitor);
 }
 var headset=Headsets.Item(lang,null);
 Items.Add(headset);
 Items.Add(new ToolStripSeparator());
 var language=Localized(lang,"语言","Language","言語","언어","語言");
 var choices=new Popup();
 language.DropDown=choices;
 var system=Localized(lang,"跟随系统语言","Use system language","システム言語を使用","시스템 언어 사용","跟隨系統語言");
 var options=new[]{system,new ToolStripMenuItem("简体中文"),new ToolStripMenuItem("English"),
     new ToolStripMenuItem("日本語"),new ToolStripMenuItem("한국어"),new ToolStripMenuItem("繁體中文")};
 foreach(int index in new[]{0,1,5,2,3,4}){
     int choice=index;
     var option=options[choice];
     choices.Items.Add(option);
     if(choice==0)choices.Items.Add(new ToolStripSeparator());
     option.Click+=delegate{
         try{
             SaveOption("MenuLanguage",choice);
             AppDialog.Language=Locale();
         }catch(Exception){SettingError(lang);}
     };
 }
 Items.Add(language);
 var exit=new ToolStripMenuItem(t[1]);
 Items.Add(exit);
 Opening+=delegate{if(fade!=null&&!fade.IsDisposed)fade.Finish();anchor=pressedAt??Cursor.Position;pressedAt=null;
 workArea=Screen.FromPoint(anchor).WorkingArea;
 uint x,y;if(GetDpiForMonitor(MonitorFromPoint(anchor,2),0,out x,out y)!=0)x=96;
 bool dark=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
 lang=updateLanguage=AppDialog.Language=Locale();
 t=labels[lang];
 start.Text=t[0];exit.Text=t[1];
 mapping.Checked=hook!=IntPtr.Zero;
 foreach(ToolStripItem item in Items){
     var translations=item.Tag as string[];
     if(translations!=null)item.Text=translations[lang];
 }
 system.Text=((string[])system.Tag)[lang];
 for(int i=1;i<options.Length;i++){
     string translated=languageNames[lang][i-1];
     options[i].Tag=translated;
     options[i].AccessibleName=options[i].Text+" "+translated;
 }
 int selected=LanguageChoice();
 for(int i=0;i<options.Length;i++)options[i].Checked=i==selected;
 choices.FitOnMonitor(workArea,x/96f,dark);
 int slot=Items.IndexOf(headset);
 Items.Remove(headset);
 if(headset.HasDropDownItems)headset.DropDown.Dispose();
 headset.Dispose();
 try{headset=Headsets.Item(lang,Headsets.Read());}
 catch(Exception){headset=Headsets.Item(lang,null);}
 Items.Insert(slot,headset);
 if(headset.HasDropDownItems)((Popup)headset.DropDown).FitOnMonitor(workArea,x/96f,dark);
 FitOnMonitor(workArea,x/96f,dark);start.Checked=EnabledState();PerformLayout();Size=GetPreferredSize(Size.Empty);PreparePosition(dark);}; Closed+=delegate{if(skin.glass!=null){skin.glass.Dispose();skin.glass=null;}};
 start.Click+=delegate{if(!Accept(start))return;try{Toggle();start.Checked=EnabledState();}catch(Exception){AppDialog.Show(t[2],Title);}};
 }}
 [DllImport("imm32.dll")]static extern IntPtr ImmGetDefaultIMEWnd(IntPtr h);
 [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint id,ref GUI info);
 [StructLayout(LayoutKind.Sequential)]struct GUI{public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public Rectangle rect;}
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 static IntPtr Ime(){
 GUI g=new GUI();g.size=Marshal.SizeOf(g);
 uint tid=GetWindowThreadProcessId(GetForegroundWindow(),IntPtr.Zero);
 if((GetKeyboardLayout(tid).ToInt64()&1023)!=4)return IntPtr.Zero;
 return ImmGetDefaultIMEWnd(GetGUIThreadInfo(tid,ref g)&&g.focus!=IntPtr.Zero?g.focus:GetForegroundWindow());}
 static int Cmd(IntPtr h,int cmd,int val){
 IntPtr r;if(h==IntPtr.Zero||SendMessageTimeout(h,0x283,(IntPtr)cmd,(IntPtr)val,2,35,out r)==IntPtr.Zero)return -1;
 return (int)r;}
 static IntPtr oldIme;static int oldOpen,oldMode,shiftKey;
 static System.Windows.Forms.Timer restore=new System.Windows.Forms.Timer{Interval=30};
 static void RestoreMode(){
 restore.Stop();if(oldIme==IntPtr.Zero||oldIme!=Ime())return;
 if(oldOpen>=0&&Cmd(oldIme,5,0)!=oldOpen)Cmd(oldIme,6,oldOpen);
 if(oldOpen==1&&oldMode>=0&&Cmd(oldIme,1,0)!=oldMode)Cmd(oldIme,2,oldMode);}
 static void SwitchMode(){
 if(restore.Enabled)RestoreMode();
 var h=Ime();int open=Cmd(h,5,0);
 if(open<0){Profiles.Change(0);return;}
 if(Profiles.Pinyin()&&open==1){int mode=Cmd(h,1,0);if(mode>=0){Cmd(h,2,mode^1);return;}}
 Cmd(h,6,open==0?1:0);}
 static void WatchShift(int k,bool up){
 if(k!=160&&k!=161&&k!=16){shiftKey=0;return;}
 if(!up&&shiftKey==0&&!Down(16)&&!Down(17)&&!Down(18)&&!Down(91)&&!Down(92)){
 if(restore.Enabled)RestoreMode();shiftKey=k;oldIme=Ime();oldOpen=Cmd(oldIme,5,0);oldMode=Cmd(oldIme,1,0);}
 if(up){if(k==shiftKey&&oldIme!=IntPtr.Zero)restore.Start();shiftKey=0;}}

 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 static NotifyIcon tray;static Control dispatch;
 static Icon[] images=new Icon[4];
 const string PrefPath=@"HKEY_CURRENT_USER\Software\Magic Keyboard Transfer";
 static bool ReadEffects(){try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(PrefPath,"DynamicIcon",1)??1)!=0;}catch(Exception){return true;}}
 static bool dynamicIcon=ReadEffects();
 static int shown=-1;
 static Icon MakeIcon(Icon original,int state){
 using(var b=new Bitmap(32,32))using(var g=Graphics.FromImage(b)){
 g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 if((state&2)==0)g.DrawIcon(original,new Rectangle(0,0,32,32));
 else{
 using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
 path.AddPolygon(new PointF[]{new PointF(16,2.5f),new PointF(30,16),new PointF(23,16),new PointF(23,21),new PointF(9,21),new PointF(9,16),new PointF(2,16)});
 path.AddRectangle(new RectangleF(9,25.5f,14,4));
 foreach(bool edge in new[]{true,false})using(var p=new Pen(edge?Color.FromArgb(175,22,23,28):Color.White,edge?4.8f:2.8f)){
 p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;g.DrawPath(p,path);}}}
 if((state&1)!=0){
 g.FillEllipse(Brushes.White,14,14,18,18);
 using(var green=new SolidBrush(Color.FromArgb(17,183,80)))g.FillEllipse(green,15,15,16,16);
 using(var p=new Pen(Color.White,2.4f)){
 p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;p.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
 g.DrawLines(p,new PointF[]{new PointF(18.8f,23.1f),new PointF(21.8f,26),new PointF(27.3f,20)});}}
 IntPtr h=b.GetHicon();try{return (Icon)Icon.FromHandle(h).Clone();}finally{DestroyIcon(h);}}}
 static void RefreshIcon(){
 if(tray==null)return;
 int state=!dynamicIcon?0:(Control.IsKeyLocked(Keys.CapsLock)?2:0)|((activeKeys!=0||held||space||(shiftKey!=0&&oldIme!=IntPtr.Zero))?1:0);
 if(shown!=state){tray.Icon=images[state];shown=state;}}
 static readonly MethodInvoker refreshAction=RefreshIcon;
 static void QueueIcon(){if(dynamicIcon&&tray!=null)dispatch.BeginInvoke(refreshAction);}

 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder b,int size);
 [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr h,int index);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 delegate bool Visitor(IntPtr h,IntPtr arg);
 [DllImport("user32.dll")]static extern bool EnumWindows(Visitor fn,IntPtr arg);
 static uint OwnerPid(IntPtr h){uint pid;GetWindowThreadProcessId(h,out pid);return pid;}
 static string WindowClass(IntPtr h){var b=new System.Text.StringBuilder(128);GetClassName(h,b,128);return b.ToString();}
 static bool Desktop(IntPtr h){
 string c=WindowClass(h);return h==IntPtr.Zero||h==GetShellWindow()||c=="WorkerW"||c=="Progman"||c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd"||c=="Windows.UI.Core.CoreWindow";}
 static void CloseApplication(IntPtr h){
 uint pid=OwnerPid(h);if(pid==0||Desktop(h))return;
 var windows=new System.Collections.Generic.List<IntPtr>();windows.Add(h);
 if(pid!=OwnerPid(GetShellWindow())&&WindowClass(h)!="ApplicationFrameWindow"&&WindowClass(h)!="#32770"&&GetWindow(h,4)==IntPtr.Zero)
 EnumWindows(delegate(IntPtr other,IntPtr unused){
 if(other!=h&&OwnerPid(other)==pid&&IsWindowVisible(other)&&IsWindowEnabled(other)&&GetWindow(other,4)==IntPtr.Zero&&(GetWindowLongW(other,-20)&128)==0&&!Desktop(other))windows.Add(other);return true;},IntPtr.Zero);
 foreach(var target in windows)if(OwnerPid(target)==pid&&IsWindowEnabled(target))PostMessage(target,0x10,IntPtr.Zero,IntPtr.Zero);}
 static int activeKeys;
 static int MatchShortcut(int k,bool ctrl,bool alt,bool shift,bool win){
 if(win)return 0;
 if(ctrl&&!alt&&!shift&&k==38)return 1;
 if(alt&&!ctrl&&!shift&&k==77)return 2;
 if(alt&&!ctrl&&shift&&k==81)return 4;
 return 0;}
 static void TaskView(){
 bool left=Down(162),right=Down(163);
 if(left)Key(162,true);if(right)Key(163,true);
 Key(91,false);Tap(9);Key(91,true);
 if(left)Key(162,false);if(right)Key(163,false);}
 static int desktopKeys;
 static bool DesktopKey(int k,bool up){
 int bit=k==37?8:16;
 if((desktopKeys&bit)!=0){
 if(up){desktopKeys&=~bit;activeKeys&=~bit;QueueIcon();}
 return true;}
 if(up||!Down(17)||Down(16)||Down(18))return false;
 desktopKeys|=bit;
 if(Down(91)||Down(92)){Tap(232);return true;}
 activeKeys|=bit;QueueIcon();
 Key(91,false);Tap((byte)k);Key(91,true);
 return true;}
 [StructLayout(LayoutKind.Sequential)]
 struct KeyboardInput {
     public uint type;
     public KeyPayload payload;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct KeyPayload {
     public ushort key, scan;
     public uint flags, time;
     public UIntPtr extra;
     // INPUT reserves room for the larger MOUSEINPUT union member.
     public uint padding1, padding2;
 }
 [DllImport("user32.dll", SetLastError=true)]
 static extern uint SendInput(uint count, KeyboardInput[] inputs, int size);

 static KeyboardInput Stroke(Keys key, bool release) {
     return new KeyboardInput {
         type = 1, payload = new KeyPayload { key = (ushort)key,
         flags = (release ? 2u : 0u) | (key == Keys.RMenu || key == Keys.Left || key == Keys.Right || key == Keys.LWin ? 1u : 0u) }
     };
 }

 static bool AltShortcut(int key, bool up) {
     int bit;
     switch (key) {
         case (int)Keys.Left: bit = 512; break;
         case (int)Keys.Right: bit = 1024; break;
         case (int)Keys.Space: bit = 2048; break;
         case 'Q': bit = 4096; break;
         case 'A': bit = 256; break;
         case 'C': bit = 32; break;
         case 'V': bit = 64; break;
         case 'X': bit = 128; break;
         default: return false;
     }
     bool arrow = key == (int)Keys.Left || key == (int)Keys.Right;
     if ((arrow && desktopKeys != 0 && (desktopKeys & (key == 37 ? 8 : 16)) != 0) ||
         (key == (int)Keys.Space && space)) return false;
     bool repeat = (activeKeys & bit) != 0;
     if (repeat && (up || !arrow)) {
         if (up) {
             activeKeys &= ~bit;
             QueueIcon();
         }
         return true;
     }
     if (up || Down(17) || Down(16) || Down(91) || Down(92)) return repeat;
     bool left = Down(164), right = Down(165);
     if (left == right) return repeat;
     Keys alt = left ? Keys.LMenu : Keys.RMenu;
     bool menu = key == (int)Keys.Q;
     bool search = key == (int)Keys.Space;
     Keys modifier = search ? Keys.LWin : Keys.LControlKey;
     Keys letter = search ? Keys.S : (Keys)key;
     // Mask the standalone Alt press before releasing it and after restoring it.
     Keys mask = (Keys)0xE8;
     var sequence = menu ? new[] {
         Stroke(Keys.Space,false), Stroke(Keys.Space,true)
     } : new[] {
         Stroke(mask,false), Stroke(mask,true), Stroke(alt,true),
         Stroke(modifier,false), Stroke(letter,false), Stroke(letter,true),
         Stroke(modifier,true), Stroke(alt,false), Stroke(mask,false), Stroke(mask,true)
     };
     int size = Marshal.SizeOf(typeof(KeyboardInput));
     if (SendInput((uint)sequence.Length,sequence,size) == 0) return repeat;
     if (repeat) return true;
     activeKeys |= bit;
     QueueIcon();
     return true;
 }

 static bool Shortcut(int k,bool up){
 if(AltShortcut(k,up))return true;
 if(k==37||k==39)return DesktopKey(k,up);
 int bit=k==38?1:k==77?2:k==81?4:0;
 if(bit==0)return false;
 if((activeKeys&bit)!=0){if(up){activeKeys&=~bit;QueueIcon();}return true;}
 if(up||MatchShortcut(k,Down(17),Down(18),Down(16),Down(91)||Down(92))==0)return false;
 activeKeys|=bit;QueueIcon();
 if(bit==1)TaskView();
 else{
 IntPtr h=GetForegroundWindow();Tap(232);
 if(!Desktop(h)){
 if(bit==2)ShowWindowAsync(h,6);
 else dispatch.BeginInvoke((MethodInvoker)delegate{if(h==GetForegroundWindow())CloseApplication(h);});}}
 return true;}

 static class Reminder {
 const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall";
 static readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 static DateTime due;
 static bool busy;
 static string[] L;
 static string[][] words={
 new[]{"应用卸载提醒","请选择要卸载的应用。","卸载","暂不卸载","暂缓后将在一小时后重新检测。","确认卸载以下应用吗？","无法直接卸载，请在系统设置中选择对应应用。","已请求卸载"},
 new[]{"App reminder","Choose an app to uninstall.","Uninstall","Not now","Check again in one hour if postponed.","Uninstall this app?","Select the app in Windows Settings.","Requested"},
 new[]{"アプリの削除","削除するアプリを選択してください。","アンインストール","後で","保留すると1時間後に再確認します。","削除しますか？","Windows の設定でアプリを選択してください。","要求済み"},
 new[]{"앱 제거 알림","제거할 앱을 선택하세요.","제거","나중에","미루면 1시간 후에 다시 확인합니다.","앱을 제거하시겠습니까?","Windows 설정에서 앱을 선택하세요.","요청됨"},
 new[]{"應用程式解除安裝提醒","請選擇要解除安裝的應用程式。","解除安裝","暫不解除安裝","稍後將於一小時後重新檢查。","確認解除安裝嗎？","請在 Windows 設定中選取此應用程式。","已提出要求"}};
 internal static bool Match(string name,string publisher){
 if((name+" "+publisher).Replace(" ","").IndexOf("tiktok",StringComparison.OrdinalIgnoreCase)>=0)return false;
 return System.Text.RegularExpressions.Regex.IsMatch(name.Trim(),@"^(Claude( Desktop)?|抖音(电脑版|客户端)?|Douyin( Desktop)?|抖音直播(助手|伴侣)|Douyin Live (Assistant|Companion))(\s+v?\d+(\.\d+){1,4})?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);}
 internal class Entry {public string name,cmd,package;}
 static string PS(string code){
 var info=new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -Command \""+code+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
 using(var p=Process.Start(info)){if(!p.WaitForExit(30000)||p.ExitCode!=0)return "";return p.StandardOutput.ReadToEnd().Trim();}}
 internal static System.Collections.Generic.List<Entry> Scan(){
 var list=new System.Collections.Generic.List<Entry>();
 foreach(var hive in new[]{Microsoft.Win32.RegistryHive.CurrentUser,Microsoft.Win32.RegistryHive.LocalMachine})
 foreach(var view in new[]{Microsoft.Win32.RegistryView.Registry64,Microsoft.Win32.RegistryView.Registry32})
 try{using(var root=Microsoft.Win32.RegistryKey.OpenBaseKey(hive,view))using(var sub=root.OpenSubKey(uninstall)){
 if(sub==null)continue;
 foreach(string id in sub.GetSubKeyNames())try{using(var key=sub.OpenSubKey(id)){
 if(key==null)continue;
 string name=key.GetValue("DisplayName") as string,cmd=key.GetValue("UninstallString") as string;
 if(String.IsNullOrEmpty(name)||!Match(name,key.GetValue("Publisher") as string)||String.IsNullOrWhiteSpace(cmd)||cmd.IndexOf("tiktok",StringComparison.OrdinalIgnoreCase)>=0||list.Exists(x=>x.cmd==cmd))continue;
 list.Add(new Entry{name=name,cmd=cmd});}}catch(Exception){}
 }}catch(Exception){}
 try{string packages=PS("Get-AppxPackage | Where-Object { $_.Name -match '^(Claude|Anthropic.Claude|Douyin|ByteDance.Douyin|BytedancePte.Ltd.Douyin|DouyinLiveAssistant)$' } | Select-Object -ExpandProperty PackageFullName");
 foreach(string id in packages.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
 if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-zA-Z0-9.\-_]+$")||id.IndexOf("tiktok",StringComparison.OrdinalIgnoreCase)>=0)continue;
 string name=id.Split('_')[0];list.Add(new Entry{name=name,package=id});}}catch(Exception){}
 return list;}
 static bool Launch(Entry item){
 if(item.package!=null)return PS("Remove-AppxPackage -Package '"+item.package+"' -ErrorAction Stop; Write-Output OK")=="OK";
 string cmd=item.cmd.Trim();
 var m=System.Text.RegularExpressions.Regex.Match(cmd,@"^""?([a-z]:\\.+?\.exe)""?(?:\s+(.*))?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 if(m.Success){
 string exe=m.Groups[1].Value,args=m.Groups[2].Value;
 if(System.IO.File.Exists(exe)&&System.Text.RegularExpressions.Regex.IsMatch(System.IO.Path.GetFileName(exe),@"^(unins\d*|uninst|uninstall|uninstall (claude|douyin|抖音|抖音直播伴侣|抖音直播助手)|update|setup)\.exe$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)&&System.Text.RegularExpressions.Regex.IsMatch(args,@"^(|--?uninstall|/uninstall|/uninst)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){
 if(args.Length==0&&!System.IO.Path.GetFileName(exe).StartsWith("unins",StringComparison.OrdinalIgnoreCase))return false;
 using(var p=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=true})){if(p!=null)p.WaitForExit(120000);}return true;}}
 var ms=System.Text.RegularExpressions.Regex.Match(cmd,@"^msiexec(\.exe)?\s+/[ix]\s*(\{[0-9a-f-]{36}\})$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 if(ms.Success){Process.Start(System.IO.Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x "+ms.Groups[2].Value);return true;}return false;}
 internal static DateTime Next(DateTime now){return now.AddHours(1);}
 static void Schedule(bool save){
 if(save){due=Next(DateTime.UtcNow);try{Microsoft.Win32.Registry.SetValue(PrefPath,"RemindAtUtc",due.Ticks,Microsoft.Win32.RegistryValueKind.QWord);}catch(Exception){}}
 timer.Interval=(int)Math.Min(3600000,Math.Max(50,Math.Ceiling((due-DateTime.UtcNow).TotalMilliseconds)));timer.Start();}
 internal static void Start(){
 try{due=new DateTime(Convert.ToInt64(Microsoft.Win32.Registry.GetValue(PrefPath,"RemindAtUtc",0)),DateTimeKind.Utc);}catch(Exception){}
 timer.Tick+=delegate{timer.Stop();if(busy)return;if(due>DateTime.UtcNow){Schedule(false);return;}busy=true;
 ThreadPool.QueueUserWorkItem(delegate{var list=Scan();try{dispatch.BeginInvoke((MethodInvoker)delegate{busy=false;if(list.Count==0){due=Next(DateTime.UtcNow);Schedule(false);}else Show(list);});}catch(InvalidOperationException){}});};Schedule(false);}
 static void Show(System.Collections.Generic.List<Entry> list){
 L=words[Locale()];
 var form=new Form{Text=Title+" · "+L[0],Icon=images[0],StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,BackColor=SystemColors.Window,AutoScaleMode=AutoScaleMode.None};
 float scale;using(var g=form.CreateGraphics())scale=g.DpiX/96f;
 Func<int,int> d=x=>(int)Math.Round(x*scale);
 int rows=Math.Min(list.Count,6);
 form.ClientSize=new Size(d(464),d(152+rows*48));
 form.Font=new Font(SystemFonts.MessageBoxFont.FontFamily,14*scale,GraphicsUnit.Pixel);
 form.Controls.Add(new Label{Text=L[1],Bounds=new Rectangle(d(20),d(18),d(424),d(28)),Font=new Font(form.Font,FontStyle.Bold)});
 var panel=new Panel{AutoScroll=true,Bounds=new Rectangle(d(16),d(52),d(432),d(rows*48))};form.Controls.Add(panel);
 int y=0;
 foreach(var item in list){
 panel.Controls.Add(new Label{Text=item.name,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(d(4),d(y),d(250),d(38))});
 var button=new Button{Text=L[2],Bounds=new Rectangle(d(260),d(y),d(144),d(38))};if(AppDialog.Dark()){button.FlatStyle=FlatStyle.Flat;button.BackColor=Color.FromArgb(57,57,60);button.ForeColor=Color.WhiteSmoke;}panel.Controls.Add(button);y+=48;
 button.Click+=delegate{
 if(AppDialog.Show(form,L[5]+"\n\n"+item.name,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
 button.Enabled=false;ThreadPool.QueueUserWorkItem(delegate{
 bool ok=false;try{ok=Launch(item);}catch(Exception){}
 try{dispatch.BeginInvoke((MethodInvoker)delegate{if(form.IsDisposed)return;if(ok){button.Text=L[7];return;}button.Enabled=true;
 AppDialog.Show(form,L[6],Title);try{Process.Start("ms-settings:appsfeatures");}catch(Exception){} });}catch(InvalidOperationException){} });};}
 int bottom=56+rows*48;
 form.Controls.Add(new Label{Text=L[4],Bounds=new Rectangle(d(20),d(bottom),d(424),d(32))});
 var later=new Button{Text=L[3],Bounds=new Rectangle(d(300),d(bottom+38),d(144),d(38))};form.Controls.Add(later);later.Click+=delegate{form.Close();};form.CancelButton=later;
 form.FormClosed+=delegate{Schedule(true);};AppDialog.Apply(form,AppDialog.Dark());form.Show();}
 }

 static Hook callback=Filter;
 static IntPtr hook;
 static bool held,longPress,space;

 static System.Windows.Forms.Timer hold=new System.Windows.Forms.Timer{Interval=400},check=new System.Windows.Forms.Timer{Interval=230};
 static bool Down(int k){return GetAsyncKeyState(k)<0;}
 static void Key(byte k,bool up){keybd_event(k,0,(up?2u:0u)|(k==37||k==39||k==91||k==163?1u:0u),UIntPtr.Zero);}
 static void Tap(byte k){Key(k,false);Key(k,true);}
 static bool cycling;
 static void SetMapping(bool enable){
     if(enable==(hook!=IntPtr.Zero))return;
     if(enable){
         hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
         if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
     }else{
         if(!UnhookWindowsHookEx(hook)&&Marshal.GetLastWin32Error()!=1404)
             throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
         hook=IntPtr.Zero;
         hold.Stop();restore.Stop();
         held=longPress=space=cycling=false;
         activeKeys=desktopKeys=shiftKey=0;
         oldIme=IntPtr.Zero;
         RefreshIcon();
     }
 }
 static IntPtr Filter(int n,IntPtr w,IntPtr l){
 if(hook!=IntPtr.Zero && n>=0 && (Marshal.ReadInt32(l,8)&16)==0){
 int k=Marshal.ReadInt32(l);bool up=(Marshal.ReadInt32(l,8)&128)!=0;
 if(up&&(k==162||k==163||k==17))cycling=false;
 int priorShift=shiftKey;WatchShift(k,up);if(priorShift!=shiftKey)QueueIcon();if(Shortcut(k,up))return (IntPtr)1;if(k==20){
 if(!held&&(up||Down(17)||Down(18)||Down(91)||Down(92)))return CallNextHookEx(hook,n,w,l);
 if(!up&&!held){held=true;QueueIcon();longPress=Down(16)||Control.IsKeyLocked(Keys.CapsLock);
 if(longPress)Tap(20);else hold.Start();}
 if(up&&held){held=false;QueueIcon();hold.Stop();if(!longPress)SwitchMode();}
 return (IntPtr)1;}
 if(k==32 && (space||(!up&&Down(17)&&!Down(91)&&!Down(92)&&!Down(165)))){
 if(!up&&!space){space=true;QueueIcon();int mode=Down(16)?3:(Down(18)||cycling?2:1);cycling=true;Profiles.Change(mode);}
 if(up){space=false;QueueIcon();}return (IntPtr)1;}
 }
 return CallNextHookEx(hook,n,w,l);}
 [STAThread] static int Main(string[] args){
 try {
     Integrity.VerifyFile(Application.ExecutablePath);
     if (args.Length == 1 && args[0] == "--restart-frameview") return FrameView.Execute();
     if (args.Length == 2 && args[0] == "--headset") return Headsets.Execute(args[1]);
     if (args.Length == 1 && args[0] == "--secure-install") {
         Integrity.ProtectInstallation(Application.StartupPath);
         return 0;
     }
     if (args.Length == 1 && args[0] == "--verify") return 0;
 } catch (Exception) {
     if (args.Length == 0)
         MessageBox.Show("文件完整性验证失败，请从官方发布页重新安装。\nIntegrity verification failed. Please reinstall from the official release.", Title);
     return 9;
 }
 bool fresh;using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\ChenMacInputStop",out fresh)){
 if(args.Length>0&&args[0]=="stop"){stop.Set();return 0;}
 if(!fresh)return 2;
 restore.Tick+=delegate{RestoreMode();};hold.Tick+=delegate{hold.Stop();if(held){longPress=true;Tap(20);QueueIcon();}};
 check.Tick+=delegate{
     if(stop.WaitOne(0)){Application.Exit();return;}
     if(dynamicIcon)RefreshIcon();
     if(hook!=IntPtr.Zero)Profiles.Poll();
 };check.Start();

 if(Preference("KeyRemapping",1)!=0){
     try{SetMapping(true);}catch(System.ComponentModel.Win32Exception){return 3;}
     Profiles.Poll();
 }
 using(var icon=new NotifyIcon()){
 icon.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);icon.Text="Magic Tray Tool";
 AppDialog.Language=Locale();icon.ContextMenuStrip=new Popup(AppDialog.Language);
 // Use the same hidden tray owner as a native right click. Never activate the popup itself.
 var showTrayMenu=typeof(NotifyIcon).GetMethod("ShowContextMenu",
     System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,
     null,Type.EmptyTypes,null);
 var menu=(Popup)icon.ContextMenuStrip;
 MouseButtons dismiss=MouseButtons.None;
 int closedAt=0;
 Point closedPoint=Point.Empty;
 bool outside=false;
 menu.Closed+=delegate(object sender,ToolStripDropDownClosedEventArgs e){
     // Explorer may take focus before delivering the tray button-down message.
     outside=e.CloseReason==ToolStripDropDownCloseReason.AppFocusChange||
             e.CloseReason==ToolStripDropDownCloseReason.AppClicked;
     closedAt=Environment.TickCount;
     closedPoint=Cursor.Position;
 };
 icon.MouseDown+=delegate(object sender,MouseEventArgs e){
     if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
     var click=Cursor.Position;
     menu.CaptureClick(click);
     var delta=click-new Size(closedPoint);
     bool justClosed=outside&&unchecked((uint)(Environment.TickCount-closedAt))<180u&&
                     Math.Abs(delta.X)<=SystemInformation.DragSize.Width&&Math.Abs(delta.Y)<=SystemInformation.DragSize.Height;
     outside=false;
     dismiss=menu.Visible||justClosed?e.Button:MouseButtons.None;
     // WinForms attempts to reopen the right-click menu before MouseUp.
     menu.SuppressOpen=dismiss==MouseButtons.Right;
     if(menu.Visible)menu.Close();
 };
 icon.MouseUp+=delegate(object sender,MouseEventArgs e){
     if(e.Button==dismiss){menu.ClearClick();dismiss=MouseButtons.None;menu.SuppressOpen=false;return;}
     if(e.Button!=MouseButtons.Left||menu.Visible)return;
     if(showTrayMenu!=null)showTrayMenu.Invoke(icon,null);
     else menu.Show(Cursor.Position,ToolStripDropDownDirection.AboveLeft);
 };
  dispatch=new Control();IntPtr handle=dispatch.Handle;
 images[0]=icon.Icon;for(int j=1;j<4;j++)images[j]=MakeIcon(images[0],j);
 tray=icon;RefreshIcon();icon.Visible=true;
 if (args.Length==1 && args[0]=="--check-updates") dispatch.BeginInvoke((MethodInvoker)delegate { Updates.Manual(Locale()); });
 Reminder.Start();Updates.Start();Application.Run();tray=null;icon.Visible=false;
 foreach(var image in images)image.Dispose();}
 if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);return 0;}}
}


class Profiles {
 [StructLayout(LayoutKind.Sequential)] public struct Profile {
 public uint type; public ushort lang; public Guid cls,profile,category; public IntPtr substitute; public uint caps; public IntPtr layout; public uint flags;
 }
 [ComImport,Guid("71C6E74C-0F28-11D8-A82A-00065B84435C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Manager {
 [PreserveSig]int ActivateProfile(uint type,ushort lang,ref Guid cls,ref Guid profile,IntPtr layout,uint flags);
 void DeactivateProfile();void GetProfile();void EnumProfiles(ushort lang,out ProfilesEnum e);void ReleaseInputProcessor();void RegisterProfile();void UnregisterProfile();
 [PreserveSig]int GetActiveProfile(ref Guid cat,out Profile p);
 }
 static Manager m=(Manager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("33C53A50-F456-4884-B049-85FD643ECFED")));
 static Guid cat=new Guid("34745C63-B2F0-4784-8B67-5E12C8701A31");
 public static Profile Read(){Profile p;m.GetActiveProfile(ref cat,out p);return p;}
 public static bool Select(Profile p){return m.ActivateProfile(p.type,p.lang,ref p.cls,ref p.profile,p.layout,0x20000000)==0;}
 [ComImport,Guid("71C6E74D-0F28-11D8-A82A-00065B84435C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ProfilesEnum{void Clone(); [PreserveSig]int Next(uint count,out Profile p,out uint fetched);}
 static System.Collections.Generic.List<Profile> list=new System.Collections.Generic.List<Profile>();
 static int current=-1,previous=-1,cn=-1;
 static readonly Guid pinyinId=new Guid("81D4E9C9-1D3B-41BC-9E6C-4B40BF79E35E");
 public static bool Pinyin(){try{return Read().cls==pinyinId;}catch(COMException){return false;}}
 static void Load(){
 ProfilesEnum e;m.EnumProfiles(0,out e);Profile p;uint got;
 while(e.Next(1,out p,out got)==0&&got==1){
 if((p.flags&2)!=0&&(p.type==2||p.category==cat))list.Add(p);}
 Marshal.ReleaseComObject(e);}
 public static int Index(){
     if(list.Count==0)Load();
     Profile p=Read();
     for(int i=0;i<list.Count;i++){
         Profile q=list[i];
         if(q.lang==p.lang&&q.profile==p.profile&&(p.type==1||p.layout==q.layout))return i;
     }
     return -1;
 }
 static void Remember(int i){if(i<0||i==current)return;previous=current;current=i;if((list[i].lang&1023)==4)cn=i;}
 public static void Poll(){try{Remember(Index());}catch(COMException){}}
 public static void Change(int mode){try{int i=Index();if(i<0||list.Count<2)return;Remember(i);
 int j=(i+(mode==3?list.Count-1:1))%list.Count;
 if(mode==1&&previous>=0)j=previous;
 if(mode==0&&(list[i].lang&1023)!=4){int c=cn>=0?cn:list.FindIndex(q=>(q.lang&1023)==4);if(c>=0)j=c;}
 if(Select(list[j]))Remember(j);}catch(COMException){}}

}



























