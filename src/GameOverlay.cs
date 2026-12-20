using System;
using System.IO;
using System.Collections;
using System.Runtime.InteropServices;

using UnityEngine;

namespace KnightTogether;
public partial class CoopPlugin
{
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint id);
    static IntPtr GameHandle(int pid)
    {
        IntPtr found=IntPtr.Zero;
        while((found=FindWindowEx(IntPtr.Zero,found,"UnityWndClass",null))!=IntPtr.Zero)
        {
            GetWindowThreadProcessId(found,out uint owner);
            if(owner==(uint)pid)return found;
        }
        throw new IOException("Окно игры не найдено");
    }
    private FrameFeed _feed;
    private RenderTexture _capture,_scaled;
    private Texture2D _image;
    private byte[] _pixels;
    private bool InsideOverlay=>_lab!=null && _lab.Inside;
    private void StartOverlaySession(bool host,float now)
    {
        int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
        IntPtr window=GameHandle(pid);
        Guid channel=Guid.NewGuid();
        _feed=new FrameFeed(channel,true);
        try{
            _lab=new LabSession(LabDirectory,host,now);
            _lab.Bind(window,pid,channel,host);
            StartCoroutine(FeedGame(_lab));
            _restoreBackground=!Application.runInBackground;
            if(_restoreBackground)Application.runInBackground=true;
        }catch{ReleaseOverlay();throw;}
    }
    private void FreeFrame()
    {
        if(_capture!=null){_capture.Release();Destroy(_capture);_capture=null;}
        if(_scaled!=null){_scaled.Release();Destroy(_scaled);_scaled=null;}
        if(_image!=null){Destroy(_image);_image=null;}
        _pixels=null;
    }
    private void ReleaseOverlay()
    {
        _feed?.Dispose();_feed=null;
        if(_capture!=null || _image!=null || _scaled!=null)FreeFrame();
    }
    private IEnumerator FeedGame(LabSession current)
    {
        var end=new WaitForEndOfFrame();
        float next=0;
        while(current==_lab)
        {
            yield return end;
            if(current!=_lab || _feed==null)yield break;
            if(!current.Inside)
            {
                if(_capture!=null)FreeFrame();
                continue;
            }
            if(Time.realtimeSinceStartup<next)continue;
            next=Time.realtimeSinceStartup+.095f;
            try{CaptureGame();}
            catch(Exception e)
            {
                Modding.Logger.LogWarn("Overlay frame "+e.GetType().Name);
                StopNetwork();
                Notice("Не удалось показать оверлей. Выберите режим без рамки",7);
                yield break;
            }
        }
    }
    private void CaptureGame()
    {
        int width=Screen.width,height=Screen.height;
        if(width<32 || height<32)return;
        if(_capture==null || _capture.width!=width || _capture.height!=height)
        {
            FreeFrame();
            float k=Mathf.Min(1f,Mathf.Min(2560f/width,1600f/height));
            int w=Mathf.FloorToInt(width*k),h=Mathf.FloorToInt(height*k);
            _capture=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
            if(w!=width || h!=height)_scaled=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32);
            _image=new Texture2D(w,h,TextureFormat.RGBA32,false);
            _pixels=new byte[w*h*4];
        }
        var previous=RenderTexture.active;
        try{
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_capture);
            if(_scaled!=null)Graphics.Blit(_capture,_scaled);
            RenderTexture.active=_scaled!=null?_scaled:_capture;
            _image.ReadPixels(new Rect(0,0,_image.width,_image.height),0,0,false);
            _image.GetRawTextureData<byte>().CopyTo(_pixels);
            _feed.Write(_image.width,_image.height,_pixels);
        }finally{RenderTexture.active=previous;}
    }
}
