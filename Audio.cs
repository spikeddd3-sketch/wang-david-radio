using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

[ComVisible(true),Guid("41D949AB-9862-444A-80F6-C261334DA5EB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ICompletion { [PreserveSig] int ActivateCompleted(IntPtr op); }
[ComVisible(true),Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAgile {}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class Completion : ICompletion, IAgile {
 public ManualResetEvent Done=new ManualResetEvent(false);
 public int Error; public IntPtr Client;
 public int ActivateCompleted(IntPtr op) {
  try { int hr=Audio.F<Audio.Result>(op,3)(op,out Error,out Client); if(hr<0)Error=hr; }
  catch(Exception ex){Error=ex.HResult;} finally {Done.Set();} return 0;
 }
}
public sealed class Audio : IDisposable {
 public const int Rate=44100;
 public static T F<T>(IntPtr obj,int slot) where T:class {return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),typeof(T)) as T;}
 public delegate int Result(IntPtr p,out int hr,out IntPtr client);
 delegate int GetDevice(IntPtr p,int flow,int role,out IntPtr device);
 delegate int Activate(IntPtr p,ref Guid id,int context,IntPtr parameters,out IntPtr client);
 delegate int Init(IntPtr p,int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
 delegate int Service(IntPtr p,ref Guid id,out IntPtr cap);
 delegate int Simple(IntPtr p);
 delegate int Packet(IntPtr p,out uint n);
 delegate int Buffer(IntPtr p,out IntPtr data,out uint frames,out uint flags,out ulong pos,out ulong qpc);
 delegate int ReleaseBuffer(IntPtr p,uint frames);
 [DllImport("Mmdevapi.dll",CharSet=CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string path,ref Guid id,IntPtr parameters,ICompletion completion,out IntPtr op);
 static Guid clientId=new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),captureId=new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
 static void Check(int hr){Marshal.ThrowExceptionForHR(hr);}
 IntPtr client,cap; FileStream output; public volatile float Peak; long lastSignal;
 public float Meter {get{return Stopwatch.GetTimestamp()-lastSignal>Stopwatch.Frequency/4?0:Peak;}}
 public Audio(int pid,string path) {
  try{
   if(pid!=0){
    var cb=new Completion(); IntPtr blob=Marshal.AllocCoTaskMem(12),prop=Marshal.AllocCoTaskMem(24),op=IntPtr.Zero;
    try{
     for(int i=0;i<24;i++)Marshal.WriteByte(prop,i,0);
     Marshal.WriteInt32(blob,1);Marshal.WriteInt32(blob,4,pid);Marshal.WriteInt32(blob,8,0);
     Marshal.WriteInt16(prop,65);Marshal.WriteInt32(prop,8,12);Marshal.WriteIntPtr(prop,16,blob);
     Check(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref clientId,prop,cb,out op));
     if(!cb.Done.WaitOne(15000))throw new TimeoutException("等待通话应用音频设备超时。");
     Check(cb.Error);client=cb.Client;
    }finally{if(op!=IntPtr.Zero)Marshal.Release(op);Marshal.FreeCoTaskMem(blob);Marshal.FreeCoTaskMem(prop);}
   }else{
    object enumerator=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
    Guid iid=new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");IntPtr unk=Marshal.GetIUnknownForObject(enumerator),en=IntPtr.Zero,dev=IntPtr.Zero;
    try{Check(Marshal.QueryInterface(unk,ref iid,out en));Check(F<GetDevice>(en,4)(en,1,2,out dev));Check(F<Activate>(dev,3)(dev,ref clientId,23,IntPtr.Zero,out client));}
    finally{if(dev!=IntPtr.Zero)Marshal.Release(dev);if(en!=IntPtr.Zero)Marshal.Release(en);Marshal.Release(unk);Marshal.ReleaseComObject(enumerator);}
   }
   IntPtr fmt=Marshal.AllocCoTaskMem(18);
   try{Marshal.WriteInt16(fmt,1);Marshal.WriteInt16(fmt,2,2);Marshal.WriteInt32(fmt,4,Rate);Marshal.WriteInt32(fmt,8,Rate*4);Marshal.WriteInt16(fmt,12,4);Marshal.WriteInt16(fmt,14,16);Marshal.WriteInt16(fmt,16,0);
    Check(F<Init>(client,3)(client,0,0x80000000u|(pid==0?0u:0x20000u),200000,0,fmt,IntPtr.Zero));}
   finally{Marshal.FreeCoTaskMem(fmt);}
   Check(F<Service>(client,14)(client,ref captureId,out cap));output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
  }catch{Dispose();throw;}
 }
 public void Start(){Check(F<Simple>(client,10)(client));}
 public void Drain(long origin){
  uint n;while(true){Check(F<Packet>(cap,5)(cap,out n));if(n==0)return;
   uint frames,flags;ulong pos,qpc;IntPtr data;Check(F<Buffer>(cap,3)(cap,out data,out frames,out flags,out pos,out qpc));
   try{
    byte[] bytes=new byte[frames*4];if((flags&2)==0)Marshal.Copy(data,bytes,0,bytes.Length);
    long frame=(long)Math.Round(((double)qpc-origin)*Rate/10000000.0);
    if((flags&4)!=0||frame<0||frame>(Clock()-origin)*Rate/10000000+Rate)frame=Math.Max(0,(Clock()-origin)*Rate/10000000-frames);
    long offset=frame*2;if(Math.Abs(output.Position-offset)>Rate*2/100)output.Position=offset;
    byte[] mono=new byte[frames*2];int peak=0;
    for(int i=0;i<frames;i++){int sample=(BitConverter.ToInt16(bytes,i*4)+BitConverter.ToInt16(bytes,i*4+2))/2;peak=Math.Max(peak,Math.Abs(sample));mono[i*2]=(byte)sample;mono[i*2+1]=(byte)(sample>>8);}
    output.Write(mono,0,mono.Length);Peak=peak/32768f;lastSignal=Stopwatch.GetTimestamp();
   }finally{Check(F<ReleaseBuffer>(cap,4)(cap,frames));}
  }
 }
 public static long Clock(){return (long)(Stopwatch.GetTimestamp()*(10000000.0/Stopwatch.Frequency));}
 public void Dispose(){if(client!=IntPtr.Zero)F<Simple>(client,11)(client);if(cap!=IntPtr.Zero){Marshal.Release(cap);cap=IntPtr.Zero;}if(client!=IntPtr.Zero){Marshal.Release(client);client=IntPtr.Zero;}if(output!=null){output.Dispose();output=null;}}
 public static void Mix(string a,string b,string wav,long frames){
  using(var x=File.OpenRead(a))using(var y=File.OpenRead(b))using(var w=new BinaryWriter(File.Create(wav))){
   long size=Math.Max(frames*2,Math.Max(x.Length,y.Length));if(size>uint.MaxValue-36)throw new IOException("录音超过 WAV 格式长度。");
   w.Write(0x46464952);w.Write((uint)size+36);w.Write(0x45564157);w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(Rate);w.Write(Rate*2);w.Write((short)2);w.Write((short)16);w.Write(0x61746164);w.Write((uint)size);
   byte[] xb=new byte[16384],yb=new byte[16384];while(size>0){int count=(int)Math.Min(size,xb.Length);int nx=x.Read(xb,0,count),ny=y.Read(yb,0,count);for(int i=0;i<count;i+=2){int s=(i<nx?BitConverter.ToInt16(xb,i):0)+(i<ny?BitConverter.ToInt16(yb,i):0);w.Write((short)Math.Max(-32768,Math.Min(32767,s)));}size-=count;}
  }
 }
}
