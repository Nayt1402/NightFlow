using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.ComponentModel;

// A persistent premultiplied DIB. Only edge pixels need coverage adjustment.
internal sealed class Layer:IDisposable {
 [StructLayout(LayoutKind.Sequential)]struct BI{
  public int Size,Width,Height;public ushort Planes,Bits;public uint Compression,ImageSize;public int X,Y;public uint Used,Important;
 }
 [StructLayout(LayoutKind.Sequential,Pack=1)]struct Blend{public byte Op,Flags,Alpha,Format;}
 [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr window,IntPtr dc,IntPtr dest,ref Size size,IntPtr source,ref Point point,uint key,ref Blend blend,uint flags);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref BI info,uint usage,out IntPtr bits,IntPtr section,uint offset);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 IntPtr dc,dib,old,bits;
 Bitmap image;
 Graphics g;
 Size size;
 struct Edge{public int index,alpha;}
 readonly List<Edge> edges=new List<Edge>();
 public Layer(Size size,int radius){
  this.size=size;
  dc=CreateCompatibleDC(IntPtr.Zero);
  var bi=new BI{Size=40,Width=size.Width,Height=-size.Height,Planes=1,Bits=32};
  dib=CreateDIBSection(dc,ref bi,0,out bits,IntPtr.Zero,0);
  if(dib==IntPtr.Zero||dc==IntPtr.Zero){Dispose();throw new Win32Exception();}
  old=SelectObject(dc,dib);
  image=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,bits);
  g=Graphics.FromImage(image);
  for(int y=0;y<radius;y++)for(int x=0;x<radius;x++){
   double dx=radius-x-.5,dy=radius-y-.5;
   int a=Coverage(radius,dx,dy);
   if(a==255)continue;
   int bottom=size.Height-1-y,right=size.Width-1-x;
   foreach(int offset in new[]{y*size.Width+x,y*size.Width+right,bottom*size.Width+x,bottom*size.Width+right})edges.Add(new Edge{index=offset,alpha=a});
  }
 }
 internal static int Coverage(int radius,double x,double y)=>Math.Max(0,Math.Min(255,(int)Math.Round((radius+.5-Math.Sqrt(x*x+y*y))*255)));
 public unsafe void Present(IntPtr handle,Skin skin){
  g.ResetTransform();g.ResetClip();skin.Draw(g);g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
  byte* pixels=(byte*)bits.ToPointer();
  foreach(var e in edges){
   var p=pixels+4*e.index;int a=e.alpha;
   if(a==0){*(int*)p=0;continue;}
   p[0]=(byte)((p[0]*a+127)/255);p[1]=(byte)((p[1]*a+127)/255);p[2]=(byte)((p[2]*a+127)/255);p[3]=(byte)a;
  }
  var point=Point.Empty;var blend=new Blend{Alpha=247,Format=1};
  if(!UpdateLayeredWindow(handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref point,0,ref blend,2))throw new Win32Exception();
 }
 public void Dispose(){g?.Dispose();image?.Dispose();if(old!=IntPtr.Zero)SelectObject(dc,old);if(dib!=IntPtr.Zero)DeleteObject(dib);if(dc!=IntPtr.Zero)DeleteDC(dc);}
}
