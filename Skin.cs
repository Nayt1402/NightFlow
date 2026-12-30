using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Collections.Generic;

internal class Skin : IDisposable {
 public static Size[] Sizes={new Size(300,454),new Size(322,310),new Size(470,296),new Size(328,136),new Size(480,136)};
 public static string[] Names={"Портрет","Квадрат","Волна","Мини","Лента"};
 public int Style=1,Theme=0;
 public bool Volume,Paused=true,Muted,Motion=true,LyricsOn;

 public Color Tint=>Theme==3?Color.FromArgb(86,47,146):Theme==1?Color.FromArgb(36,38,53):Theme==2?Color.FromArgb(51,42,45):Color.FromArgb(32,32,36);
 public Color Base=>Theme==3?Color.FromArgb(23,10,43):Color.FromArgb(5,5,7);

 public string Title="NightFlow",Artist="Включи музыку или видео",Line="";
 public Bitmap Art;
 public double Now,Total,Level=.65,Time;
 public float[] Peaks=new float[72];
 public float W,H,S;
 public RectangleF Cover,Track,Wave,Caption,Performer;
 public RectangleF[] Buttons=new RectangleF[7];
 public int Hover=-1,Down=-1;
 public float Pointer=-1;
 Bitmap surface;
 Font title,sub,stamp;
 public int Radius=> (int)(Math.Min(Style<3?34:25,H/4)*S);
 public void Layout(int width,int height){
  Drop();
  Size size=Sizes[Style];
  S=Math.Min(width/(float)size.Width,height/(float)size.Height);
  W=width/S; H=height/S;
  float cx=W/2,cy=H/2;
  float d=Style==0?40:Style==2?50:Style==1?39:28;
  float sep=Style==2?81:Style==1?60:Style==0?59:46;
  float y=H-52,center=cx;
  Cover=Track=Wave=Caption=Performer=RectangleF.Empty;
  void Btn(int id,float x,float yy,float dia){Buttons[id]=new RectangleF(x-dia/2,yy-dia/2,dia,dia);}
  Array.Clear(Buttons,0,Buttons.Length);
  Btn(3,W-28,27,34);
  if(Style==0){
   float a=Math.Min(W*.61f,(H-232)*.91f),mid=(H-204)/2+12;
   Cover=new RectangleF(cx-a/2,mid-a/2,a,a);
   Caption=new RectangleF(20,H-192,W-40,31);
   Performer=new RectangleF(20,H-159,W-40,22);
   Track=new RectangleF(27,H-116,W-54,4);
   y=H-55;

  } else if(Style==1){
   float a=Math.Min(88,H*.257f),mid=H*.222f;
   Cover=new RectangleF(23,mid-a/2,a,a);
   Caption=new RectangleF(38+a,mid-22,W-a-78,26);
   Performer=new RectangleF(38+a,mid+4,W-a-65,20);
   Wave=new RectangleF(25,H*.41f,W-50,H*.135f);
   Track=new RectangleF(25,H*.607f,W-50,4);
   y=H*.804f;
  } else if(Style==2){
   float a=Math.Min(86,H*.277f),mid=H*.222f;
   Cover=new RectangleF(32,mid-a/2,a,a);
   Caption=new RectangleF(Cover.Right+18,mid-28,W-Cover.Right-68,31);
   Performer=new RectangleF(Cover.Right+19,mid+4,W-Cover.Right-69,22);
   Wave=new RectangleF(32,H*.405f,W-64,H*.135f);
   Track=new RectangleF(32,H*.602f,W-64,4);
   y=H*.815f;
  } else {
   float a=Math.Min(H-32,W*.287f);
   Cover=new RectangleF(16,cy-a/2,a,a);
   float left=Cover.Right+14,end=W-17;
   Caption=new RectangleF(left,cy-59,end-left-35,23);
   Performer=new RectangleF(left,cy-36,end-left-20,17);
   Track=new RectangleF(left,cy-12,end-left,3);
   y=cy+35;
   center=(left+end)/2;
   if(Style==4){sep=51;d=31;}else{sep=34;d=26;}
  }
  Btn(0,center-sep,y,d);Btn(1,center,y,d+4);Btn(2,center+sep,y,d);
  if(Style<3){
   Btn(4,W-31,H-27,32);
   Btn(6,30,H-27,32);
  }else {Btn(4,W-28,y,28);Btn(6,Cover.Right+24,y,26);}
  title=new Font("Segoe UI",Style==3?16:Style==0||Style==2?21:18,FontStyle.Bold,GraphicsUnit.Pixel);
  sub=new Font("Segoe UI",Style==3?12:Style==0||Style==2?15:13,GraphicsUnit.Pixel);
  stamp=new Font("Segoe UI",12,GraphicsUnit.Pixel);
 }
 public static GraphicsPath Round(RectangleF r,float rad){
  float d=Math.Max(.1f,Math.Min(2*rad,Math.Min(r.Width,r.Height)));
  var p=new GraphicsPath();
  p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 public static void Fill(Graphics g,RectangleF r,float rad,Color c){
  if(r.Width<=0||r.Height<=0)return;
  using(var b=new SolidBrush(c))using(var p=Round(r,rad))g.FillPath(b,p);
 }
 public static void Text(Graphics g,string str,Font f,RectangleF box,int a=255,bool centered=false,bool right=false){
  if(box.Width<2)return;
  using(var b=new SolidBrush(Color.FromArgb(a,255,255,255)))
  using(var format=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,Alignment=right?StringAlignment.Far:centered?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
   g.DrawString(str??"",f,b,box,format);
 }
 public static void Prepare(Graphics g){
  g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
 }
 public static Color White(int a)=>Color.FromArgb(a,255,255,255);
 public static void Radial(Graphics g,RectangleF rect,Color c){
  using(var p=new GraphicsPath()){
   p.AddEllipse(rect);
   using(var b=new PathGradientBrush(p){CenterColor=c,SurroundColors=new[]{Color.FromArgb(0,c)}})g.FillPath(b,p);
  }
 }
 public void Clear(){surface?.Dispose();surface=null;}
 void Drop(){Clear();title?.Dispose();sub?.Dispose();stamp?.Dispose();}
 public void Dispose(){Drop();glow?.Dispose();}
 Bitmap glow;
 void Bake(){
  surface=new Bitmap((int)Math.Round(W*S),(int)Math.Round(H*S),PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(surface)){
   Prepare(g);g.ScaleTransform(S,S);
   var frame=new RectangleF(0,0,W,H);
   var tint=Tint;
   using(var back=new LinearGradientBrush(frame,tint,Base,68f))g.FillRectangle(back,frame);
   if(Art!=null){
    using(var small=new Bitmap(9,9)){
     using(var a=Graphics.FromImage(small)){a.InterpolationMode=InterpolationMode.HighQualityBicubic;a.DrawImage(Art,0,0,9,9);}
     using(var ia=new ImageAttributes()){
      ia.SetWrapMode(WrapMode.TileFlipXY);
      ia.SetColorMatrix(new ColorMatrix{Matrix33=Theme==0?.106f:.185f});
      g.InterpolationMode=InterpolationMode.HighQualityBicubic;
      g.DrawImage(small,new Rectangle(0,0,(int)W+1,(int)H+1),0,0,9,9,GraphicsUnit.Pixel,ia);
     }
    }
   }
   Radial(g,new RectangleF(-W*.49f,-H*.69f,W*1.35f,H*1.14f),White(46));
   Radial(g,new RectangleF(W*.47f,H*.5f,W*.96f,H*.92f),White(21));
   using(var path=new GraphicsPath()){
    path.AddBezier(-5,H*.33f,W*.21f,-H*.1f,W*.51f,H*.44f,W+5,-1);
    path.AddLine(W+5,-5,-5,-5);path.CloseFigure();
    using(var b=new LinearGradientBrush(new RectangleF(0,0,W,H*.45f),White(19),White(0),90f))g.FillPath(b,path);
   }
   var c=Cover;float r=Math.Min(20,c.Width*.2f);
   using(var path=Round(c,r)){
    Fill(g,c,r,White(23));
    if(Art!=null){
     var state=g.Save();g.SetClip(path);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(Art,c);g.Restore(state);
    }else{
     float u=c.Width/100f;
     using(var pen=new Pen(White(210),4*u){StartCap=LineCap.Round,EndCap=LineCap.Round}){
      g.DrawLine(pen,c.X+53*u,c.Y+28*u,c.X+53*u,c.Y+63*u);
      g.DrawBezier(pen,c.X+53*u,c.Y+28*u,c.X+60*u,c.Y+36*u,c.X+72*u,c.Y+37*u,c.X+68*u,c.Y+49*u);
     }
     g.FillEllipse(Brushes.Gainsboro,c.X+34*u,c.Y+56*u,21*u,15*u);
    }

   }
   {
    Text(g,Title,title,Caption,252,Style==0);
    Text(g,Line.Length>0?Line:Artist,sub,Performer,213,Style==0);
   }
   if(Style==2&&Line.Length>0) Text(g,Line,sub,new RectangleF(34,H*.377f,W-68,22),220,true);
   var outline=new RectangleF(.95f,.95f,W-1.9f,H-1.9f);
   using(var path=Round(outline,Radius/S-1))
   using(var border=new LinearGradientBrush(frame,White(190),White(48),57f)){
    border.InterpolationColors=new ColorBlend{Positions=new float[]{0,.25f,.54f,.85f,1},Colors=new[]{White(215),White(60),White(29),White(94),White(177)}};
    using(var pen=new Pen(border,1.3f))g.DrawPath(pen,path);
   }
  }
  if(glow==null){
   glow=new Bitmap(210,140,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(glow))Radial(g,new RectangleF(0,0,210,140),White(68));
  }
 }
 public int Hit(PointF p){

  for(int i=0;i<Buttons.Length;i++)if(!Buttons[i].IsEmpty&&RectangleF.Inflate(Buttons[i],2,2).Contains(p))return i;
  if(RectangleF.Inflate(Track,4,10).Contains(p))return 7;
  if(Cover.Contains(p)||Caption.Contains(p)||Performer.Contains(p))return 8;
  return -1;
 }
 static string Stamp(double seconds)=>((int)seconds/60)+":"+((int)seconds%60).ToString("00");
 public void Draw(Graphics g){
  if(surface==null)Bake();
  g.DrawImageUnscaled(surface,0,0);
  Prepare(g);g.ScaleTransform(S,S);
  float t=(float)(Time%3600)*1.5f;
  if(Motion){
   float a=(float)(.5+.49*Math.Sin(t*1.02));
   if(Pointer>=0)a=Math.Min(1,Pointer)*.45f+a*.55f;
   g.DrawImage(glow,new RectangleF(W*(a-.41f),-H*.38f,W*.82f,H*.82f));
   g.DrawImage(glow,new RectangleF(W*(.56f-a),H*.66f,W*.88f,H*.68f));
   using(var p=Round(new RectangleF(1,1,W-2,H-2),Radius/S-1))
   using(var b=new LinearGradientBrush(new RectangleF(-W*.3f,0,W*1.6f,H),White(0),White(0),18f)){
    float q=.21f+a*.58f;
    b.InterpolationColors=new ColorBlend{Colors=new[]{White(0),White(0),White(220),White(0),White(0)},Positions=new[]{0,q-.15f,q,q+.15f,1}};
    using(var pen=new Pen(b,1.8f))g.DrawPath(pen,p);
   }
   // Moving highlights on the meniscus and the two edges of the glass.
   FlowPaint.Lights(g,W,H,t,Theme);
   float phase=(float)Math.Sin(t*1.35),bend=(float)Math.Cos(t*.91);
   using(var ribbon=new GraphicsPath()){
    ribbon.AddBezier(-2,H*(.21f+.12f*bend),W*.31f,-H*(.12f+.2f*phase),W*.67f,H*(.12f+.19f*phase),W+3,H*(.05f+.09f*phase));
    ribbon.AddLine(W+3,-2,-2,-2);ribbon.CloseFigure();
    using(var reflection=new LinearGradientBrush(new RectangleF(0,0,W,H),White(0),White(0),12f)){
     reflection.InterpolationColors=new ColorBlend{Positions=new float[]{0,.12f+a*.46f,.28f+a*.46f,.51f+a*.46f,1},Colors=new[]{White(0),White(4),White(51),White(5),White(0)}};
     g.FillPath(reflection,ribbon);
     using(var hairline=new Pen(reflection,.85f))g.DrawPath(hairline,ribbon);
    }
   }
  }
  if(!Wave.IsEmpty){
   int n=Style==1?44:65;
   float gap=Wave.Width/n;
   var yy=Wave.Y+Wave.Height/2;
   if(Style==2&&Line.Length>0)yy+=9;
   using(var pen=new Pen(White(226),Math.Min(3.4f,gap*.56f)){StartCap=LineCap.Round,EndCap=LineCap.Round}){
    for(int i=0;i<n;i++){
     float amp=Peaks[(int)Math.Round((double)i*(Peaks.Length-1)/(n-1))];
     float half=1+Math.Min(1,amp)*(Wave.Height*.43f)*(Style==2&&Line.Length>0?.52f:1);
     float x=Wave.X+(i+.5f)*gap;
     g.DrawLine(pen,x,yy-half,x,yy+half);
    }
   }
  }
  double f=Total>0?Now/Total:0;
  float available=Track.Width;
  var track=new RectangleF(Track.X,Track.Y,available,Track.Height);
  float part=(float)Math.Max(0,Math.Min(1,f))*track.Width;
  Fill(g,track,3,White(62));
  if(part>0)Fill(g,new RectangleF(track.X,track.Y,part,track.Height),3,White(240));
  if(Hover==7||Down==7)g.FillEllipse(Brushes.White,track.X+part-4,track.Y+track.Height/2-4,8,8);
  float ty=track.Bottom+(Style>=3?1:4);
  Text(g,Stamp(Now),stamp,new RectangleF(track.X,ty,Math.Max(available,48),17),222);
  Text(g,Total>0?Stamp(Total):"—:—",stamp,new RectangleF(track.Right-72,ty,72,17),222,false,true);
  for(int i=0;i<Buttons.Length;i++)if(!Buttons[i].IsEmpty)DrawButton(g,i);
 }
 void DrawButton(Graphics g,int id){
  var box=Buttons[id];float x=box.X+box.Width/2,y=box.Y+box.Height/2;
  bool hot=Hover==id||Down==id||id==4&&Volume||id==6&&LyricsOn;
  if(id<3||hot){
   using(var b=new LinearGradientBrush(box,White(hot?88:id==1?56:33),White(hot?37:11),83f))
    g.FillEllipse(b,box);
   using(var p=new Pen(White(hot?181:95),1f))g.DrawEllipse(p,box);
  }
  float k=box.Width/40*(Down==id?.87f:1);
  void Triangle(float a,float b,float w,float h){g.FillPolygon(Brushes.White,new PointF[]{new PointF(a,b-h),new PointF(a+w,b),new PointF(a,b+h)});}
  using(var p=new Pen(White(242),1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
   switch(id){
    case 0:case 2:
     float z=id==0?-k:k;Triangle(x-7*z,y,11*z,7*k);
     p.Width=2.4f*k;g.DrawLine(p,x+7*z,y-6*k,x+7*z,y+6*k);break;
    case 1:
     if(Paused)Triangle(x-5*k,y,14*k,8*k);
     else foreach(int s in new[]{-1,1})Fill(g,new RectangleF(x+s*4*k-1.7f*k,y-7*k,3.4f*k,14*k),1,Color.White);
     break;
    case 3:foreach(int j in new[]{-1,0,1})g.FillEllipse(Brushes.White,x+6*j-1.7f,y-1.7f,3.4f,3.4f);break;
    case 4:
     using(var path=new GraphicsPath()){
      path.AddLines(new PointF[]{new PointF(x-9,y-3),new PointF(x-6,y-3),new PointF(x-1,y-7),new PointF(x-1,y+7),new PointF(x-6,y+3),new PointF(x-9,y+3)});
      path.CloseFigure();g.FillPath(Brushes.White,path);
     }
     p.Width=1.8f;
     if(Muted||Level<=.001){g.DrawLine(p,x+3,y-2.6f,x+8,y+2.6f);g.DrawLine(p,x+3,y+2.6f,x+8,y-2.6f);}
     else {g.DrawArc(p,x-5,y-5,10,10,-40,80);if(Level>.4)g.DrawArc(p,x-8.5f,y-8.5f,17,17,-43,86);}break;
    case 5:for(int j=0;j<3;j++)g.DrawLine(p,x-7,y+j*4-4,x+7,y+j*4-4);break;
    case 6:
     p.Width=1.8f;
     g.DrawLine(p,x-8,y-5,x,y-5);g.DrawLine(p,x-4,y-5,x-4,y+5);
     for(int j=-1;j<2;j++)g.DrawLine(p,x+2,y+j*4,x+(j==1?6:9),y+j*4);break;
   }
  }
 }
}
