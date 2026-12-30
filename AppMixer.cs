using System;
using System.Runtime.InteropServices;
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {void Enum(int a,int b,out IntPtr c);void Default(int flow,int role,out Device dev);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {void Activate(ref Guid iid,uint ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);}
[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Meter {void GetPeakValue(out float v);}
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionManager {
 void Control(ref Guid id,uint flags,out IntPtr control);
 void Simple(ref Guid id,uint flags,out IntPtr volume);
 void Enumerate(out Sessions sessions);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Sessions {void Count(out int count);void At(int i,[MarshalAs(UnmanagedType.IUnknown)]out object session);}
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionInfo {
 void State(out int state);
 void Display([MarshalAs(UnmanagedType.LPWStr)]out string name);
 void SetDisplay(IntPtr name,IntPtr ctx);void Path(out IntPtr path);void SetPath(IntPtr path,IntPtr ctx);
 void Group(out Guid id);void SetGroup(IntPtr group,IntPtr ctx);
 void Register(IntPtr cb);void Unregister(IntPtr cb);
 void Identifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void Instance(out IntPtr id);
 void Pid(out uint pid);
}
[ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionVolume{
 void SetMasterVolume(float value,ref Guid context);
 void GetMasterVolume(out float value);
 void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
 void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
}
sealed class Audio:ILevel {
 public double Read()=>Muted()?0:Value();
 public void Set(double f)=>Set((float)Math.Max(0,Math.Min(1,f)));
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetApplicationUserModelId(IntPtr process,ref uint length,System.Text.StringBuilder id);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static string AppId(uint pid){
  var h=OpenProcess(0x1000,false,pid);
  if(h==IntPtr.Zero)return "";
  try{uint size=512;var s=new System.Text.StringBuilder(512);return GetApplicationUserModelId(h,ref size,s)==0?s.ToString():"";}finally{CloseHandle(h);}
 }
 readonly System.Collections.Generic.List<SessionVolume> volumes=new System.Collections.Generic.List<SessionVolume>();

 Guid id=Guid.Empty;
 internal bool Available=>volumes.Count!=0;
 internal string Source;
 public Audio(string source){
  Source=source;
  var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
  devices.Default(0,1,out var device);
  if(string.IsNullOrEmpty(source))return;
  var iid=typeof(SessionManager).GUID;
  device.Activate(ref iid,23,IntPtr.Zero,out var o);
  ((SessionManager)o).Enumerate(out var sessions);
  sessions.Count(out int count);
  int best=0;
  for(int i=0;i<count;i++){
   try{
    sessions.At(i,out var obj);
    var info=(SessionInfo)obj;
    info.State(out int state);info.Pid(out uint pid);
    if(pid==0||state==2)continue;
    string exe;
    using(var proc=System.Diagnostics.Process.GetProcessById((int)pid))exe=proc.ProcessName;
    info.Identifier(out var sid);info.Display(out var label);
    int score=MatchApp.Score(source,exe,AppId(pid),sid??"",label);
    if(score==0||score<best)continue;
    var volume=(SessionVolume)obj;
    if(score>best){best=score;volumes.Clear();}
    volumes.Add(volume);

   }catch{}
  }
 }

 public float Value(){volumes[0].GetMasterVolume(out float v);return v;}
 public bool Muted(){volumes[0].GetMute(out bool m);return m;}
 public void Set(float v){foreach(var volume in volumes){volume.SetMasterVolume(v,ref id);if(v>0)volume.SetMute(false,ref id);}}
}
