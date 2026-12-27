using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
namespace SwissCut;

// waveOut owns each buffer until WHDR_DONE. Keep only a short lead over video.
sealed class AudioDevice:IDisposable
{
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct WaveFormat { public ushort Tag,Channels;public uint Rate,Bytes;public ushort Block,Bits,Extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {public IntPtr Data;public uint Size,Recorded;public UIntPtr User;public uint Flags,Loops;public IntPtr Next,Reserved;}
    [DllImport("winmm")] static extern int waveOutOpen(out IntPtr h,uint id,ref WaveFormat f,IntPtr cb,IntPtr context,uint flags);
    [DllImport("winmm")] static extern int waveOutPrepareHeader(IntPtr h,IntPtr block,int size);
    [DllImport("winmm")] static extern int waveOutWrite(IntPtr h,IntPtr block,int size);
    [DllImport("winmm")] static extern int waveOutUnprepareHeader(IntPtr h,IntPtr block,int size);
    [DllImport("winmm")] static extern int waveOutReset(IntPtr h);
    [DllImport("winmm")] static extern int waveOutClose(IntPtr h);
    [DllImport("winmm")] static extern int waveOutPause(IntPtr h);
    [DllImport("winmm")] static extern int waveOutRestart(IntPtr h);
    readonly Queue<IntPtr> blocks=new();
    readonly IntPtr handle;
    static readonly int size=Marshal.SizeOf<Header>();
    public AudioDevice(){
        var f=new WaveFormat{Tag=1,Channels=2,Rate=48000,Bytes=192000,Block=4,Bits=16};
        if(waveOutOpen(out handle,uint.MaxValue,ref f,IntPtr.Zero,IntPtr.Zero,0)!=0)throw new IOException("No stereo playback device available. Mute preview to play silently.");
        waveOutPause(handle);
    }
    void Free(){
        var ptr=blocks.Dequeue();waveOutUnprepareHeader(handle,ptr,size);Marshal.FreeHGlobal(ptr);
    }
    public async Task Play(Stream stream,TaskCompletionSource ready,Task start,CancellationToken ct){
        var data=new byte[7680];
        bool playing=false;
        while(true){
            int n=await stream.ReadAtLeastAsync(data,data.Length,false,ct);
            if(n==0)break;
            while(blocks.Count>=6){
                if((Marshal.PtrToStructure<Header>(blocks.Peek()).Flags&1)!=0)Free();
                else await Task.Delay(4,ct);
            }
            var ptr=Marshal.AllocHGlobal(size+n);
            Marshal.Copy(data,0,ptr+size,n);
            Marshal.StructureToPtr(new Header{Data=ptr+size,Size=(uint)n},ptr,false);
            blocks.Enqueue(ptr);
            if(waveOutPrepareHeader(handle,ptr,size)!=0||waveOutWrite(handle,ptr,size)!=0)throw new IOException("Audio device stopped.");
            if(!playing&&(blocks.Count>=3||n<data.Length)){
                ready.TrySetResult();await start.WaitAsync(ct);waveOutRestart(handle);playing=true;
            }
        }
        ready.TrySetResult();await start.WaitAsync(ct);waveOutRestart(handle);
        while(blocks.Count>0){
            if((Marshal.PtrToStructure<Header>(blocks.Peek()).Flags&1)!=0)Free();
            else await Task.Delay(5,ct);
        }
    }
    public void Dispose(){waveOutReset(handle);while(blocks.Count>0)Free();waveOutClose(handle);}
}
public static class Playback
{
    public static async Task Show(Render r,bool play,bool sound,Action<BitmapSource,int> draw,CancellationToken token){
        using var cancel=CancellationTokenSource.CreateLinkedTokenSource(token);var ct=cancel.Token;
        var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Listen(){
            if(!sound||!play||!r.Project.Seq.Clips.Any(c=>r.Project.Source(c)?.Audio==true)){ready.TrySetResult();return;}
            try{
                using var graph=new Graph(r,false,true);
                using var speaker=new AudioDevice();
                await Media.Run([..graph.Args,"-f","s16le","-ac","2","-ar","48000","pipe:1"],s=>speaker.Play(s,ready,start.Task,ct),ct,graph.Folder);
            }catch(Exception ex){ready.TrySetException(ex);throw;}
        }
        var audio=Listen();
        int frame=0;
        async Task Video(bool hw){
            using var graph=new Graph(r,true,false,hw);
            await Media.Run([..graph.Args,"-pix_fmt","bgra","-c:v","rawvideo","-threads","2","-f","rawvideo","pipe:1"],async stream=>{
                var watch=new Stopwatch();var data=new byte[r.Width*r.Height*4];
                while(await stream.ReadAtLeastAsync(data,data.Length,false,ct)==data.Length){
                    if(frame==0){await ready.Task.WaitAsync(ct);start.TrySetResult();watch.Start();}
                    double delay=(double)frame/r.Rate-watch.Elapsed.TotalSeconds;
                    if(delay>.001)await Task.Delay(TimeSpan.FromSeconds(delay),ct);
                    if(delay>-.07||frame%5==0||frame==r.Count-1){
                        var bmp=BitmapSource.Create(r.Width,r.Height,96,96,PixelFormats.Bgra32,null,data,4*r.Width);bmp.Freeze();
                        draw(bmp,r.Start+frame);
                    }
                    frame++;
                }
                if(play&&r.Duration>watch.Elapsed.TotalSeconds)await Task.Delay(TimeSpan.FromSeconds(Math.Max(0,r.Duration-watch.Elapsed.TotalSeconds)),ct);
            },ct,graph.Folder);
        }
        try{
            bool hw=r.Prefs.Hardware||r.Prefs.CudaLayers;
            try{await Video(hw);}catch(IOException)when(frame==0&&hw&&!ct.IsCancellationRequested){await Video(false);}
            if(frame==0)throw new IOException("No preview frame decoded.");
            await audio;
        }finally{cancel.Cancel();try{await audio;}catch{}}
    }
}
