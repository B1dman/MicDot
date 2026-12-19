using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Enumerator{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices{void Skip();void Default(int flow,int role,out Device d);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device{void Activate(ref Guid id,int ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume{
void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();void K();
void Set([MarshalAs(UnmanagedType.Bool)]bool muted,IntPtr context);
void Get([MarshalAs(UnmanagedType.Bool)]out bool muted);}
[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Peak {void Read(out float value);}
class Meter:IDisposable{
 Peak peak;
 public void Dispose(){if(peak!=null){Marshal.ReleaseComObject(peak);peak=null;}}
 public void Open(int flow){
 Dispose(); Devices ds=(Devices)new Enumerator();Device d=null;
 try{ds.Default(flow,1,out d);object obj;Guid id=typeof(Peak).GUID;d.Activate(ref id,23,IntPtr.Zero,out obj);peak=(Peak)obj;}
 finally{if(d!=null)Marshal.ReleaseComObject(d);Marshal.ReleaseComObject(ds);}}
 public float Value(){float v;peak.Read(out v);return v;}
 public float Sample(){try{return Value();}catch{return 0;}}
}
class MicDot:Form{
 Meter output=new Meter();
 MicDotMixer.MixerPopupForm mixer;
 MicDotMixer.SettingsHubForm settingsHub;
 float music;
 [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point pt,ref Size size,IntPtr src,ref Point origin,int color,ref int blend,int flags);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr o);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80000;return cp;}}
 void PaintFrame(){
 using(var b=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
 using(var g=Graphics.FromImage(b)){g.TranslateTransform(pad,pad);Draw(g,state,key,demo,Width-24,music,previous,theme,blend,(clock.ElapsedMilliseconds%4000)/1000f);}
 IntPtr dc=CreateCompatibleDC(IntPtr.Zero),h=b.GetHbitmap(Color.FromArgb(0)),old=SelectObject(dc,h);
 try{Point p=Location,z=Point.Empty;Size s=Size;int blend=0x01ff0000;
 if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref s,dc,ref z,0,ref blend,2))throw new InvalidOperationException("Layered window failed");}
 finally{SelectObject(dc,old);DeleteObject(h);DeleteDC(dc);}}}
 static float Level(float v){return (float)Math.Min(1,Math.Sqrt(Math.Max(0,v-.001)*2.5));}
 static float Pulse(int i){return (float)(.02+.32*Math.Pow(Math.Max(0,Math.Sin(i*.39)),5));}
  bool play=true,ready;
 int target=300,theme=0,center; Point origin;
 float blend=1,length=300;int previous;
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 long last=-1,nextCheck,nextMeter;
 string Settings{get{return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MicDot.ini");}}
 void Save(){
 if(!ready||demo)return;
 try{System.IO.File.WriteAllLines(Settings,new[]{(Left+Width/2).ToString(),Top.ToString(),target.ToString(),theme.ToString(),play.ToString()});}
 catch(System.IO.IOException){}catch(UnauthorizedAccessException){}}
 void Restore(){
 if(demo)return;
 try{string[] a=System.IO.File.ReadAllLines(Settings);
 target=Clamp(int.Parse(a[2]));theme=Math.Min(names.Length-1,Math.Max(0,int.Parse(a[3])));play=bool.Parse(a[4]);
 Location=new Point(int.Parse(a[0])-Width/2,int.Parse(a[1]));}catch{}}
 void Fit(Point pos){
 var b=Screen.FromPoint(new Point(pos.X+Width/2,pos.Y+Height/2)).WorkingArea;
 Location=new Point(Math.Max(b.Left,Math.Min(pos.X,b.Right-Width)),Math.Max(b.Top,Math.Min(pos.Y,b.Bottom-Height)));}
 static int Clamp(int v){return Math.Min(480,Math.Max(280,v));}
 void InitSize(){center=Left+Width/2;length=target;previous=theme;
 ClientSize=new Size(target+24,88);Fit(new Point(center-Width/2,Top));center=Left+Width/2;}
 void Wake(){last=clock.ElapsedMilliseconds;timer.Interval=15;}
 void ResizeTo(int v){if(length==target)center=Left+Width/2;target=Clamp(v);Wake();}
 void Style(int v){if(theme==v)return;previous=theme;theme=v;blend=0;Wake();Save();}
 static float Ease(float x,float goal,float alpha,float epsilon){
 float r=x+(goal-x)*alpha;return Math.Abs(goal-r)<epsilon?goal:r;}
 bool Animate(float dt){
 float a=1-(float)Math.Exp(-dt/78);
 float l=length,b=blend;
 length=Ease(length,target,a,.4f);blend=Ease(blend,1,a,.004f);
 int w=(int)Math.Round(length)+24;
 if(Width!=w){ClientSize=new Size(w,88);Fit(new Point(center-w/2,Top));}
 if(length==target&&l!=length)Save();
 return l!=length||b!=blend;}
 void Frame(){
 long now=clock.ElapsedMilliseconds;
 if(now>=nextCheck){RefreshMic(false);nextCheck=now+320;}
 if(play&&!demo&&now>=nextMeter){try{output.Open(0);}catch{}nextMeter=now+2000;}
 float dt=last<0?16:Math.Max(1,Math.Min(80,now-last));last=now;
 float before=music;music=play?Math.Max(Level(demo?Pulse((int)(now/32)):output.Sample()),music*(float)Math.Exp(-dt/170)):0;
 if(music<.012f)music=0;
 bool changed=Animate(dt);
 if(theme>=9||changed||music!=before)PaintFrame();
 int delay=changed?15:(play||theme>=9)?30:300;if(timer.Interval!=delay)timer.Interval=delay;}
[DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,int key);
[DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
[DllImport("user32.dll")]static extern bool SetProcessDPIAware();
static bool Access(bool toggle){
 Devices devices=(Devices)new Enumerator(); Device d=null;object obj=null;
 try{devices.Default(1,1,out d);Guid id=typeof(Volume).GUID;d.Activate(ref id,23,IntPtr.Zero,out obj);
 Volume v=(Volume)obj;bool muted;v.Get(out muted);
 if(toggle){bool next=!muted;v.Set(next,IntPtr.Zero);v.Get(out muted);if(muted!=next)throw new Exception("状态未改变");}
 return muted;
 }finally{if(obj!=null)Marshal.ReleaseComObject(obj);if(d!=null)Marshal.ReleaseComObject(d);Marshal.ReleaseComObject(devices);}
}
bool? state;Keys key;bool demo;Timer timer=new Timer();Point start;
int pad=12;
static GraphicsPath Round(float x,float y,float w,float h){
 var p=new GraphicsPath();p.AddArc(x,y,h,h,90,180);p.AddArc(x+w-h,y,h,h,270,180);p.CloseFigure();return p;}
static void Label(Graphics g,string s,int size,int x,int y,int w,int h,Color color){
 using(var f=new Font("Microsoft YaHei UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
 using(var b=new SolidBrush(color))using(var fmt=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
 g.DrawString(s,f,b,new RectangleF(x,y,w,h),fmt);}
static readonly string[] names={"曜石黑","珍珠白","透明玻璃","极光星夜","樱花汽水","深海潮汐","复古磁带","松林薄雾","霓虹落日","桃桃 · 猫耳电台","阿澈 · 夜航频道","小雪 · 白狐神社"};
static readonly int[,] colors={
 {0x272b34,0x101318,0x66f0c9,0xcfd6e5,0x37d0ff,0x9b6fff},
 {0xffffff,0xe8edf5,0x006b59,0x404d5e,0x4398ea,0xaab1df},
 {0x141829,0x0d1020,0x98ffdf,0xf2f5ff,0x9ceeff,0xc8bfff},
 {0x252049,0x103744,0x9bffe5,0xdad6ff,0x36fbc2,0xab7fff},
 {0xfff7f3,0xffd1df,0x245650,0x793354,0xff759f,0xffba86},
 {0x004b73,0x061e49,0x89faff,0xc4eaff,0x42a4ff,0x2effda},
 {0xffefcb,0xead2aa,0x204b3c,0x59432c,0xe47335,0xffbc47},
 {0xdfefe0,0xaacdbc,0x103f39,0x244c48,0x6bc594,0x65aeb9},
 {0x221540,0x722954,0xffe2a2,0xffdef5,0xff46a8,0xff913f},
{0xfff7fc,0xffcde5,0x00665e,0x94345c,0xff6eaa,0x69e9ed},
{0x26325f,0x101431,0x7deaff,0xb9caff,0x326aff,0xaf86ff},
{0xfffcf4,0xffe4d6,0x314651,0x983339,0xf56559,0xffc96f}};
static Color Col(int n,int i){return Color.FromArgb(colors[n,i]|unchecked((int)0xff000000));}
static bool Pale(int n){return n==1||n==4||n==6||n==7||n==9||n==11;}
static void Artwork(Graphics g,int w,int n,float alpha){
 if(n<3||alpha<.01f)return;
 Color a=Col(n,4),b=Col(n,5);
 using(var pen=new Pen(Color.FromArgb((int)(alpha*118),a),1))
 using(var brush=new SolidBrush(Color.FromArgb((int)(alpha*120),b))){
 if(n==3){
 for(int i=0;i<14;i++){pen.Color=Color.FromArgb((int)(alpha*(6+i*2)),i<7?b:a);pen.Width=3;g.DrawBezier(pen,-10,40+i*2,w/3,28+i*3,w*2/3,102-i*2,w+8,12+i);}
 brush.Color=Color.FromArgb((int)(alpha*195),Color.White);
 for(int j=0;j<23;j++){int x=12+j*71%(w-24),y=5+j*47%54;if(y>9&&y<48&&x>52&&x<w-36)continue;g.FillEllipse(brush,x,y,j%3==0?2:1,1.5f);}
 }else if(n==4){
 for(int j=0;j<7;j++){var s=g.Save();g.TranslateTransform(new[]{12,53,74,w-110,w-58,w-18,w-9}[j],new[]{34,7,60,8,56,11,43}[j]);
 g.RotateTransform(j*27);brush.Color=Color.FromArgb((int)(alpha*(j%2==0?145:185)),j%2==0?a:Color.White);
 for(int k=0;k<5;k++){g.RotateTransform(72);g.FillEllipse(brush,-3,-11,6,11);}g.Restore(s);}
 }else if(n==5){
 for(int i=0;i<10;i++){pen.Color=Color.FromArgb((int)(alpha*(36+10*i)),i<6?b:a);g.DrawBezier(pen,-5,32+i*3,w/3,105-i*4,w*2/3,17+i*3,w+5,57+i*2);}
 for(int i=0;i<5;i++)g.DrawEllipse(pen,w-103+i*13,6+i%2*4,2+i%3,2+i%3);
 }else if(n==6){
 int[] bands={0xc5472e,0xe58623,0x259687};
 for(int i=0;i<3;i++){brush.Color=Color.FromArgb((int)(alpha*223),Color.FromArgb(bands[i]|unchecked((int)0xff000000)));g.FillRectangle(brush,0,55+i*3,w,3);}
 pen.Color=Color.FromArgb((int)(alpha*148),Color.SaddleBrown);for(int x=28;x<w-25;x+=5)g.DrawLine(pen,x,2,x,x%4==0?8:5);
 }else if(n==7){
 for(int i=0;i<2;i++){brush.Color=Color.FromArgb((int)(alpha*(65+i*37)),Color.FromArgb(31,104,85));
 g.FillPolygon(brush,new Point[]{new Point(0,65),new Point(0,28+i*17),new Point(58,49+i*9),new Point(97,60),new Point(w-92,51+i*9),new Point(w-51,31+i*10),new Point(w,47+i*8),new Point(w,65)});}
 for(int i=0;i<13;i++){int x=w-13-i*6,y=40+i%4*4;g.FillPolygon(brush,new Point[]{new Point(x,y),new Point(x-7,62),new Point(x+7,62)});}
 }else if(n==8){
 brush.Color=Color.FromArgb((int)(alpha*172),b);g.FillEllipse(brush,w-58,4,31,31);
 for(int y=15;y<35;y+=4){pen.Color=Color.FromArgb((int)(alpha*200),Col(n,1));pen.Width=2;g.DrawLine(pen,w-58,y,w-27,y);}
 pen.Width=1;pen.Color=Color.FromArgb((int)(alpha*116),a);
 for(int i=-10;i<=10;i++)g.DrawLine(pen,w/2+i*9,49,w/2+i*30,64);foreach(int y in new[]{49,52,57,63})g.DrawLine(pen,0,y,w,y);}
 }}
static Color Mix(Color a,Color b,float t){return Color.FromArgb((int)(a.A+(b.A-a.A)*t),(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
static readonly Bitmap[] faces=LoadFaces();
static Bitmap[] LoadFaces(){
 Bitmap[] images=new Bitmap[6];
 using(var stream=typeof(MicDot).Assembly.GetManifestResourceStream("roles.png"))
 using(var atlas=new Bitmap(stream)){
 for(int i=0;i<6;i++){
 using(var part=atlas.Clone(new Rectangle(i%3*512,i/3*512,512,512),System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
 images[i]=new Bitmap(240,240);using(var g=Graphics.FromImage(images[i])){
 g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(part,0,0,240,240);}}}}
 return images;}
static void Star(Graphics g,int x,int y,int r,Color c){
 int a=Math.Max(1,r/3);
 using(var b=new SolidBrush(c))g.FillPolygon(b,new Point[]{new Point(x,y-r),new Point(x+a,y-a),new Point(x+r,y),new Point(x+a,y+a),new Point(x,y+r),new Point(x-a,y+a),new Point(x-r,y),new Point(x-a,y-a)});}
static float Sin(double p){return (float)Math.Sin(p);}
static void Strand(Graphics g,float x,float y,float dx,float dy,float width,float lift,float phase,Color dark,Color body,Color shine){
 float a=Sin(phase),b=Sin(phase-1.1),c=Sin(phase-2.1);
 float tip=x+dx+lift*.25f*b,end=y+dy+lift*c;
 float bx=x+dx*.52f+2*a,by=y+dy*.35f+lift*.28f*a;
 float cx=x+dx*.6f,cy=y+dy+lift*.77f*b;
 using(var path=new GraphicsPath()){
 path.AddBezier(x,y,bx,by-width,cx,cy-width*.65f,tip,end);
 path.AddBezier(tip,end,cx+2,cy+width,bx-width*.18f,by+width,x,y+width*.7f);
 path.CloseFigure();
 using(var line=new Pen(dark,1.05f))using(var fill=new LinearGradientBrush(new PointF(x,y),new PointF(tip,end),body,shine)){
 line.LineJoin=LineJoin.Round;g.FillPath(fill,path);g.DrawPath(line,path);}
 using(var fine=new Pen(Color.FromArgb(178,shine),.85f))g.DrawBezier(fine,x,y+1,bx,by,cx,cy,tip-1,end);}
}
static void Portrait(Graphics g,int k,bool muted,float sec){
 float p=sec*(float)Math.PI*.5f+k*1.65f;
 float wind=2*p+.38f*Sin(p);
 float bob=.98f*Sin(p);
 var saved=g.Save();g.TranslateTransform(0,bob);
 Color dark=Color.FromArgb(68,33,69);
 Color baseHair=new[]{Color.FromArgb(244,131,176),Color.FromArgb(37,35,73),Color.FromArgb(222,190,226)}[k];
 Color tip=new[]{Color.FromArgb(255,216,234),Color.FromArgb(83,131,255),Color.FromArgb(255,253,255)}[k];
 if(k!=1){
 Strand(g,49,33,32,17,9,6,wind,dark,baseHair,tip);
 Strand(g,51,38,31,20,6,5,wind-.85f,dark,baseHair,tip);
 }
 else{
 Strand(g,48,32,34,8,6,5,wind,dark,baseHair,tip);
 Strand(g,47,38,29,14,5,4,wind-.6f,dark,baseHair,tip);}
 g.DrawImage(faces[k+(muted?3:0)],new Rectangle(-5,-10,84,84));
 if(k==0){
 Strand(g,67,46,15,12,3,5,wind-.5f,dark,baseHair,tip);
 Strand(g,64,49,12,14,2,4,wind-1.3f,dark,baseHair,tip);
 }else if(k==1){
 Strand(g,31,7,-17,13,2.6f,3,wind,dark,baseHair,tip);
 Strand(g,34,12,-11,13,2,3,wind-.75f,dark,baseHair,tip);
 }else{
 Strand(g,64,29,18,10,2.6f,6,wind,dark,Color.Crimson,Color.Salmon);
 Strand(g,64,30,14,17,2,6,wind-.8f,dark,Color.Firebrick,Color.OrangeRed);
 Strand(g,61,49,15,13,2,4,wind-1,dark,baseHair,tip);}
 g.Restore(saved);
}
static void Charms(Graphics g,int n,int w,float sec){
 float p=sec*(float)Math.PI*.5f+n;
 for(int i=0;i<3;i++){
 float t=p+i*2.094f;
 int x=(i==0?78:i==1?w-98:w-57)+(int)(3*Sin(t)),y=(i==0?13:i==1?51:8)+(int)(3*Sin(t+.7f));
 int r=3+(int)(1.8f*Sin(t*2));Color c=Color.FromArgb((int)(170+70*Sin(t)),Col(n,4));
 if(n==11){var save=g.Save();g.TranslateTransform(x,y);g.RotateTransform(50*Sin(t));using(var fill=new SolidBrush(c))g.FillEllipse(fill,-2,-3,4,7);g.Restore(save);}
 else if(n==10){using(var pen=new Pen(c,1.5f))g.DrawLine(pen,x-3,y+2,x+r,y-2);}
 else Star(g,x,y,r,c);}}
static void Draw(Graphics g,bool? mute,Keys shortcut,bool sim,int w,float music,int prev,int n,float t,float sec=0){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
 Func<int,Color> palette=i=>Mix(Col(prev,i),Col(n,i),t);
 float glass=(prev==2?1-t:0)+(n==2?t:0);
 Color c=mute==null?(Pale(n)?Color.SaddleBrown:Color.Gold):mute.Value?(Pale(n)?Color.FromArgb(164,24,54):Color.FromArgb(255,145,156)):palette(2);
 Color sub=palette(3);
 using(var mask=Round(1,1,w-2,62)){g.SetClip(mask,CombineMode.Exclude);}
 if(music>.015f){
 using(var line=Round(0,0,w,64))
 using(var glow=new LinearGradientBrush(new Point(0,0),new Point(w,64),Color.FromArgb((int)(225*music),palette(4)),Color.FromArgb((int)(240*music),palette(5)))){
 for(int i=5;i>=1;i--)using(var pen=new Pen(Color.FromArgb((int)(music*22),palette(4)),i*3.7f))g.DrawPath(pen,line);
 using(var pen=new Pen(glow,1+music*7))g.DrawPath(pen,line);}}
 g.ResetClip();
 Color top=palette(0),bottom=palette(1);
 using(var path=Round(1,1,w-2,62))using(var fill=new LinearGradientBrush(new Point(0,0),new Point(0,64),Color.FromArgb(255-(int)(glass*86),top),Color.FromArgb(255-(int)(glass*63),bottom)))
 using(var outline=new Pen(Color.FromArgb(83,221,232,255)))using(var ink=new SolidBrush(c))using(var tint=new SolidBrush(Color.FromArgb(32,c))){
 g.FillPath(fill,path);g.SetClip(path);Artwork(g,w,prev,1-t);Artwork(g,w,n,t);g.ResetClip();g.DrawPath(outline,path);if(n>=9){
 var saved=g.Save();
 g.SetClip(path);using(var p=new Pen(Color.FromArgb(37,sub),1)){
 if(n==10){for(int i=w-112;i<w+30;i+=9)g.DrawLine(p,i,0,i-32,64);}
 if(n==9){for(int i=56;i<w;i+=10)for(int j=2;j<64;j+=10)g.DrawEllipse(p,i+j%4,j,1,1);}
 if(n==11){for(int i=w-120;i<w+20;i+=20)for(int j=0;j<3;j++)g.DrawArc(p,i-j*3,52-j*3,12+j*6,12+j*6,180,180);}
 }
 using(var edge=new Pen(Color.FromArgb(175,n==10?palette(4):Color.White),3))g.DrawPath(edge,path);
 g.Restore(saved);
 g.InterpolationMode=InterpolationMode.HighQualityBicubic;
 if(mute.HasValue)Portrait(g,n-9,mute.Value,sec);
 else Label(g,"?",22,0,0,74,64,sub);
 Charms(g,n,w,sec);
 int mid=76+(w-169)/2;
 var tag=g.Save();g.TranslateTransform(mid,sim?38:32);
 if(sim)Label(g,"模拟体验",10,-50,-31,100,14,sub);
 using(var tile=Round(-48,-15,96,30))
 using(var fillTag=new SolidBrush(Color.FromArgb(n==10?32:170,Color.White)))
 using(var border=new Pen(Color.FromArgb(58,c)))
 using(var line=new Pen(c,1.65f))
 using(var solid=new SolidBrush(c)){
 g.FillPath(fillTag,tile);g.DrawPath(border,tile);
 line.StartCap=line.EndCap=LineCap.Round;
 if(mute.HasValue){
 g.FillRectangle(solid,-33,-6,7,6);g.FillEllipse(solid,-33,-9,7,7);g.FillEllipse(solid,-33,-4,7,7);
 g.DrawArc(line,-36,-5,13,11,0,180);g.DrawLine(line,-29.5f,6,-29.5f,9);g.DrawLine(line,-33,9,-26,9);
 if(mute.Value){using(var clear=new Pen(n==10?Color.FromArgb(57,65,103):Color.White,4))g.DrawLine(clear,-38,7,-21,-9);g.DrawLine(line,-38,7,-21,-9);}}
 using(var font=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel))
 using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
 g.DrawString(mute==null?"UNKNOWN":mute.Value?"MIC OFF":"MIC ON",font,solid,new RectangleF(mute==null?-45:-21,-15,mute==null?90:65,30),fmt);
 }
 g.Restore(tag);
 using(var badge=Round(w-120,18,44,28)){using(var keyFill=new SolidBrush(Color.FromArgb(n==10?50:174,Color.White)))g.FillPath(keyFill,badge);using(var p=new Pen(Color.FromArgb(85,sub)))g.DrawPath(p,badge);}
 Label(g,shortcut==Keys.None?"—":shortcut.ToString(),12,w-120,17,44,30,sub);
 // Anime-themed compact mixer slider button (matches unified click zone w-86..w-54)
 using(var mpBg=new SolidBrush(Color.FromArgb(n==10?46:168,Color.White)))
 using(var mpPath=Round(w-71,19,26,26))
 using(var mpBd=new Pen(Color.FromArgb(85,sub)))
 {g.FillPath(mpBg,mpPath);g.DrawPath(mpBd,mpPath);}
 using(var mpen=new Pen(sub,1.65f)){
 mpen.StartCap=mpen.EndCap=LineCap.Round;
 int mx=w-65;
 g.DrawLine(mpen,mx,26,mx+14,26);g.DrawLine(mpen,mx,32,mx+14,32);g.DrawLine(mpen,mx,38,mx+14,38);
 using(var kb=new SolidBrush(sub)){
 g.FillEllipse(kb,mx+8,23.8f,4.5f,4.5f);g.FillEllipse(kb,mx+2,29.8f,4.5f,4.5f);g.FillEllipse(kb,mx+10,35.8f,4.5f,4.5f);}}
 Star(g,w-26,33,10,sub);Star(g,w-17,24,4,sub);return;}
 g.FillEllipse(tint,12,11,42,42);
 using(var p=new Pen(c,2)){g.FillRectangle(ink,28,25,10,6);g.FillEllipse(ink,28,20,10,10);g.FillEllipse(ink,28,26,10,10);g.DrawArc(p,24,21,18,19,0,180);g.DrawLine(p,33,40,33,44);g.DrawLine(p,28,44,38,44);
 if(mute==true){using(var edge=new Pen(bottom,5))g.DrawLine(edge,22,42,44,20);g.DrawLine(p,22,42,44,20);}}
 Label(g,sim?"演示模式":"MicDot  /  默认输入",11,54,8,w-184,18,sub);
 Label(g,mute==null?"状态不可用":mute.Value?"麦克风已静音":"麦克风已开启",17,54,23,w-184,30,c);
 using(var badge=Round(w-122,17,46,30))g.FillPath(tint,badge);
 Label(g,shortcut==Keys.None?"—":shortcut.ToString(),13,w-122,17,46,30,c);
 // Compact Apple-style mixer slider button (opens per-app volume popup)
 using(var mpen=new Pen(sub,1.8f)){
 mpen.StartCap=mpen.EndCap=LineCap.Round;
 int mx=w-67;
 g.DrawLine(mpen,mx,24,mx+14,24);g.DrawLine(mpen,mx,32,mx+14,32);g.DrawLine(mpen,mx,40,mx+14,40);
 using(var kb=new SolidBrush(sub)){
 g.FillEllipse(kb,mx+8,21.5f,5,5);g.FillEllipse(kb,mx+2,29.5f,5,5);g.FillEllipse(kb,mx+10,37.5f,5,5);}}
 using(var pen=new Pen(sub,1.6f))using(var half=new SolidBrush(sub)){
 if(n==8){pen.Color=half.Color=Color.FromArgb(255,245,214);using(var bg=new SolidBrush(Color.FromArgb(75,22,64)))g.FillEllipse(bg,w-40,20,24,24);}g.DrawEllipse(pen,w-37,23,18,18);g.FillPie(half,w-37,23,18,18,-90,180);}
 }}
void RefreshMic(bool toggle){
 bool? old=state;
 try{if(demo){if(toggle)state=!state;}else state=Access(toggle);}
 catch{state=null;if(toggle)MessageBox.Show("无法确认默认输入设备状态，请检查 Windows 声音设置。");}
 if(state!=old&&ready){PaintFrame();}}
bool Bind(Keys k){
 if(k==key)return true;
 if(!RegisterHotKey(Handle,(int)k,0x4000,(int)k))return false;
 if(key!=Keys.None)UnregisterHotKey(Handle,(int)key);key=k;if(ready)PaintFrame();return true;}
protected override void WndProc(ref Message m){
 if(m.Msg==0x312 && m.WParam.ToInt32()==(int)key)RefreshMic(true);
 base.WndProc(ref m);}
static Bitmap Thumb(int n){
 Bitmap b=new Bitmap(120,36);using(var g=Graphics.FromImage(b)){g.ScaleTransform(.4f,.4f);g.TranslateTransform(10,13);Draw(g,false,Keys.F8,false,280,0,n,n,1);}return b;}
MicDot(bool sim){
 demo=sim;state=sim?(bool?)true:null;Text="MicDot";FormBorderStyle=FormBorderStyle.None;TopMost=true;DoubleBuffered=true;
 ClientSize=new Size(324,88);StartPosition=FormStartPosition.Manual;
 var area=Screen.PrimaryScreen.WorkingArea;Location=new Point(area.Left+(area.Width-Width)/2,area.Top+4);
 Restore();
 var menu=new ContextMenuStrip();ContextMenuStrip=menu;
 menu.Items.Add(sim?"演示模式 · 不控制设备":"仅控制 Windows 默认输入").Enabled=false;
 menu.Items.Add("切换静音",null,delegate{RefreshMic(true);});
 menu.Items.Add("分控混音 · 应用音量",null,delegate{ToggleMixer();});
 menu.Items.Add("设置与皮肤控制台",null,delegate{ShowSettingsHub();});
 var styles=new ToolStripMenuItem("切换风格");menu.Items.Add(styles);
 for(int i=0;i<names.Length;i++){
 int v=i;var item=new ToolStripMenuItem(names[v],Thumb(v),delegate{Style(v);});
 item.ImageScaling=ToolStripItemImageScaling.None;item.Padding=new Padding(3);styles.DropDownItems.Add(item);}
 var sys=new ToolStripMenuItem("系统声音律动"){Checked=play,CheckOnClick=true};
 sys.CheckedChanged+=delegate{play=sys.Checked;if(!play)output.Dispose();nextMeter=0;Frame();Save();};menu.Items.Add(sys);
 var sizes=new ToolStripMenuItem("调整长度");menu.Items.Add(sizes);
 foreach(int n in new[]{280,300,340,400,480}){int v=n;sizes.DropDownItems.Add(n+" px",null,delegate{ResizeTo(v);});}
 menu.Opening+=delegate{sizes.Text="调整长度   "+target+" px";styles.Text="风格   "+names[theme];};
 menu.Items.Add("恢复顶部居中",null,delegate{var r=Screen.PrimaryScreen.WorkingArea;Fit(new Point(r.Left+(r.Width-Width)/2,r.Top+4));Save();});
 menu.Items.Add(new ToolStripSeparator());
 foreach(Keys k in new[]{Keys.F8,Keys.F9,Keys.F10,Keys.F11}){
 Keys choice=k;menu.Items.Add("快捷键   "+choice,null,delegate{if(!Bind(choice))MessageBox.Show("快捷键被占用，请选择其他按键。");});}
 menu.Items.Add("打开声音设置",null,delegate{System.Diagnostics.Process.Start("ms-settings:sound");});
 menu.Items.Add("退出 MicDot",null,delegate{Close();});
 MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Left)return;start=Cursor.Position;origin=Location;drag=false;Capture=true;};
 MouseMove+=(s,e)=>{if(!Capture||e.Button!=MouseButtons.Left)return;Point p=Cursor.Position;int dx=p.X-start.X,dy=p.Y-start.Y;
 if(Math.Abs(dx)>3||Math.Abs(dy)>3)drag=true;if(drag)Fit(new Point(origin.X+dx,origin.Y+dy));};
 MouseUp+=(s,e)=>{if(e.Button!=MouseButtons.Left)return;Capture=false;if(drag){center=Left+Width/2;Save();}else if(e.X>=Width-54)Style((theme+1)%names.Length);else if(e.X>=Width-86)ToggleMixer();else RefreshMic(true);drag=false;};
 MouseWheel+=(s,e)=>{if(e.Delta!=0)ResizeTo(target+20*Math.Sign(e.Delta));};
 Shown+=delegate{InitSize();ready=true;RefreshMic(false);PaintFrame();if(!Bind(Keys.F8))MessageBox.Show("F8 已被占用。请退出旧版后右键选择 F8，或选择其他按键。");Frame();timer.Tick+=delegate{Frame();};timer.Start();};
 FormClosed+=delegate{Save();timer.Dispose();output.Dispose();if(mixer!=null)mixer.Dispose();if(settingsHub!=null)settingsHub.Dispose();if(key!=Keys.None)UnregisterHotKey(Handle,(int)key);};
}
void ToggleMixer(){
 if(mixer==null||mixer.IsDisposed)mixer=new MicDotMixer.MixerPopupForm(demo);
 string sub=theme>=9?names[theme].Split('·')[0].Trim()+"主题":"";
 mixer.ToggleNearCapsule(new Rectangle(Left+12,Top+12,Width-24,64),!Pale(theme),Col(theme,0),Col(theme,1),Col(theme,4),sub);
}
void ShowSettingsHub(){
 if(settingsHub==null||settingsHub.IsDisposed){
 settingsHub=new MicDotMixer.SettingsHubForm(
 names,theme,target,play,key,Thumb,
 delegate(int idx){Style(idx);},
 delegate(int len){ResizeTo(len);},
 delegate(bool on){play=on;if(!play)output.Dispose();nextMeter=0;Frame();Save();},
 delegate(Keys k){if(!Bind(k))MessageBox.Show("快捷键被占用，请选择其他按键。");},
 delegate{ToggleMixer();},
 delegate{RefreshMic(true);});
 }else{settingsHub.SyncState(theme,target,play,key);}
 if(!settingsHub.Visible)settingsHub.Show();
 settingsHub.Activate();
}
bool drag;
[STAThread]static void Main(string[] args){
 SetProcessDPIAware();Application.EnableVisualStyles();
 if(args.Length>0 && args[0]=="test"){
 string result="";
 if(!System.IO.File.Exists(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MicDot.ini"))){
 using(var real=new MicDot(false))using(var sim=new MicDot(true)){
 if(real.theme!=0||sim.theme!=0)throw new Exception("Default skin");
 result+="Default skin: "+names[real.theme]+" / demo: "+names[sim.theme]+" OK\n";}}
 using(var f=new MicDot(true)){
 if(!f.Bind(Keys.F8)&&!f.Bind(Keys.F9)&&!f.Bind(Keys.F10))result+="F8-F10 unavailable\n";else{
 var msg=Message.Create(f.Handle,0x312,(IntPtr)(int)f.key,IntPtr.Zero);f.WndProc(ref msg);if(f.state!=false)throw new Exception();
 f.WndProc(ref msg);if(f.state!=true)throw new Exception();result+=f.key+" register + simulated toggle x2 OK\n";UnregisterHotKey(f.Handle,(int)f.key);}
 }
 try{result+="Default input muted="+Access(false)+"\n";}catch(Exception ex){result+=ex.Message+"\n";}
 using(var m=new Meter())for(int flow=0;flow<1;flow++){
 try{m.Open(flow);float max=0;for(int i=0;i<18;i++){max=Math.Max(max,m.Value());System.Threading.Thread.Sleep(25);}
 result+=(flow==0?"Playback":"Mic")+" read OK; max="+max+"\n";}catch(Exception e){result+=e.ToString();}}
 using(var f=new MicDot(true)){
 f.CreateControl();var handle=f.Handle;f.Frame();result+="Layered render OK\n";
 f.InitSize();f.ResizeTo(600);f.Style(1);
 for(int i=0;i<45;i++){int prev=f.Width;f.Animate(16);if(f.Height!=88||f.Width<prev)throw new Exception();}if(f.Width!=504||f.blend!=1)throw new Exception();
 f.ResizeTo(100);f.Style(2);for(int i=0;i<45;i++)f.Animate(16);
 if(f.Width!=304||f.Height!=88||f.blend!=1)throw new Exception();
 for(int n=0;n<names.Length;n++){
 f.Style(n);for(int i=0;i<45;i++){f.Animate(16);if(i%5==0)f.PaintFrame();}
 if(f.theme!=n||f.blend!=1||f.Height!=88)throw new Exception();}
 result+="Styles, transitions, length bounds OK: "+names.Length+"\n";
 System.IO.Directory.CreateDirectory("frames");
 for(int j=0;j<120;j++){
 using(var b=new Bitmap(672,588))using(var canvas=Graphics.FromImage(b)){
 canvas.Clear(Color.FromArgb(234,236,250));canvas.ScaleTransform(2,2);
 for(int k=0;k<3;k++){var save=canvas.Save();canvas.TranslateTransform(18,17+k*98);Draw(canvas,j>=60,Keys.F8,false,300,.27f+.12f*Sin(j*Math.PI/15),9+k,9+k,1,j/30f);canvas.Restore(save);}
 b.Save("frames/"+j.ToString("000")+".png",System.Drawing.Imaging.ImageFormat.Png);}}
 result+="120 animation frames x 3 portraits OK\n";
 // Test WASAPI real session enumeration + demo mixer popup render
 var realSessions=MicDotMixer.WasapiMixerBackend.GetSessions(false);
 result+="WASAPI real sessions read OK: count="+realSessions.Count+"\n";
 using(var mp=new MicDotMixer.MixerPopupForm(true)){
 mp.SetDarkTheme(true);mp.RefreshSessions();mp.Location=new Point(200,200);mp.Opacity=1;mp.Show();Application.DoEvents();
 using(var mb=new Bitmap(mp.Width,mp.Height)){mp.DrawToBitmap(mb,new Rectangle(0,0,mp.Width,mp.Height));mb.Save("mixer-dark.png",System.Drawing.Imaging.ImageFormat.Png);}
 mp.SetDarkTheme(false);Application.DoEvents();
 using(var mb2=new Bitmap(mp.Width,mp.Height)){mp.DrawToBitmap(mb2,new Rectangle(0,0,mp.Width,mp.Height));mb2.Save("mixer-light.png",System.Drawing.Imaging.ImageFormat.Png);}
 mp.Hide();}
 using(var cap=new Bitmap(340,88))using(var cg=Graphics.FromImage(cap)){
 cg.Clear(Color.FromArgb(20,24,32));cg.TranslateTransform(12,12);Draw(cg,false,Keys.F8,true,316,0.38f,0,0,1);
 cap.Save("capsule-with-mixer.png",System.Drawing.Imaging.ImageFormat.Png);}
 // Export anime mixer + themed popup showcase (桃桃 / 阿澈 / 小雪)
 using(var mp=new MicDotMixer.MixerPopupForm(true)){
 using(var bmp=new Bitmap(1140,420))using(var ag=Graphics.FromImage(bmp)){
 ag.Clear(Color.FromArgb(236,238,248));
 int[] ats={9,10,11};
 for(int i=0;i<3;i++){
 int t=ats[i],ox=24+i*370;
 var save=ag.Save();ag.TranslateTransform(ox,18);
 Draw(ag,false,Keys.F8,false,340,0.42f,t,t,1,0.5f);
 ag.Restore(save);
 mp.SetThemePalette(!Pale(t),Col(t,0),Col(t,1),Col(t,4),names[t].Split('·')[0].Trim()+"主题");
 mp.RefreshSessions();mp.Location=new Point(-3000,-3000);mp.Opacity=1;mp.Show();Application.DoEvents();
 using(var mb=new Bitmap(mp.Width,mp.Height)){mp.DrawToBitmap(mb,new Rectangle(0,0,mp.Width,mp.Height));ag.DrawImage(mb,ox,96);}
 }
 bmp.Save("mixer-anime-themes.png",System.Drawing.Imaging.ImageFormat.Png);}
 mp.Hide();}
 result+="Mixer dark/light + anime 3-theme previews rendered OK\n";
 using(var hub=new MicDotMixer.SettingsHubForm(names,0,300,true,Keys.F8,Thumb,delegate{},delegate{},delegate{},delegate{},delegate{},delegate{})){
 hub.Location=new Point(-3000,-3000);hub.Show();Application.DoEvents();
 using(var hb=new Bitmap(hub.Width,hub.Height)){hub.DrawToBitmap(hb,new Rectangle(0,0,hub.Width,hub.Height));hb.Save("settings-hub.png",System.Drawing.Imaging.ImageFormat.Png);}
 hub.Hide();}
 result+="SettingsHub UI preview rendered OK\n";
 using(var bmp=new Bitmap(1392,820))using(var g=Graphics.FromImage(bmp)){
 using(var bg=new LinearGradientBrush(new Point(0,0),new Point(1392,820),Color.FromArgb(231,235,255),Color.FromArgb(253,237,242)))g.FillRectangle(bg,0,0,1392,820);
 g.ScaleTransform(2,2);for(int i=0;i<3;i++){
 var save=g.Save();g.TranslateTransform(28,12+130*i);
 Label(g,names[i+9],14,0,0,640,26,Color.FromArgb(53,43,85));
 g.TranslateTransform(0,42);Draw(g,false,Keys.F8,false,300,.44f,i+9,i+9,1);
 g.TranslateTransform(340,0);Draw(g,true,Keys.F8,false,300,.25f,i+9,i+9,1);g.Restore(save);}
 bmp.Save("anime.png",System.Drawing.Imaging.ImageFormat.Png);}}
 System.IO.File.WriteAllText("test.txt",result);return;}
 var app=new MicDot(args.Length>0 && args[0]=="demo");if(app.demo&&args.Length>1&&args[1]=="anime")app.theme=9;Application.Run(app);
}}
