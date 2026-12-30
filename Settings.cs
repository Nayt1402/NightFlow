using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed class Settings:Form {
 readonly Player host;
 Skin skin=>host.skin;
 readonly List<Tuple<RectangleF,Action>> actions=new List<Tuple<RectangleF,Action>>();
 readonly Font h1=new Font("Segoe UI",21,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Font normal=new Font("Segoe UI",15,GraphicsUnit.Pixel);
 readonly Font small=new Font("Segoe UI",13,GraphicsUnit.Pixel);
 readonly Font bold=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
 readonly Bitmap[] samples=new Bitmap[5];
 const int W=404,H=394;
 float scale=1;
 int hover=-1;

 internal Settings(Player parent){
  host=parent;Text="NightFlow";ShowInTaskbar=false;TopMost=true;
  AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  BackColor=Color.FromArgb(17,17,20);DoubleBuffered=true;
  Deactivate+=(s,e)=>{Hide();};
  for(int i=0;i<5;i++){
   var sz=Skin.Sizes[i];samples[i]=new Bitmap(sz.Width,sz.Height);
   using(var g=Graphics.FromImage(samples[i]))using(var sample=new Skin{Style=i,Title="Night",Artist="Flow",Now=35,Total=65}){
    var r=new Random(59);
    for(int j=0;j<72;j++)sample.Peaks[j]=(float)r.NextDouble();
    sample.Layout(sz.Width,sz.Height);sample.Draw(g);
   }
  }
 }
 public void Open(Point anchor){
  var area=Screen.FromPoint(anchor).WorkingArea;
  using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=Math.Min(g.DpiX/96f,(area.Height-18f)/H);
  Size=new Size((int)(W*scale),(int)(H*scale));
  using(var shape=Skin.Round(new RectangleF(0,0,Width,Height),24*scale)){var old=Region;Region=new Region(shape);old?.Dispose();}
  int x=anchor.X+8,y=anchor.Y-24;
  if(x+Width>area.Right-5)x=anchor.X-Width-8;
  Location=new Point(Math.Max(area.Left+5,x),Math.Max(area.Top+5,Math.Min(area.Bottom-Height-6,y)));
  hover=-1;Show();Activate();Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.ScaleTransform(scale,scale);Skin.Prepare(g);actions.Clear();
  using(var b=new LinearGradientBrush(new RectangleF(0,0,W,H),skin.Tint,skin.Base,80))g.FillRectangle(b,0,0,W,H);
  Skin.Radial(g,new RectangleF(-160,-174,490,273),Skin.White(35));
  using(var border=Skin.Round(new RectangleF(.8f,.8f,W-1.6f,H-1.6f),23))using(var p=new Pen(Skin.White(94),1.2f))g.DrawPath(p,border);
  void Label(string str,Font f,float x,float y,float w,float h,int a=245,bool center=false){Skin.Text(g,str,f,new RectangleF(x,y,w,h),a,center);}
  bool Hot(RectangleF r,Action action){actions.Add(Tuple.Create(r,action));return hover==actions.Count-1;}
  void Chip(float x,float y,float w,string text,bool on,Action a){
   var r=new RectangleF(x,y,w,34);bool hot=Hot(r,a);
   Skin.Fill(g,r,11,Skin.White(on?56:hot?35:15));if(on)using(var path=Skin.Round(r,11))using(var pen=new Pen(Skin.White(118)))g.DrawPath(pen,path);
   Label(text,small,x,y,w,34,on||hot?255:219,true);
  }
  void Switch(float x,float y,float w,string text,bool on,Action click){
   var r=new RectangleF(x,y,w,35);bool hot=Hot(r,click);
   if(hot)Skin.Fill(g,r,8,Skin.White(13));
   Label(text,normal,x+3,y,w-40,35);
   Skin.Fill(g,new RectangleF(x+w-37,y+9,33,18),9,Skin.White(on?220:43));
   Skin.Fill(g,new RectangleF(x+w-(on?20:34),y+12,12,12),6,on?Color.FromArgb(19,19,21):Skin.White(216));
  }
  void Rule(float y){using(var p=new Pen(Skin.White(35)))g.DrawLine(p,21,y,W-21,y);}
  Label("NightFlow",h1,19,12,144,31);
  Label("0.4.1",small,145,17,68,24,186);
  if(Hot(new RectangleF(345,10,42,33),Hide))Skin.Fill(g,new RectangleF(351,12,30,30),12,Skin.White(36));
  Label("×",h1,345,9,42,33,226,true);
  Label("Вид плеера",bold,20,50,210,22);
  for(int i=0;i<5;i++){
   int id=i;float x=20+74*i;
   var r=new RectangleF(x,78,68,69);
   bool hot=Hot(r,()=>host.SetLayout(id)),on=skin.Style==id;
   Skin.Fill(g,r,12,Skin.White(on?49:hot?32:14));
   using(var path=Skin.Round(r,12))using(var pen=new Pen(Skin.White(on?185:34),on?1.3f:1))g.DrawPath(pen,path);
   var sample=samples[i];float f=Math.Min(49f/sample.Width,52f/sample.Height);
   float w=sample.Width*f,h=sample.Height*f;
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.DrawImage(sample,x+34-w/2,112-h/2,w,h);
   Label(Skin.Names[i],small,x,149,68,24,on?255:215,true);
  }
  for(int i=0;i<4;i++){
   int j=i;float x=20+92*i;
   var r=new RectangleF(x,184,87,36);
   bool on=skin.Theme==i,hot=Hot(r,()=>{skin.Theme=j;host.Redraw();});
   Skin.Fill(g,r,12,new[]{Color.FromArgb(12,12,15),Color.FromArgb(44,48,62),Color.FromArgb(67,51,54),Color.FromArgb(98,58,161)}[i]);
   using(var outline=Skin.Round(r,12))using(var pen=new Pen(Skin.White(on?225:hot?148:59),on?1.6f:1f))g.DrawPath(pen,outline);
   Label(new[]{"Чёрный","Графит","Дым","Фиолет"}[i],small,x,184,87,36,on?255:223,true);
  }
  Rule(235);
  Switch(18,244,175,"Поверх окон",host.TopMost,()=>{host.TopMost=!host.TopMost;host.RefreshPanels();host.Save();});
  Switch(211,244,176,"Фиксировать",host.Locked,()=>{host.Locked=!host.Locked;host.Save();});
  Switch(18,282,175,"Автозапуск",host.Startup,()=>host.Startup=!host.Startup);
  Switch(211,282,176,"Переливы",skin.Motion,()=>{skin.Motion=!skin.Motion;host.Redraw();});
  Rule(326);
  Chip(21,341,W-42,host.Visible?"Скрыть в трей":"Показать плеер",false,()=>{Hide();if(host.Visible)host.HidePlayer();else host.Bring();});
 }
 int Hit(Point pt)=>actions.FindIndex(a=>a.Item1.Contains(pt.X/scale,pt.Y/scale));
 protected override void OnMouseMove(MouseEventArgs e){
  int i=Hit(e.Location);if(i==hover)return;hover=i;Cursor=i<0?Cursors.Default:Cursors.Hand;Invalidate();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  int i=Hit(e.Location);if(i<0)return;
  actions[i].Item2();if(!IsDisposed)Invalidate();
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){if(key==Keys.Escape){Hide();return true;}return base.ProcessCmdKey(ref m,key);}
 protected override void Dispose(bool disposing){if(disposing){foreach(var image in samples)image?.Dispose();h1.Dispose();bold.Dispose();normal.Dispose();small.Dispose();}base.Dispose(disposing);}
}
