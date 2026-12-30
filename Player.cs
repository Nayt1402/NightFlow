using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using Timer=System.Windows.Forms.Timer;

static class Start{
 [STAThread] static void Main(){
  AppDomain.CurrentDomain.AssemblyResolve+=Dependencies.Load;
  Run();
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 static void Run(){
  try{
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   Application.ThreadException+=(s,e)=>Log(e.Exception);
   using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\NightFlow.Glass.041",out var first)){
    if(!first){restore.Set();return;}
    using(var form=new Player()){
     form.Shown+=(s,e)=>{var listener=ThreadPool.RegisterWaitForSingleObject(restore,(_,t)=>{try{form.BeginInvoke((Action)form.Bring);}catch{}},null,Timeout.Infinite,false);form.FormClosed+=(s1,e1)=>listener.Unregister(null);};
     Application.Run(form);
    }
   }
  }catch(Exception e){Fail(e);}
 }
 public static void Log(Exception e){try{var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NightFlow");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"last-error.txt"),DateTime.Now+" "+e);}catch{}}
 static void Fail(Exception e)=>MessageBox.Show(e.ToString(),"NightFlow 0.4.1");
}
sealed class Player : Form{
 internal readonly Skin skin=new Skin();
 readonly NotifyIcon tray=new NotifyIcon();
 readonly Timer poll=new Timer{Interval=720};
 readonly Stopwatch watch=Stopwatch.StartNew();
 readonly ManualResetEvent active=new ManualResetEvent(false);
 volatile bool done;
 volatile int targetRate=60;
 double cost;
 const int cap=120;
 int queued,readCount;
 double nextLyric,basePosition,baseAt,rate=1;

 internal bool Locked,ShowLine;
 internal Settings menu;
 Media media;
 Visualizer visualizer;
 VolumePanel volumePanel;
 bool canAnalyze=true;
 bool wantsAudio=>Visible&&!done&&(skin.Style==1||skin.Style==2)&&!skin.Paused;
 void UpdateAudio(){
  if(!canAnalyze)return;
  try{
   if(wantsAudio&&visualizer==null)visualizer=new Visualizer();
   visualizer?.Enable(wantsAudio);
  }catch(Exception e){canAnalyze=false;Start.Log(e);}
 }
 bool reading,quit;
 string key="";
 int capture=-1,edges;
 Point last;
 Rectangle original;
 double highlightUntil;
 float mouseTarget=-1;
 Layer layer;
 bool layered=true;
 protected override CreateParams CreateParams{
  get{var p=base.CreateParams;if(layered)p.ExStyle|=0x80000;return p;}
 }
 CancellationTokenSource lyricRequest;
 LyricPane pane;
 readonly Dictionary<string,LyricData> cache=new Dictionary<string,LyricData>();
 int commandVersion;
 double lastAction=-1;

 

 static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NightFlow");
 const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";

 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
 static extern IntPtr CreateWaitableTimerExW(IntPtr attributes,string name,uint flags,uint access);
 [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr timer,ref long time,int interval,IntPtr callback,IntPtr arg,bool resume);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h,int ms);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

 internal bool Startup{
  get{using(var r=Registry.CurrentUser.OpenSubKey(Run))return string.Equals((string)r?.GetValue("NightFlow"),"\""+Application.ExecutablePath+"\"",StringComparison.OrdinalIgnoreCase);}
  set{using(var r=Registry.CurrentUser.CreateSubKey(Run)){if(value)r.SetValue("NightFlow","\""+Application.ExecutablePath+"\"");else if(Startup)r.DeleteValue("NightFlow",false);}}
 }
 internal void Save(){
  try{
   Directory.CreateDirectory(Root);
   File.WriteAllText(Path.Combine(Root,"glass.ini"),string.Join(" ",new int[]{skin.Style,Left,Top,Width,Height,TopMost?1:0,Locked?1:0,skin.Theme,skin.Motion?1:0,cap,0,0}));
  }catch{}
 }
 float dpi=1;
 internal Player(){
  Text="NightFlow";Name="NightFlow";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
  DoubleBuffered=true;ResizeRedraw=true;TopMost=true;ShowInTaskbar=true;BackColor=Color.FromArgb(10,10,12);
  using(var gfx=Graphics.FromHwnd(IntPtr.Zero))dpi=gfx.DpiX/96f;
  bool loaded=false;
  try{
   var a=File.ReadAllText(Path.Combine(Root,"glass.ini")).Split(' ').Select(int.Parse).ToArray();
   if(a.Length==12&&a[0]>=0&&a[0]<5&&a[3]>160&&a[4]>70&&a[3]<4000&&a[4]<4000){
    skin.Style=a[0];TopMost=a[5]!=0;Locked=a[6]!=0;skin.Theme=a[7];skin.Motion=a[8]!=0;
    Bounds=new Rectangle(a[1],a[2],a[3],a[4]);SetLimits();
    loaded=Screen.AllScreens.Any(sc=>sc.WorkingArea.IntersectsWith(new Rectangle(Left+18,Top+18,55,50)));
   }
  }catch{}
  if(!loaded){
   ResetSize();Place(Screen.PrimaryScreen);
   try{Startup=true;}catch{}
  }
  UpdateShape();
  LocationChanged+=(s,e)=>{if(pane!=null&&pane.Visible)pane.Align();if(volumePanel!=null&&volumePanel.Visible)volumePanel.Align();};
  try{
   using(var rk=Registry.CurrentUser.OpenSubKey(Run)){
    var previous=rk?.GetValue("NightFlow") as string;
    if(previous!=null&&Path.GetFileName(previous.Trim('"')).StartsWith("NightFlow",StringComparison.OrdinalIgnoreCase)&&!Startup)Startup=true;
   }
  }catch{}
  tray.Icon=Icon;tray.Text="NightFlow";tray.Visible=true;
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Bring();else if(e.Button==MouseButtons.Right)SettingsAt(Cursor.Position);else if(e.Button==MouseButtons.Middle)Quit();};
  poll.Tick+=(s,e)=>Read();
  Shown+=(s,e)=>{
   new Thread(RenderLoop){Name="NightFlow display",IsBackground=true}.Start();
   poll.Start();active.Set();Read();Save();
  };
  VisibleChanged+=(s,e)=>{if(Visible&&WindowState!=FormWindowState.Minimized){active.Set();poll.Start();}else{active.Reset();poll.Stop();visualizer?.Enable(false);}};
  Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)HidePlayer();};
  FormClosing+=(s,e)=>{if(!quit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HidePlayer();}};
  FormClosed+=(s,e)=>{Save();done=true;active.Set();lyricRequest?.Cancel();layer?.Dispose();visualizer?.Dispose();volumePanel?.Dispose();pane?.Dispose();menu?.Dispose();tray.Dispose();skin.Art?.Dispose();skin.Dispose();poll.Dispose();};
 }
 void UpdateShape(){
  if(skin==null||ClientSize.Width<20||ClientSize.Height<20||WindowState==FormWindowState.Minimized)return;
  skin.Layout(ClientSize.Width,ClientSize.Height);
  layer?.Dispose();layer=null;
  if(pane!=null&&pane.Visible)pane.Align();
  if(volumePanel!=null&&volumePanel.Visible)volumePanel.Align();
  if(layered)return;
  using(var path=Skin.Round(new RectangleF(0,0,Width,Height),skin.Radius)){
   var prev=Region;Region=new Region(path);prev?.Dispose();
  }
 }
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);UpdateShape();}
 internal void Bring(){WindowState=FormWindowState.Normal;Show();Activate();active.Set();poll.Start();Read();}
 internal void HidePlayer(){volumePanel?.Dismiss();menu?.Hide();if(ShowLine)ToggleLyrics();Hide();active.Reset();poll.Stop();}
 internal void Quit(){quit=true;Close();}
 internal void Place(Screen screen){
  var area=screen.WorkingArea;
  Location=new Point(Math.Max(area.Left,area.Right-Width-26),Math.Max(area.Top,area.Bottom-Height-26));
  Save();
 }
 void SetLimits(){
  var sz=Skin.Sizes[skin.Style];
  MinimumSize=new Size((int)(sz.Width*.78f*dpi),(int)(sz.Height*.78f*dpi));
  MaximumSize=new Size((int)(sz.Width*2.7f*dpi),(int)(sz.Height*2.7f*dpi));
 }
 void ResetSize(){
  MaximumSize=Size.Empty;MinimumSize=Size.Empty;
  var sz=Skin.Sizes[skin.Style];Size=new Size((int)(sz.Width*dpi),(int)(sz.Height*dpi));SetLimits();
 }
 internal void SetLayout(int id){
  var area=Screen.FromControl(this).WorkingArea;int right=Right,bottom=Bottom;
  volumePanel?.Dismiss();skin.Style=id;UpdateAudio();ResetSize();UpdateShape();
  Left=Math.Max(area.Left,Math.Min(right,area.Right)-Width);Top=Math.Max(area.Top,Math.Min(bottom,area.Bottom)-Height);
  Save();Invalidate();
 }
 internal void SettingsAt(Point anchor){
  if(menu==null||menu.IsDisposed)menu=new Settings(this);
  menu.Open(anchor);
 }
 void Volume(bool toggle){
  if(volumePanel==null||volumePanel.IsDisposed)volumePanel=new VolumePanel(this);
  if(toggle&&volumePanel.Visible){volumePanel.Dismiss();return;}
  if(!volumePanel.Visible)volumePanel.Open(media?.Source??"",skin.Title);
 }
 internal void RefreshPanels(){
  if(pane!=null&&pane.Visible)pane.TopMost=TopMost;
  if(volumePanel!=null&&volumePanel.Visible)volumePanel.TopMost=TopMost;
 }
 internal void Redraw(){skin.Clear();pane?.Invalidate();volumePanel?.Invalidate();menu?.Invalidate();Invalidate();Save();}
 async void Read(){
  if(reading||done)return;
  reading=true;
  int version=commandVersion;
  try{
   media=media??new Media();
   try{await media.Read(readCount++%2==0);}catch(Exception ex){
    if(readCount%8==0)Start.Log(ex);
    return;
   }
   if(done||version!=commandVersion)return;
   bool same=key==media.Key&&!skin.Paused&&!media.Paused;
   skin.Paused=media.Paused;skin.Total=media.Duration;rate=media.Rate;
   if(capture!=7){
    double delta=skin.Now-media.Position;
    glide=same&&Math.Abs(delta)<.68?delta:0;
    basePosition=media.Position;baseAt=watch.Elapsed.TotalSeconds;
   }
   if(skin.Title!=media.Title||skin.Artist!=media.Artist||skin.Art!=media.Cover||key!=media.Key){
    skin.Title=media.Title;skin.Artist=media.Artist;
    if(skin.Art!=media.Cover){skin.Art?.Dispose();skin.Art=media.Cover;}
    if(key!=media.Key){if(!key.StartsWith(media.Source+"|",StringComparison.Ordinal)){skin.Level=.65;skin.Muted=false;}key=media.Key;volumePanel?.Dismiss();if(ShowLine)LoadLyrics();}
    skin.Clear();
   }
   UpdateAudio();
   if(volumePanel!=null&&volumePanel.Visible)volumePanel.Invalidate();
  }finally{reading=false;}
 }
 void RenderLoop(){
  var clock=Stopwatch.StartNew();double next=0;
  IntPtr timer=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
  try{
   while(!done){
    active.WaitOne();if(done)break;
    int target=targetRate;
    if(target>0){
     double period=1000d/target;
     double now=clock.Elapsed.TotalMilliseconds;
     if(next<now-period || next>now+period*1.1)next=now;
     double wait=next-now;
     if(wait>0){
      long due=-(long)(wait*10000+1);
      if(timer!=IntPtr.Zero&&SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))WaitForSingleObject(timer,100);
      else Thread.Sleep(Math.Max(1,(int)Math.Round(wait)));
     }
     next+=period;
    }
    if(!active.WaitOne(0)||Interlocked.Exchange(ref queued,1)!=0)continue;
    try{BeginInvoke((Action)Frame);}catch{return;}
   }
  }finally{if(timer!=IntPtr.Zero)CloseHandle(timer);}
 }
 double frameTime,glide;
 void Frame(){
  try{RenderOne();}finally{Interlocked.Exchange(ref queued,0);}
 }
 void RenderOne(){
  if(done||!Visible||WindowState==FormWindowState.Minimized)return;
  double now=watch.Elapsed.TotalSeconds;
  double dt=Math.Max(0,Math.Min(.1,now-frameTime));frameTime=now;
  bool interactive=capture>=0||skin.Volume||highlightUntil>now;
  int wanted=interactive||!skin.Paused?cap:ShowLine?60:skin.Motion?30:8;
  targetRate=cost>.0055?Math.Min(40,wanted):cost>.0027?Math.Min(60,wanted):wanted;
  volumePanel?.Tick();
  if(skin.Down>=0&&skin.Down<=2&&highlightUntil<now)skin.Down=-1;
  float goal=mouseTarget<0?(float)(.5+.49*Math.Sin(now*1.02)):mouseTarget;
  skin.Pointer+=(float)((goal-skin.Pointer)*(1-Math.Exp(-dt*10)));
  if(skin.Motion)skin.Time=now;
  glide*=Math.Exp(-dt*5);
  if(capture!=7)skin.Now=Math.Min(skin.Total,Math.Max(0,basePosition+glide+(skin.Paused?0:(now-baseAt)*rate)));
  if(!skin.Wave.IsEmpty&&visualizer!=null)visualizer.Animate(skin.Peaks,dt);
  if(ShowLine&&pane!=null&&now>=nextLyric){
   nextLyric+=1d/60;if(nextLyric<now-.016)nextLyric=now+1d/60;
   pane.TickAt(skin.Now);
  }
  if(layered){
   try{
    if(layer==null)layer=new Layer(ClientSize,skin.Radius);
    layer.Present(Handle,skin);
   }catch(Exception e){
    Start.Log(e);layer?.Dispose();layer=null;layered=false;
    UpdateStyles();UpdateShape();Invalidate();
   }
  }else Invalidate();
  cost+=(watch.Elapsed.TotalSeconds-now-cost)*.08;
 }
 protected override void OnPaint(PaintEventArgs e){
  if(layered||skin==null||skin.S<=0)return;
  try{skin.Draw(e.Graphics);}catch(Exception err){Start.Log(err);skin.Clear();}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys keyData){
  if(keyData==(Keys.Control|Keys.Q)){Quit();return true;}
  if(keyData==Keys.Space){Command(1);return true;}
  return base.ProcessCmdKey(ref m,keyData);
 }
 int Edge(Point p){
  int pad=(int)(8*dpi),corner=(int)(19*dpi);
  int x=p.X<pad?1:p.X>=Width-pad?2:0,y=p.Y<pad?4:p.Y>=Height-pad?8:0;
  if((p.X<corner||p.X>Width-corner)&&(p.Y<corner||p.Y>Height-corner))return (p.X<corner?1:2)|(p.Y<corner?4:8);
  return x|y;
 }
 PointF Logical(Point p)=>new PointF(p.X/skin.S,p.Y/skin.S);
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Right){
   if(skin.Hit(Logical(e.Location))==4){
    if(volumePanel==null||volumePanel.IsDisposed)volumePanel=new VolumePanel(this);
    if(volumePanel.Visible)volumePanel.Dismiss();
    volumePanel.Open(media?.Source??"",skin.Title,true);
   }else SettingsAt(Cursor.Position);return;
  }
  if(e.Button!=MouseButtons.Left)return;
  var p=Logical(e.Location);
  last=Cursor.Position;original=Bounds;edges=Edge(e.Location);
  capture=edges!=0?10:skin.Hit(p);
  if(capture==-1)capture=Locked?-1:9;
  if(capture!=4&&skin.Volume)volumePanel?.Dismiss();
  if(capture==7&&(media==null||!media.CanSeek||skin.Total<=0))capture=-1;
  skin.Down=capture;
  if(capture>=0&&capture<=2){
   int action=capture;capture=-1;Capture=false;highlightUntil=watch.Elapsed.TotalSeconds+.16;skin.Down=action;Command(action);return;
  }
  Capture=capture>=0;
  if(capture==7)Scrub(p.X);
  Invalidate();
 }
 void Scrub(float x){
  double frac=Math.Min(1,Math.Max(0,(x-skin.Track.X)/skin.Track.Width));
  skin.Now=frac*skin.Total;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(capture==8&&!Locked&&(Math.Abs(Cursor.Position.X-last.X)>5||Math.Abs(Cursor.Position.Y-last.Y)>5))capture=9;
  if(capture==10||capture==9){
   var delta=new Size(Cursor.Position.X-last.X,Cursor.Position.Y-last.Y);
   if(capture==9){Location=original.Location+delta;return;}
   int w=original.Width+((edges&1)!=0?-delta.Width:(edges&2)!=0?delta.Width:0);
   int h=original.Height+((edges&4)!=0?-delta.Height:(edges&8)!=0?delta.Height:0);
   w=Math.Max(MinimumSize.Width,Math.Min(MaximumSize.Width,w));
   h=Math.Max(MinimumSize.Height,Math.Min(MaximumSize.Height,h));
   SetBounds((edges&1)!=0?original.Right-w:original.Left,(edges&4)!=0?original.Bottom-h:original.Top,w,h);return;
  }
  var p=Logical(e.Location);
  mouseTarget=Math.Max(0,Math.Min(1,p.X/skin.W));skin.Hover=skin.Hit(p);
  if(capture==7){Scrub(p.X);return;}
  int edge=Edge(e.Location);
  Cursor=edge==5||edge==10?Cursors.SizeNWSE:edge==6||edge==9?Cursors.SizeNESW:edge==1||edge==2?Cursors.SizeWE:edge==4||edge==8?Cursors.SizeNS:skin.Hover>=0?Cursors.Hand:Locked?Cursors.Default:Cursors.SizeAll;
 }
 protected override void OnMouseLeave(EventArgs e){skin.Hover=-1;mouseTarget=-1;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){capture=skin.Down=-1;}}
 protected override void OnMouseUp(MouseEventArgs e){
  int n=capture;capture=skin.Down=-1;Capture=false;

  if(n>=9){Save();return;}
  if(n==7){glide=0;basePosition=skin.Now;baseAt=watch.Elapsed.TotalSeconds;Command(3);}
  else if(n>=0&&n==skin.Hit(Logical(e.Location))){
   if(n==3||n==5)SettingsAt(Cursor.Position);
   else if(n==4)Volume(true);
   else if(n==8&&media!=null)OpenSource();
   else if(n==6)ToggleLyrics();
  }
  Invalidate();
 }
 protected override void OnMouseWheel(MouseEventArgs e){
  Volume(false);volumePanel.Adjust(e.Delta);
 }
 void OpenSource(){
  if(!SourceWindow.Open(media.Source,skin.Title))tray.ShowBalloonTip(2200,"NightFlow","Окно приложения не найдено.",ToolTipIcon.Info);
 }
 async void Command(int n){
  var now=watch.Elapsed.TotalSeconds;
  if(n!=3&&now-lastAction<.14)return;
  lastAction=now;
  var owner=media;if(owner==null)return;
  int request=++commandVersion;
  string source=owner.Source,track=skin.Title;
  var target=owner.Selected;
  bool resume=skin.Paused;double at=skin.Now,start=owner.start;
  if(n==1)owner.Hold();
  try{
   var job=Task.Run(()=>Media.Send(target,n,at,start,resume));
   bool sent=await Task.WhenAny(job,Task.Delay(1350))==job&&await job;
   if(done||request!=commandVersion||source!=media?.Source)return;
   if(!sent&&n<3){
    if(!sent&&!done&&request==commandVersion&&source==media?.Source)tray.ShowBalloonTip(2000,"NightFlow","Плеер не ответил. Нажми на обложку, чтобы открыть его.",ToolTipIcon.Info);
   }
   await Task.Delay(150);
   if(!done&&Visible)Read();
  }catch(Exception ex){Start.Log(ex);}
 }
 internal void ToggleLyrics(){
  ShowLine=!ShowLine;skin.LyricsOn=ShowLine;
  if(!ShowLine){lyricRequest?.Cancel();pane?.Hide();return;}
  if(pane==null||pane.IsDisposed)pane=new LyricPane(this);
  pane.Align();pane.Show(this);LoadLyrics();
 }
 async void LoadLyrics(){
  lyricRequest?.Cancel();
  var request=lyricRequest=new CancellationTokenSource();
  string track=key,title=skin.Title,artist=media?.SongArtist??"";
  double duration=skin.Total;
  if(track==""||media==null){pane.Set(new LyricData());return;}
  if(cache.TryGetValue(track,out var existing)){pane.Set(existing);return;}
  pane.Set(new LyricData{Status="Ищем текст…"});
  try{
   await Task.Delay(320,request.Token);
   var data=await LyricData.Search(title,artist,duration,request.Token);
   if(done||request.IsCancellationRequested||track!=key||!ShowLine)return;
   if(cache.Count>24)cache.Clear();
   cache[track]=data;pane.Set(data);
  }catch(Exception){
   if(!done&&ShowLine&&!request.IsCancellationRequested&&track==key)pane.Set(new LyricData{Status="Поиск недоступен. Попробуй позже."});
  }
 }
}
