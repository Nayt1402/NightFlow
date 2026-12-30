using System;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using NAudio.Wave;
using NAudio.Dsp;
using NAudio.CoreAudioApi;

static class Dependencies {
 static readonly Lazy<Assembly> core=new Lazy<Assembly>(()=>Read("NAudio.Core"));
 static readonly Lazy<Assembly> wasapi=new Lazy<Assembly>(()=>Read("NAudio.Wasapi"));
 public static Assembly Load(object sender,ResolveEventArgs args){
  string id=new AssemblyName(args.Name).Name;
  return id=="NAudio.Core"?core.Value:id=="NAudio.Wasapi"?wasapi.Value:null;
 }
 static Assembly Read(string id){
  using(var s=typeof(Dependencies).Assembly.GetManifestResourceStream(id+".dll")){
   if(s==null)return null;
   using(var b=new MemoryStream()){s.CopyTo(b);return Assembly.Load(b.ToArray());}
  }
 }
}
sealed class Spectrum {
 const int Count=1024;
 readonly Complex[] fft=new Complex[Count];
 readonly float[] smooth=new float[72],energy=new float[72],window=new float[Count];
 float crest=.02f;
 public Spectrum(){for(int i=0;i<Count;i++)window[i]=(float)(.5-.5*Math.Cos(2*Math.PI*i/(Count-1)));}
 public void Analyze(byte[] data,int length,int channels,int bytes,int rate){
  int step=channels*bytes;
  int samples=length/step;
  if(samples==0)return;
  int first=Math.Max(0,samples-Count);
  for(int i=0;i<Count;i++){
   float v=0;
   if(i+first<samples){
    int ix=(i+first)*step;
    float left=bytes==4?BitConverter.ToSingle(data,ix):BitConverter.ToInt16(data,ix)/32768f;
    float right=channels<2?left:bytes==4?BitConverter.ToSingle(data,ix+bytes):BitConverter.ToInt16(data,ix+bytes)/32768f;
    v=.55f*left+.45f*right;
   }
   fft[i].X=window[i]*v;fft[i].Y=0;
  }
  FastFourierTransform.FFT(true,10,fft);
  float peak=0;
  for(int col=0;col<72;col++){
   double lo=(Math.Pow(1+Math.Min(rate*.45,15000)/280d,col/72d)-1)*280*Count/rate;
   double hi=(Math.Pow(1+Math.Min(rate*.45,15000)/280d,(col+1)/72d)-1)*280*Count/rate;
   float sum=0;
   int l=Math.Max(1,(int)lo),r=Math.Min(511,Math.Max(l+1,(int)Math.Ceiling(hi)));
   for(int k=l;k<r;k++)sum+=fft[k].X*fft[k].X+fft[k].Y*fft[k].Y;
   float power=(float)(Math.Sqrt(sum/(r-l))*(1+.063*col));
   smooth[col]=power;peak=Math.Max(peak,power);
  }
  crest=Math.Max(.0005f,Math.Max(peak,crest*.942f));
  for(int i=0;i<72;i++){
   float value=(float)Math.Min(1,Math.Log(1+Math.Max(0,smooth[i]-.000006f)*26/crest)/Math.Log(24));
   Volatile.Write(ref energy[i],value);
  }
 }
 public void Step(float[] bars,double dt,bool live){
  for(int i=0;i<bars.Length;i++){
   float d=live?Volatile.Read(ref energy[i]):0;
   bars[i]+=(d-bars[i])*(float)(1-Math.Exp(-dt*(d>bars[i]?38:12)));
  }
 }
}
sealed class LiveCapture:WasapiCapture {
 public LiveCapture():base(WasapiLoopbackCapture.GetDefaultLoopbackCaptureDevice(),true,32){}
 protected override AudioClientStreamFlags GetAudioClientStreamFlags()=>base.GetAudioClientStreamFlags()|AudioClientStreamFlags.Loopback;
}
sealed class Visualizer:IDisposable {
 readonly Spectrum bands=new Spectrum();
 WasapiCapture capture;
 volatile bool starting,desired,disposed;
 long last,attempt;
 static long Now=>(long)(Stopwatch.GetTimestamp()*(1000d/Stopwatch.Frequency));
 public void Enable(bool value){
  desired=value;
  if(starting||disposed)return;
  bool stale=capture!=null&&Now-Interlocked.Read(ref last)>6500;
  if((value&&capture!=null&&!stale)||(!value&&capture==null)||value&&Now-attempt<3000)return;
  starting=true;attempt=value?Now:0;
  Task.Run(()=>{
   try{
    Close();
    if(desired&&!disposed){
     WasapiCapture c;
     try{c=new LiveCapture();c.DataAvailable+=Data;capture=c;c.StartRecording();}
     catch{Close();c=new WasapiLoopbackCapture();c.DataAvailable+=Data;capture=c;c.StartRecording();}
     Interlocked.Exchange(ref last,Now);
    }
   }catch(Exception e){Start.Log(e);Close();}
   finally{starting=false;if(disposed||!desired)Close();}
  });
 }
 void Data(object sender,WaveInEventArgs e){
  var c=capture;
  if(!desired||disposed||c==null||sender!=c||e.BytesRecorded==0)return;
  var f=c.WaveFormat;
  if(f is WaveFormatExtensible ext)f=ext.ToStandardWaveFormat();
  if((f.BitsPerSample==32&&f.Encoding==WaveFormatEncoding.IeeeFloat)||(f.BitsPerSample==16&&f.Encoding==WaveFormatEncoding.Pcm)){
   bands.Analyze(e.Buffer,e.BytesRecorded,f.Channels,f.BitsPerSample/8,f.SampleRate);
   Interlocked.Exchange(ref last,Now);
  }
 }
 public void Animate(float[] values,double dt){bands.Step(values,dt,desired&&Now-Interlocked.Read(ref last)<270);}
 void Close(){
  var c=Interlocked.Exchange(ref capture,null);
  if(c==null)return;
  c.DataAvailable-=Data;
  try{c.StopRecording();}catch{}try{c.Dispose();}catch{}
 }
 public void Dispose(){desired=false;disposed=true;if(!starting)Close();}
}
