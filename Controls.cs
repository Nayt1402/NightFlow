using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows.Automation;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Globalization;
using System.Collections.Generic;

internal static class SourceWindow {
 delegate bool Callback(IntPtr window,IntPtr data);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback callback,IntPtr data);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int size);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder id);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static string Id(uint pid){
  var h=OpenProcess(0x1000,false,pid);
  if(h==IntPtr.Zero)return "";
  try{uint size=512;var s=new StringBuilder(512);return GetApplicationUserModelId(h,ref size,s)==0?s.ToString():"";}finally{CloseHandle(h);}
 }
 public static IntPtr Find(string app,string track){
  if(string.IsNullOrEmpty(app))return IntPtr.Zero;
  int best=0;
  IntPtr target=IntPtr.Zero;
  var known=new Dictionary<uint,int>();
  EnumWindows((h,_)=>{
   try{
    if(!IsWindowVisible(h)&&SourceRules.Music(app)==0)return true;
    var b=new StringBuilder(512);
    if(GetWindowText(h,b,b.Capacity)==0)return true;
    string title=b.ToString();
    GetWindowThreadProcessId(h,out var pid);
    if(!known.TryGetValue(pid,out int score)){
     using(var p=Process.GetProcessById((int)pid)){
      string name=p.ProcessName;
      score=MatchApp.Score(app,name,Id(pid),"","");
      if(score==0&&app.ToLowerInvariant().Contains("yandexbrowser")&&name=="browser")score=75;
     }
     known[pid]=score;
    }
    bool matches=!string.IsNullOrWhiteSpace(track)&&track!="NightFlow"&&title.IndexOf(track,StringComparison.OrdinalIgnoreCase)>=0;
    if(score==0)return true;
    if(matches)score+=100;
    if(IsWindowVisible(h))score+=20;
    if(score>best){best=score;target=h;}
   }catch{}
   return true;
  },IntPtr.Zero);
  return target;
 }
 public static bool Exists(string app,string title)=>Find(app,title)!=IntPtr.Zero;
 public static bool Open(string source,string title){
  IntPtr h=Find(source,title);
  if(h==IntPtr.Zero)return false;
  if(IsIconic(h))ShowWindowAsync(h,9);else if(!IsWindowVisible(h))ShowWindowAsync(h,5);
  SetForegroundWindow(h);return true;
 }
}
// Native volume is opt-in. Never scan on a timer or on transport commands.
internal interface ILevel { double Read();void Set(double f); }
internal sealed class InAppVolume:ILevel {
 readonly AutomationElement element;
 readonly RangeValuePattern range;
 readonly ValuePattern text;
 readonly double min,max;
 readonly bool percent;
 public double Fraction{get;private set;}
 InAppVolume(AutomationElement e,RangeValuePattern r){
  element=e;range=r;var v=r.Current;
  if(v.IsReadOnly||v.Maximum<=v.Minimum)throw new InvalidOperationException();
  min=v.Minimum;max=v.Maximum;Fraction=(v.Value-min)/(max-min);
 }
 InAppVolume(AutomationElement e,ValuePattern v){
  element=e;text=v;var data=v.Current;
  if(data.IsReadOnly)throw new InvalidOperationException();
  string s=data.Value.Trim();percent=s.EndsWith("%");
  double n=double.Parse(s.TrimEnd('%').Replace(',','.'),CultureInfo.InvariantCulture);
  if(n<0||n>100||(!percent&&n<=1))throw new InvalidOperationException();
  min=0;max=100;Fraction=n/100;
 }
 public static InAppVolume Find(string app,string title,bool allowExpand){
  var h=SourceWindow.Find(app,title);
  if(h==IntPtr.Zero)return null;
  var root=AutomationElement.FromHandle(h);
  if(SourceRules.Browser(app)&&!string.IsNullOrEmpty(title)&&(root.Current.Name??"").IndexOf(title,StringComparison.OrdinalIgnoreCase)<0)return null;
  var filter=new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Slider),
    new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Громкость",PropertyConditionFlags.IgnoreCase),
    new PropertyCondition(AutomationElement.NameProperty,"Volume",PropertyConditionFlags.IgnoreCase)));
  var e=root.FindFirst(TreeScope.Descendants,filter);
  if(e==null||!e.Current.IsEnabled)return null;
  if(e.TryGetCurrentPattern(RangeValuePattern.Pattern,out object r))return new InAppVolume(e,(RangeValuePattern)r);
  if(e.TryGetCurrentPattern(ValuePattern.Pattern,out object v))return new InAppVolume(e,(ValuePattern)v);
  return null;
 }
 public double Read(){
  if(!element.Current.IsEnabled)throw new InvalidOperationException();
  if(range!=null)Fraction=(range.Current.Value-min)/(max-min);
  else Fraction=double.Parse(text.Current.Value.Trim().TrimEnd('%').Replace(',','.'),CultureInfo.InvariantCulture)/100;
  return Math.Max(0,Math.Min(1,Fraction));
 }
 public void Set(double f){
  double value=min+Math.Max(0,Math.Min(1,f))*(max-min);
  if(range!=null){
   if(range.Current.SmallChange>=1&&max-min>=20)value=Math.Round(value);
   range.SetValue(value);
  }else text.SetValue(Math.Round(value).ToString(CultureInfo.InvariantCulture)+(percent?"%":""));
 }
}

internal sealed class VolumePanel:Form {
 readonly Player host;
 readonly Font font=new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly ToolTip hint=new ToolTip();
 ILevel control;
 bool native;
 double wheel,deadline,nextWrite;
 static int probing;
 bool held,busy,checking;
 string app,title;
 int generation;
 double? write;
 double fraction,lastAction,probeAt;
 readonly Stopwatch clock=Stopwatch.StartNew();
 public VolumePanel(Player p){
  host=p;FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;
  StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;DoubleBuffered=true;
  BackColor=Color.FromArgb(21,21,24);
 }
 protected override bool ShowWithoutActivation=>true;
 public void Align(){
  var a=Screen.FromControl(host).WorkingArea;
  var h=Math.Min(a.Height,Math.Max(165,Math.Min(258,(int)(212*host.skin.S))));
  int w=Math.Max(46,Math.Min(74,h/4));
  int x=host.Left-9-w;
  if(x<a.Left)x=host.Right+9;
  if(x+w>a.Right){x=Math.Max(a.Left,host.Left-w-5);if(x+w>host.Left)x=host.Left;}
  int y=Math.Max(a.Top,Math.Min(a.Bottom-h,host.Bottom-h));
  if(x==host.Left)y=host.Top>=a.Top+h+5?host.Top-h-5:Math.Min(a.Bottom-h,host.Bottom+6);
  SetBounds(x,y,w,h);
  using(var path=Skin.Round(ClientRectangle,w/2f)){var old=Region;Region=new Region(path);old?.Dispose();}
  TopMost=host.TopMost;
 }
 public void Open(string source,string track,bool direct=false){
  native=direct;wheel=0;nextWrite=0;deadline=clock.Elapsed.TotalSeconds+1.5;
  if(!Visible||source!=app){generation++;control=null;checking=true;write=null;busy=false;probeAt=0;}
  app=source;title=track;
  Align();if(!Visible)Show(host);host.skin.Volume=true;
  lastAction=clock.Elapsed.TotalSeconds;Pump();
 }
 public void Dismiss(){
  generation++;write=null;held=false;Capture=false;Hide();host.skin.Volume=false;control=null;busy=false;
 }
 public void Adjust(int delta){
  lastAction=clock.Elapsed.TotalSeconds;
  if(control!=null)Queue(fraction+.025*delta/120d);else if(checking)wheel+=.025*delta/120d;
 }
 public void Tick(){
  if(!Visible)return;
  var now=clock.Elapsed.TotalSeconds;
  if(held||Bounds.Contains(Cursor.Position)||host.skin.Hover==4)lastAction=now;
  if(now-lastAction>3.1){Dismiss();return;}
  if(busy&&now>deadline){generation++;checking=busy=false;control=null;write=null;probeAt=double.MaxValue;Invalidate();return;}
  if(!busy&&(write.HasValue?now>=nextWrite:now>probeAt))Pump();
 }
 void Queue(double value){
  if(control==null&&!checking)return;
  lastAction=clock.Elapsed.TotalSeconds;fraction=Math.Max(0,Math.Min(1,value));wheel=0;write=fraction;Invalidate();
 }
 async void Pump(){
  if(busy||!Visible)return;
  busy=true;
  int token=generation;
  var local=control;var requested=write;write=null;
  var a=app;var t=title;var direct=native;
  deadline=clock.Elapsed.TotalSeconds+1.5;nextWrite=clock.Elapsed.TotalSeconds+(direct?.075:.03);
  try{
   var job=Task.Run(()=>{
    ILevel result=local;
    if(result==null&&!direct){var mixer=new Audio(a);if(mixer.Available)result=mixer;}
    if(result==null&&direct&&Interlocked.Exchange(ref probing,1)==0){
     try{result=InAppVolume.Find(a,t,false);}finally{Interlocked.Exchange(ref probing,0);}
    }
    if(result==null)return Tuple.Create<ILevel,double>(null,0);
    if(requested.HasValue)result.Set(requested.Value);
    return Tuple.Create(result,result.Read());
   });
   var pair=await job;
   if(token!=generation||IsDisposed)return;
   control=pair.Item1;
   if(control!=null&&!write.HasValue&&!held){
    fraction=pair.Item2;if(wheel!=0)Queue(fraction+wheel);host.skin.Level=fraction;host.skin.Muted=fraction<.001;
   }
  }catch{if(token==generation)control=null;}
  finally{
   if(token==generation&&!IsDisposed){
    checking=false;busy=false;if(control==null)write=null;probeAt=control==null||direct?double.MaxValue:clock.Elapsed.TotalSeconds+.65;
    hint.SetToolTip(this,control==null?"Регулятор недоступен. Нажми, чтобы открыть приложение.":native?"Встроенная громкость":"Микшер приложения. Правый клик по динамику — встроенная громкость");
    Invalidate();
   }
  }
 }
 float StartY=>25;float EndY=>Height-41;
 void Drag(int y)=>Queue((EndY-y)/(EndY-StartY));
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;
  if(control!=null||checking){held=Capture=true;Drag(e.Y);}
  else if(!checking){SourceWindow.Open(app,title);probeAt=0;lastAction=clock.Elapsed.TotalSeconds;}}
 protected override void OnMouseMove(MouseEventArgs e){if(held)Drag(e.Y);}
 protected override void OnMouseUp(MouseEventArgs e){if(held)Drag(e.Y);held=Capture=false;}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)held=false;}
 protected override void OnMouseWheel(MouseEventArgs e)=>Adjust(e.Delta);
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics; Skin.Prepare(g);float x=Width/2f;
  using(var b=new LinearGradientBrush(ClientRectangle,host.skin.Tint,host.skin.Base,85))g.FillRectangle(b,ClientRectangle);
  using(var path=Skin.Round(new RectangleF(1,1,Width-2,Height-2),x-1))using(var pen=new Pen(Skin.White(116)))g.DrawPath(pen,path);
  Skin.Fill(g,new RectangleF(x-4,StartY,8,EndY-StartY),4,Skin.White(52));
  if(control!=null||write.HasValue){
   float h=(float)fraction*(EndY-StartY);
   Skin.Fill(g,new RectangleF(x-4,EndY-h,8,h),4,Skin.White(229));
   g.FillEllipse(Brushes.White,x-7,EndY-h-7,14,14);
  }
  Skin.Text(g,checking&&!write.HasValue?"…":control==null&&!write.HasValue?"—":Math.Round(fraction*100)+"%",font,new RectangleF(1,Height-35,Width-2,24),245,true);
 }
 protected override void Dispose(bool disposing){if(disposing){font.Dispose();hint.Dispose();}base.Dispose(disposing);}
}
