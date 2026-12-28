using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
#if WINDOWS
using System.Windows.Media.Imaging;
#endif
namespace SwissCut;
public static class Media
{
    public static bool Restricted {get;set;}
    // FFmpeg 6 (Ubuntu 24.04) predates option-file syntax. FFmpeg 9 dropped the old spelling.
    static readonly Lazy<string> graphOption=new(()=>{
        using var ff=new Process{StartInfo=new(Tool("ffmpeg")){
            UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true,Arguments="-version"}};
        ff.Start();
        var report=ff.StandardOutput.ReadToEnd();ff.WaitForExit();
        var version=System.Text.RegularExpressions.Regex.Match(report,@"libavfilter\s+(\d+)");
        return version.Success&&int.Parse(version.Groups[1].Value)<10?"-filter_complex_script":"-/filter_complex";
    });
    public static string GraphOption=>graphOption.Value;
    public static string Tool(string name){
        string binary=OperatingSystem.IsWindows()?name+".exe":name;
        var local=Path.Combine(AppContext.BaseDirectory,binary);
        if(File.Exists(local))return local;
        foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)){
            if(!Path.IsPathFullyQualified(dir))continue;
            var file=Path.Combine(dir,binary);if(File.Exists(file))return file;
        }
        throw new FileNotFoundException("Install FFmpeg and ffprobe on PATH.");
    }
    public static async Task Run(IEnumerable<string> args,Func<Stream,Task>? output=null,CancellationToken ct=default,string? dir=null,string tool="ffmpeg",Action<string>? line=null)
    {
        ct.ThrowIfCancellationRequested();
        using var p=new Process {StartInfo=new(Tool(tool)){
            WorkingDirectory=dir??AppContext.BaseDirectory,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8}};
        foreach(var a in new[]{"-v","error"}.Concat(args)){
            p.StartInfo.ArgumentList.Add(a);
            if(Restricted&&a=="file,pipe"){
                p.StartInfo.ArgumentList.Add("-format_whitelist");
                p.StartInfo.ArgumentList.Add("mov,mp4,m4a,3gp,3g2,mj2,matroska,webm,avi,mpeg,mpegts,mxf,mp3,wav,flac,ogg,aac,image2,png_pipe,jpeg_pipe,webp_pipe,bmp_pipe,tiff_pipe,exr_pipe,gif");
            }
        }
        p.Start();
        void Stop(){try{if(!p.HasExited)p.Kill(true);}catch{}}
        using var reg=ct.Register(Stop);
        var err=p.StandardError.ReadToEndAsync();
        try{
            if(output!=null)await output(p.StandardOutput.BaseStream);
            else while(await p.StandardOutput.ReadLineAsync() is string s)line?.Invoke(s);
            await p.WaitForExitAsync(ct);ct.ThrowIfCancellationRequested();
            string msg=(await err).Trim();
            if(p.ExitCode!=0)throw new IOException(msg.Length>0?msg[..Math.Min(1200,msg.Length)]:tool+" exited with code "+p.ExitCode);
        }finally{Stop();}
    }
    public static async Task<byte[]> Bytes(string[] args,CancellationToken ct=default,string tool="ffmpeg"){
        using var m=new MemoryStream();
        await Run(args,s=>s.CopyToAsync(m,ct),ct,tool:tool);
        return m.ToArray();
    }
    public static async Task<Asset> Probe(string path,CancellationToken ct=default){
        path=Path.GetFullPath(path);
        if(!File.Exists(path))throw new FileNotFoundException("Missing media: "+path);
        var bytes=await Bytes(["-protocol_whitelist","file,pipe","-show_entries","format=duration,format_name:stream=codec_type,codec_name,width,height,duration:stream_disposition=attached_pic:stream_side_data=rotation","-of","json",path],ct,"ffprobe");
        using var j=JsonDocument.Parse(bytes);
        string Get(JsonElement e,string key)=>e.TryGetProperty(key,out var v)?v.ToString():"";
        var a=new Asset{Path=path};
        var format=j.RootElement.GetProperty("format");
        double.TryParse(Get(format,"duration"),CultureInfo.InvariantCulture,out var duration);
        foreach(var s in j.RootElement.GetProperty("streams").EnumerateArray()){
            if(Get(s,"codec_type")=="audio")a.Audio=true;
            if(Get(s,"codec_type")!="video"||a.Video||s.TryGetProperty("disposition",out var d)&&Get(d,"attached_pic")=="1")continue;
            a.W=s.GetProperty("width").GetInt32();a.H=s.GetProperty("height").GetInt32();a.Codec=Get(s,"codec_name");
            if(s.TryGetProperty("side_data_list",out var list)&&list.EnumerateArray().Any(x=>Get(x,"rotation") is "90" or "-90" or "270"))(a.W,a.H)=(a.H,a.W);
        }
        var f=Get(format,"format_name");
        a.Still=a.Video&&!a.Audio&&(f.Contains("_pipe")||f.StartsWith("image2")||f=="bmp");
        if(!a.Audio&&!a.Video||!a.Still&&duration<=0)throw new InvalidDataException("No supported streams or duration in "+a.Name);
        a.Seconds=a.Still?5:duration;
        return a;
    }
#if WINDOWS
    public static BitmapImage Image(byte[] data){
        using var ms=new MemoryStream(data);
        var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=ms;b.EndInit();b.Freeze();return b;
    }
#endif
    public static string CacheFile(Asset a,Preferences prefs,string suffix){
        var fi=new FileInfo(a.Path);
        var key=a.Path+"|"+fi.Length+"|"+fi.LastWriteTimeUtc.Ticks;
        return Path.Combine(prefs.Cache,"SwissCut-v1",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))+suffix);
    }
#if WINDOWS
    public static async Task<BitmapImage> Thumb(Asset a,Preferences prefs,bool wave,CancellationToken ct){
        var file=CacheFile(a,prefs,wave?".wave.png":".thumb.png"); Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        if(File.Exists(file))return Image(await File.ReadAllBytesAsync(file,ct));
        string[] filter=wave?["-filter_complex","aformat=channel_layouts=mono,aresample=4000,showwavespic=s=1000x72:colors=0x9af1da:scale=sqrt"]:["-vf","scale=256:144:force_original_aspect_ratio=decrease"];
        var bytes=await Bytes(["-protocol_whitelist","file,pipe","-i",a.Path,..filter,"-frames:v","1","-c:v","png","-f","image2pipe","pipe:1"],ct);
        var result=Image(bytes);
        if(!File.Exists(file)){try{await File.WriteAllBytesAsync(file,bytes);}catch(IOException){}}
        return result;
    }
#endif
    public static async Task Proxy(Asset a,Preferences prefs,CancellationToken ct){
        var file=CacheFile(a,prefs,".proxy.mp4");if(File.Exists(file))return;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp=file+Guid.NewGuid()+".mp4";
        try{
            await Run(["-protocol_whitelist","file,pipe","-i",a.Path,"-vf","scale=960:540:force_original_aspect_ratio=decrease:force_divisible_by=2","-an","-c:v","libx264","-threads",prefs.Threads.ToString(),"-preset","veryfast","-g","12","-crf","18","-pix_fmt","yuv420p",tmp],ct:ct);
            File.Move(tmp,file,true);
        }finally{File.Delete(tmp);}
    }
}
