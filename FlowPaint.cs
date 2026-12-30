using System;
using System.Drawing;
using System.Drawing.Drawing2D;
static class FlowPaint {
 public static void Lights(Graphics g,float w,float h,float t,int theme){
  var color=theme==3?Color.FromArgb(215,138,255):theme==1?Color.FromArgb(171,201,255):theme==2?Color.FromArgb(255,190,154):Color.FromArgb(220,225,249);
  float q=.5f+.31f*(float)Math.Sin(t*1.3);
  using(var b=new LinearGradientBrush(new RectangleF(-.24f*w,0,w*1.48f,h),Color.Transparent,color,28)){
   b.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(0,color),Color.FromArgb(1,color),Color.FromArgb(theme==3?60:34,color),Color.FromArgb(3,color),Color.FromArgb(0,color)},Positions=new[]{0f,q-.16f,q,q+.16f,1f}};
   g.FillRectangle(b,0,0,w,h);
  }
  float k=(float)Math.Sin(t*1.15),m=(float)Math.Cos(t*.85);
  using(var p=new GraphicsPath()){
   p.AddBezier(-2,h*(.78f-.13f*m),w*.32f,h*(1.15f+k*.32f),w*.66f,h*(.38f+.21f*m),w+2,h*(.69f+.18f*k));
   p.AddLine(w+2,h+2,-2,h+2);p.CloseFigure();
   using(var b=new LinearGradientBrush(new RectangleF(0,0,w,h),Color.FromArgb(0,color),Color.FromArgb(32,color),125)){
    g.FillPath(b,p);using(var pen=new Pen(b,1.3f))g.DrawPath(pen,p);
   }
  }
 }
}
