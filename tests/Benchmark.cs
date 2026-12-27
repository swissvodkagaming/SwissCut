using SwissCut;
using System.Diagnostics;
using System.IO;
public static class Benchmark
{
    public static async Task Run(string root){
        var file=Path.Combine(root,"UHD.mp4");var watch=Stopwatch.StartNew();
        await Media.Run(["-f","lavfi","-i","testsrc2=size=3840x2160:rate=60:duration=6","-c:v","h264_nvenc","-preset","p4","-cq","21","-g","60",file]);
        var source=await Media.Probe(file);
        var p=new Project{Media=[source]};p.Seq.Fps=60;p.Seq.Width=3840;p.Seq.Height=2160;p.Seq.Clips.Add(new(){Length=360,AssetId=source.Id});
        Console.WriteLine("Fixture "+file);
        var prefs=new Preferences{Cache=root,Hardware=true};
        var r=new Render(p,prefs,0,360,960,540,60,Preview:true);
        async Task Play(string name){
            int frames=0;long start=0;long peak=0;
            var proc=Process.GetCurrentProcess();watch.Restart();
            await Playback.Show(r,true,false,(image,f)=>{
                if(frames++==0)start=watch.ElapsedMilliseconds;
                if(frames%15==0){
                    proc.Refresh();long current=proc.WorkingSet64;
                    foreach(var child in Process.GetProcessesByName("ffmpeg")){
                        try{current+=child.WorkingSet64;}catch{}finally{child.Dispose();}
                    }peak=Math.Max(peak,current);
                }
            },default);
            Console.WriteLine($"{name} | {frames}/360 callbacks | first {start}ms | total {watch.ElapsedMilliseconds}ms | sampled peak {(peak/1048576)} MiB (runner plus FFmpeg)");
        }
        await Play("UHD60 to 540p");
        watch.Restart();await Media.Proxy(source,prefs,default);Console.WriteLine("540p proxy in "+watch.ElapsedMilliseconds+"ms");
        prefs.Proxies=true;await Play("UHD60 proxy");
        var job=new Job(r with{Preview=false,Width=3840,Height=2160},EncodingOption.Options[1],Path.Combine(root,"UHD-export.mp4"));
        watch.Restart();await job.Execute(_=>{},default);Console.WriteLine("UHD60 NVENC export "+watch.ElapsedMilliseconds+"ms");
    }
}
