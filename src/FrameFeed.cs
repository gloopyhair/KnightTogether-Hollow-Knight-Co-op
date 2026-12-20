using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace KnightTogether;

// Shared only by the two local components. There is no disk file.
// Even sequence numbers denote a finished frame, odd = writing.
internal sealed class FrameFeed : IDisposable
{
    const int Capacity=64+2560*1600*4;
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr CreateFileMapping(IntPtr file,IntPtr security,uint protect,uint high,uint low,string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr OpenFileMapping(uint rights,bool inherit,string name);
    [DllImport("kernel32.dll")] static extern IntPtr MapViewOfFile(IntPtr h,uint rights,uint hi,uint lo,UIntPtr size);
    [DllImport("kernel32.dll")] static extern bool UnmapViewOfFile(IntPtr view);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr handle,view;
    int serial;
    internal FrameFeed(Guid id,bool writer)
    {
        string name=@"Local\KnightTogetherFrame-"+id.ToString("N");
        handle=writer ? CreateFileMapping(new IntPtr(-1),IntPtr.Zero,4,0,Capacity,name) : OpenFileMapping(4,false,name);
        if(handle!=IntPtr.Zero)view=MapViewOfFile(handle,writer?6u:4u,0,0,(UIntPtr)Capacity);
        if(view==IntPtr.Zero){Dispose();throw new IOException("Буфер изображения недоступен");}
    }
    static bool Valid(int w,int h)=>w>0 && w<=2560 && h>0 && h<=1600;
    internal void Write(int w,int h,byte[] pixels)
    {
        if(view==IntPtr.Zero || !Valid(w,h) || pixels.Length!=w*h*4)return;
        Marshal.WriteInt32(view,++serial); Thread.MemoryBarrier();
        Marshal.WriteInt32(view,4,w);Marshal.WriteInt32(view,8,h);
        Marshal.Copy(pixels,0,view+64,pixels.Length);
        Thread.MemoryBarrier(); Marshal.WriteInt32(view,++serial);
    }
    internal bool Read(ref byte[] data,out int width,out int height)
    {
        width=height=0;
        if(view==IntPtr.Zero)return false;
        int n=Marshal.ReadInt32(view);
        if(n==serial || n==0 || (n&1)!=0)return false;
        Thread.MemoryBarrier();
        int w=Marshal.ReadInt32(view,4),h=Marshal.ReadInt32(view,8);
        if(!Valid(w,h))return false;
        int length=w*h*4;
        if(data==null || data.Length!=length)data=new byte[length];
        Marshal.Copy(view+64,data,0,length);
        Thread.MemoryBarrier();
        if(Marshal.ReadInt32(view)!=n)return false;
        width=w;height=h;serial=n;
        return true;
    }
    public void Dispose()
    {
        if(view!=IntPtr.Zero){UnmapViewOfFile(view);view=IntPtr.Zero;}
        if(handle!=IntPtr.Zero){CloseHandle(handle);handle=IntPtr.Zero;}
    }
}
