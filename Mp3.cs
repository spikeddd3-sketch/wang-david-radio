using System;
using System.IO;
using System.Runtime.InteropServices;
public static class Mp3 {
 [StructLayout(LayoutKind.Sequential,Pack=1)] struct Header{
  public uint size,status;public UIntPtr user;public IntPtr src;public uint srcLen,used;public UIntPtr srcUser;
  public IntPtr dst;public uint dstLen,written;public UIntPtr dstUser;
  [MarshalAs(UnmanagedType.ByValArray,SizeConst=15)]public UIntPtr[] reserved;
 }
 [DllImport("msacm32.dll")]static extern int acmStreamOpen(out IntPtr s,IntPtr driver,byte[] src,byte[] dst,IntPtr filter,IntPtr callback,IntPtr instance,uint flags);
 [DllImport("msacm32.dll")]static extern int acmStreamSize(IntPtr s,uint input,out uint output,uint flags);
 [DllImport("msacm32.dll")]static extern int acmStreamPrepareHeader(IntPtr s,ref Header h,uint flags);
 [DllImport("msacm32.dll")]static extern int acmStreamUnprepareHeader(IntPtr s,ref Header h,uint flags);
 [DllImport("msacm32.dll")]static extern int acmStreamConvert(IntPtr s,ref Header h,uint flags);
 [DllImport("msacm32.dll")]static extern int acmStreamClose(IntPtr s,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr LoadLibrary(string path);
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]static extern IntPtr GetProcAddress(IntPtr h,string name);
 [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr h);
 [DllImport("msacm32.dll")]static extern int acmDriverAddW(out IntPtr id,IntPtr module,IntPtr proc,uint priority,uint flags);
 [DllImport("msacm32.dll")]static extern int acmDriverOpen(out IntPtr driver,IntPtr id,uint flags);
 [DllImport("msacm32.dll")]static extern int acmDriverClose(IntPtr driver,uint flags);
 [DllImport("msacm32.dll")]static extern int acmDriverRemove(IntPtr id,uint flags);
 static void Check(int code){if(code!=0)throw new IOException("Windows MP3 编码器错误 "+code);}
 public static void Write(string wav,string output){
  byte[] fmt=new byte[30];using(var w=new BinaryWriter(new MemoryStream(fmt))){w.Write((short)85);w.Write((short)1);w.Write(44100);w.Write(16000);w.Write((short)1);w.Write((short)0);w.Write((short)12);w.Write((short)1);w.Write(0);w.Write((short)417);w.Write((short)1);w.Write((short)1393);}
  using(var input=File.OpenRead(wav))using(var dest=File.Create(output)){byte[] pcm=new byte[18];input.Position=20;input.Read(pcm,0,16);input.Position=44;
   IntPtr mod=LoadLibrary(Path.Combine(Environment.SystemDirectory,"l3codecp.acm")),id=IntPtr.Zero,driver=IntPtr.Zero;try{Check(acmDriverAddW(out id,mod,GetProcAddress(mod,"DriverProc"),0,3));Check(acmDriverOpen(out driver,id,0));IntPtr s;Check(acmStreamOpen(out s,driver,pcm,fmt,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,0));
   try{const int block=2304*32;uint capacity;Check(acmStreamSize(s,block,out capacity,0));byte[] src=new byte[block],dst=new byte[capacity+8192];
    var sh=GCHandle.Alloc(src,GCHandleType.Pinned);var dh=GCHandle.Alloc(dst,GCHandleType.Pinned);
    try{var h=new Header{size=(uint)Marshal.SizeOf(typeof(Header)),src=sh.AddrOfPinnedObject(),srcLen=block,dst=dh.AddrOfPinnedObject(),dstLen=(uint)dst.Length,reserved=new UIntPtr[15]};Check(acmStreamPrepareHeader(s,ref h,0));
     try{bool first=true;while(input.Position<input.Length){int count=input.Read(src,0,block);bool last=input.Position==input.Length;h.srcLen=(uint)count;Check(acmStreamConvert(s,ref h,(first?16u:0u)|(last?32u:4u)));if(h.used==0)throw new IOException("MP3 编码器未接收音频。");input.Position-=count-h.used;dest.Write(dst,0,(int)h.written);first=false;}}
     finally{acmStreamUnprepareHeader(s,ref h,0);}
    }finally{sh.Free();dh.Free();}
   }finally{acmStreamClose(s,0);}}finally{if(driver!=IntPtr.Zero)acmDriverClose(driver,0);if(id!=IntPtr.Zero)acmDriverRemove(id,0);if(mod!=IntPtr.Zero)FreeLibrary(mod);}if(dest.Length==0)throw new IOException("MP3 文件为空。");
  }
 }
}


