using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Diagnostics;

internal sealed class LyricData {
 public sealed class Record {
  public string trackName{get;set;}
  public string artistName{get;set;}
  public double? duration{get;set;}
  public string syncedLyrics{get;set;}
  public string plainLyrics{get;set;}
 }
 public List<Tuple<double,string>> Rows=new List<Tuple<double,string>>();
 public bool Synced;
 public string Status="текст трека не найден";
 static readonly Regex Tag=new Regex(@"\[(\d{1,4}):(\d{2})(?:[.:](\d{1,3}))?\]");
 public static LyricData Parse(string timed,string plain){
  var result=new LyricData();
  string input=timed??"";
  var offset=Regex.Match(input,@"(?i)\[offset:([+-]?\d{1,8})\]");
  double shift=offset.Success?int.Parse(offset.Groups[1].Value,CultureInfo.InvariantCulture)/1000d:0;
  foreach(string line in input.Split('\n')){
   var words=Tag.Replace(line,"").Trim();
   foreach(Match m in Tag.Matches(line)){
    double when=int.Parse(m.Groups[1].Value)*60+int.Parse(m.Groups[2].Value)+int.Parse(m.Groups[3].Value.PadRight(3,'0'))/1000d-shift;
    result.Rows.Add(Tuple.Create(when,words));
   }
  }
  result.Rows=result.Rows.OrderBy(x=>x.Item1).ToList();
  result.Synced=result.Rows.Any(x=>x.Item2!="");
  if(!result.Synced){
   result.Rows.Clear();
   foreach(var row in (plain??"").Split('\n'))if(row.Trim()!="")result.Rows.Add(Tuple.Create(0d,row.Trim()));
  }
  if(result.Rows.Count>0)result.Status="";
  return result;
 }
 public int At(double sec){
  int lo=0,hi=Rows.Count;
  while(lo<hi){int m=(lo+hi)/2;if(Rows[m].Item1<=sec)lo=m+1;else hi=m;}
  return lo-1;
 }
 static string Clean(string text)=>Regex.Replace((text??"").ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\p{N}]","");
 static string MainArtist(string a)=>Regex.Split(a??"", @"(?i)\s*(?:,|;|&|\bfeat\.?\s|\bft\.\s)\s*")[0].Trim();
 public static LyricData Choose(IEnumerable<Record> candidates,string title,string artist,double total){
  string name=Clean(title),who=Clean(MainArtist(artist));
  int best=-1;var answer=new LyricData();
  foreach(var r in candidates){
   if(r==null||Clean(r.trackName)!=name)continue;
   if(who!=""&&Clean(MainArtist(r.artistName))!=who&&Clean(r.artistName)!=Clean(artist))continue;
   double delta=total>0&&r.duration>0?Math.Abs(total-r.duration.Value):0;
   if(delta>6||who==""&&(total==0||!r.duration.HasValue||delta>2))continue;
   int score=(string.IsNullOrWhiteSpace(r.syncedLyrics)?0:20)+(Clean(r.artistName)==Clean(artist)?4:0)+6-(int)delta;
   if(score<=best)continue;
   var data=Parse(r.syncedLyrics,r.plainLyrics);
   if(data.Rows.Count>0){answer=data;best=score;}
  }
  return answer;
 }
 static readonly HttpClient client=new HttpClient{Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=2000000};
 public static async Task<LyricData> Search(string title,string artist,double duration,CancellationToken cancel){
  if(string.IsNullOrWhiteSpace(title)||title=="NightFlow")return new LyricData();
  if(string.IsNullOrWhiteSpace(artist)){
   var fields=Regex.Split(title,@"\s+[-–—]\s+");
   if(fields.Length==2){artist=fields[0];title=fields[1];}
  }
  string clean=Regex.Replace(title,@"(?i)\s*[\[(](?:official (?:music )?(?:video|audio)|lyrics?|текст песни|официальный клип)[\])]\s*$","").Trim();
  string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(clean);
  if(!string.IsNullOrWhiteSpace(artist))url+="&artist_name="+Uri.EscapeDataString(MainArtist(artist));
  using(var req=new HttpRequestMessage(HttpMethod.Get,url)){
   req.Headers.TryAddWithoutValidation("User-Agent","NightFlow/0.4.1 (Windows desktop; personal player)");
   using(var response=await client.SendAsync(req,cancel).ConfigureAwait(false)){
    if(response.StatusCode==System.Net.HttpStatusCode.NotFound)return new LyricData();
    response.EnsureSuccessStatusCode();
    var bytes=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    cancel.ThrowIfCancellationRequested();
    var list=new JavaScriptSerializer().Deserialize<Record[]>(Encoding.UTF8.GetString(bytes));
    return Choose(list??new Record[0],clean,artist,duration);
   }
  }
 }
}
internal sealed class LyricPane:Form {
 readonly Player host;
 readonly Font normal=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
 readonly Font focus=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font heading=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel);
 LyricData data=new LyricData();
 int index=-2,scroll;
 double anchor;
 readonly Stopwatch clock=Stopwatch.StartNew();
 long last;
 bool manual;
 Size wanted;
 static readonly string path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NightFlow","lyrics.size");
 int edges;
 Point origin;
 Rectangle before;
 readonly StringFormat format=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter};
 internal LyricPane(Player parent){
  host=parent;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
  AutoScaleMode=AutoScaleMode.None;DoubleBuffered=ResizeRedraw=true;BackColor=Color.FromArgb(17,17,20);
  try{
   var v=System.IO.File.ReadAllText(path).Split(' ');
   wanted=new Size(Math.Max(292,int.Parse(v[0])),Math.Max(160,int.Parse(v[1])));
  }catch{}
  MouseWheel+=(s,e)=>{scroll=Math.Max(0,Math.Min(data.Rows.Count-1,(manual||!data.Synced?scroll:Math.Max(index,0))-Math.Sign(e.Delta)));manual=true;Invalidate();};
  FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;host.ToggleLyrics();}};
 }
 protected override bool ShowWithoutActivation=>true;
 public void Align(){
  var a=Screen.FromControl(host).WorkingArea;
  int w=Math.Min(a.Width,wanted.IsEmpty?Math.Max(346,Math.Min(610,host.Width)):wanted.Width);
  int h=Math.Min(a.Height,wanted.IsEmpty?235:wanted.Height);
  int x=Math.Max(a.Left,Math.Min(a.Right-w,host.Left+(host.Width-w)/2));
  int y=host.Bottom+h+9<=a.Bottom?host.Bottom+9:host.Top-h-9;
  if(y<a.Top){x=host.Right+w+6<=a.Right?host.Right+6:Math.Max(a.Left,host.Left-w-6);y=Math.Max(a.Top,Math.Min(a.Bottom-h,host.Top));}
  SetBounds(x,y,w,h);TopMost=host.TopMost;Invalidate();
 }
 protected override void OnSizeChanged(EventArgs e){
  base.OnSizeChanged(e);
  if(Width<60||Height<60)return;
  using(var shape=Skin.Round(new RectangleF(0,0,Width,Height),21)){var old=Region;Region=new Region(shape);old?.Dispose();}
 }
 int Edge(Point p){
  bool corner=(p.X<19||p.X>Width-19)&&(p.Y<19||p.Y>Height-19);
  int pad=corner?19:7;
  return (p.X<pad?1:p.X>=Width-pad?2:0)|(p.Y<pad?4:p.Y>=Height-pad?8:0);
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  edges=Edge(e.Location);
  if(edges!=0){origin=Cursor.Position;before=Bounds;Capture=true;return;}
  if(e.X>=Width-47&&e.Y<44)host.ToggleLyrics();
  else if(data.Synced&&manual){manual=false;index=-2;Invalidate();}
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(edges==0){
   var d=Edge(e.Location);
   Cursor=d==5||d==10?Cursors.SizeNWSE:d==6||d==9?Cursors.SizeNESW:d==1||d==2?Cursors.SizeWE:d!=0?Cursors.SizeNS:e.Y<44&&(e.X>Width-47||manual)?Cursors.Hand:Cursors.Default;
   return;
  }
  var a=Screen.FromRectangle(before).WorkingArea;
  int dx=Cursor.Position.X-origin.X,dy=Cursor.Position.Y-origin.Y;
  int l=before.Left,r=before.Right,t=before.Top,b=before.Bottom;
  if((edges&1)!=0)l=Math.Max(a.Left,Math.Min(r-292,l+dx));
  if((edges&2)!=0)r=Math.Min(a.Right,Math.Max(l+292,r+dx));
  if((edges&4)!=0)t=Math.Max(a.Top,Math.Min(b-160,t+dy));
  if((edges&8)!=0)b=Math.Min(a.Bottom,Math.Max(t+160,b+dy));
  Bounds=Rectangle.FromLTRB(l,t,r,b);wanted=Size;
 }
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
 protected override void OnMouseCaptureChanged(EventArgs e){
  if(!Capture&&edges!=0){
   edges=0;
   if(!wanted.IsEmpty)try{System.IO.File.WriteAllText(path,wanted.Width+" "+wanted.Height);}catch{}
  }
 }
 public void Set(LyricData next){data=next;index=-2;anchor=scroll=0;manual=false;Invalidate();}
 public void TickAt(double seconds){
  if(!Visible)return;
  long now=clock.ElapsedTicks;
  double dt=Math.Max(0,Math.Min(.1,(now-last)/(double)Stopwatch.Frequency));last=now;
  bool changed=host.skin.Motion;
  if(data.Synced&&!manual){
   var n=data.At(seconds);
   if(index==-2||Math.Abs(n-index)>2)anchor=Math.Max(n,0);
   changed|=n!=index;index=n;
  }
  double dest=manual||!data.Synced?scroll:Math.Max(0,index);
  if(Math.Abs(dest-anchor)>.001){anchor+=(dest-anchor)*(1-Math.Exp(-dt*13));changed=true;}
  else anchor=dest;
  if(changed){Invalidate();Update();}
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;Skin.Prepare(g);
  float time=(float)(host.skin.Time%3600)*1.5f;
  using(var b=new LinearGradientBrush(ClientRectangle,host.skin.Tint,host.skin.Base,66f))g.FillRectangle(b,ClientRectangle);
  if(host.skin.Motion)FlowPaint.Lights(g,Width,Height,time,host.skin.Theme);
  using(var pen=new Pen(Skin.White(75)))using(var shape=Skin.Round(new RectangleF(1,1,Width-2,Height-2),20))g.DrawPath(pen,shape);
  string label=manual&&data.Synced?"К текущей строке":data.Synced?"Текст  ·  Синхронизация":data.Rows.Count==0?"Текст":"Текст  ·  Прокрутка колёсиком";
  Skin.Text(g,label,heading,new RectangleF(19,8,Width-60,27),220);
  Skin.Text(g,"×",focus,new RectangleF(Width-43,6,32,31),225,true);
  if(data.Rows.Count==0){Skin.Text(g,data.Status,normal,new RectangleF(12,40,Width-24,Height-52),223,true);return;}
  g.SetClip(new RectangleF(12,43,Width-24,Height-54));
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAlias;
  bool timed=data.Synced&&!manual;
  float mid=timed?Height*.5f+16:65;
  int start=Math.Max(0,(int)anchor-(int)(mid/44)-1);
  for(int n=start;n<data.Rows.Count;n++){
   float center=(float)(mid+(n-anchor)*44);
   if(center>Height+14)break;
   bool active=timed&&n==index;
   int alpha=active?255:timed?Math.Max(70,220-(int)Math.Abs(center-mid)):220;
   var rect=new RectangleF(21,center-21,Width-42,42);
   if(active&&host.skin.Motion){
    float p=.5f+.31f*(float)Math.Sin(time*1.3);
    var c=host.skin.Theme==3?Color.FromArgb(222,198,255):host.skin.Theme==2?Color.FromArgb(255,215,198):host.skin.Theme==1?Color.FromArgb(190,221,255):Color.FromArgb(208,215,229);
    using(var brush=new LinearGradientBrush(rect,c,Color.White,0f)){
     brush.InterpolationColors=new ColorBlend{Colors=new[]{c,c,Color.White,c,c},Positions=new[]{0f,p-.18f,p,p+.18f,1f}};
     g.DrawString(data.Rows[n].Item2,focus,brush,rect,format);
    }
   }else using(var brush=new SolidBrush(Skin.White(alpha)))g.DrawString(data.Rows[n].Item2,active?focus:normal,brush,rect,format);
  }
 }
 protected override void Dispose(bool disposing){if(disposing){format.Dispose();heading.Dispose();normal.Dispose();focus.Dispose();}base.Dispose(disposing);}
}
