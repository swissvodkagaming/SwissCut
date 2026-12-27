using SwissCut;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
public static class Extended
{
    static void Check(bool value,string msg){if(!value)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
    public static async Task Run(string dir,Asset a,Render r){
        var prefs=r.Prefs;
        string F(string file)=>Path.Combine(dir,file);
        var hash=SHA256.HashData(File.ReadAllBytes(a.Path));
        var p=new Project{Media=[a]};var s=p.Seq;
        var first=new Clip{Length=20,AssetId=a.Id};
        var second=new Clip{Length=20,Start=20,Offset=1,AssetId=a.Id};
        s.Clips=[first,second,new(){Length=20,Start=40,AssetId=a.Id,Offset=1.7}];
        s.ShiftCut(p,second,3,true);
        Check(s.Clips[0].End==23&&second.Start==23&&s.Clips[2].Start==43&&s.End==60,"slide");
        s.ShiftCut(p,second,-2,false);
        Check(s.Clips[0].End==21&&s.Clips[1].Start==21&&s.End==60,"roll");
        s.Crossfade(s.Clips[1]);
        Check(s.End<60&&s.Clips.Last().Fx.In>0&&s.Clips[0].Fx.AudioOut>0,"crossfade overlap");
        await Disk.Collect(p,F("bundle"));
        var copy=Disk.Load(F("bundle/Project.swisscut"));
        Check(File.Exists(copy.Media[0].Path)&&copy.Media[0].Path!=a.Path,"media consolidation");
        await Media.Proxy(a,prefs,default);
        var info=await Media.Probe(Media.CacheFile(a,prefs,".proxy.mp4"));
        Check(info.H==540&&!info.Audio,"proxy generation");
        var scene=F("scene.mkv");
        await Media.Run(["-f","lavfi","-i","color=red:s=640x360:r=30:d=1[r];color=white:s=640x360:r=30:d=1[w];[r][w]concat=n=2:v=1:a=0","-f","lavfi","-i","aevalsrc=if(lt(mod(t\\,0.5)\\,0.06)\\,0.7*sin(2*PI*90*t)\\,0):s=48000:d=2","-c:v","ffv1","-c:a","pcm_s16le",scene]);
        var source=await Media.Probe(scene);
        var av=new Clip{AssetId=source.Id,Length=60,Start=15,Lane=1};
        var cuts=await Analysis.Times(av,source,30,false,default);
        var beats=await Analysis.Times(av,source,30,true,default);
        Check(cuts.Any(t=>Math.Abs(t-1)<.04)&&beats.Count>=3,$"scene and beat analysis ({cuts.Count} cut, {beats.Count} beats)");
        var sync=new Project{Media=[source]};sync.Seq.Clips.Add(av);
        if(File.Exists("work/voice.wav")){
            var voice=await Media.Probe("work/voice.wav");
            var scratch=new Project{Media=[voice]};
            var match=await AudioSync.Align(scratch,new(){Length=210,AssetId=voice.Id},new(){Length=180,Offset=.6,AssetId=voice.Id},default);
            Check(match.Start==18,$"audio alignment {match.Start} frames, score {match.Score:0.00}");
        }
        var render=r with{Project=sync,Count=75};
        var dest=F("sync.mkv");
        await new Job(render,EncodingOption.Options[11],dest).Execute(_=>{},default);
        var samples=await Media.Bytes(["-i",dest,"-vn","-ac","1","-ar","48000","-f","s16le","pipe:1"]);
        int onset=Enumerable.Range(0,samples.Length/2).First(n=>Math.Abs((int)BitConverter.ToInt16(samples,2*n))>100);
        var frames=await Media.Bytes(["-i",dest,"-an","-vf","scale=2:2","-pix_fmt","rgb24","-f","rawvideo","pipe:1"]);
        int red=Enumerable.Range(0,frames.Length/12).First(n=>frames[n*12]>150);
        Check(Math.Abs(onset-24000)<80&&red==15,$"sync at frame {red}, sample {onset} (48 kHz)");
        var tone=F("only.wav");await new Job(render with{Start=15,Count=30},EncodingOption.Options[13],tone).Execute(_=>{},default);
        Check(Math.Abs((await Media.Probe(tone)).Seconds-1)<.01,"audio-only range");
        var still=F("image.png");await Media.Run(["-f","lavfi","-i","color=blue:s=64x48","-frames:v","1",still]);
        var png=await Media.Probe(still);Check(png.Still,"still image detection");
        sync.Media.Add(png);sync.Seq.Clips.Add(new(){AssetId=png.Id,Length=45,Fx=new(){Scale=20,Opacity=.9}});
        av.Fx=new(){Chroma="#00FF00",Pitch=1,Treble=-1,Compress=true,Gate=true,Limit=true,Normalize=true,Echo=true,Denoise=true,Red=.1,Shadows=.1,Tint=-.1,Highlights=.05,Exposure=.1,Temperature=7000,Lut="LUT_3D_SIZE 2\n0 0 0\n1 0 0\n0 1 0\n1 1 0\n0 0 1\n1 0 1\n0 1 1\n1 1 1\n"};
        av.Fx.Mask="Ellipse";av.Fx.Luma=true;
        av.Reverse=true;av.Speed=1.25;av.Length=45;
        string mixed=F("graded.mp4");await new Job(render,EncodingOption.Options[0],mixed).Execute(_=>{},default);
        Check(File.Exists(mixed),"audio effects + reverse + retime + chroma + grade + LUT + still");
        await new Job(render with{Count=8},EncodingOption.Options[^1],F("png.png")).Execute(_=>{},default);
        Check(Directory.GetFiles(F("png frames")).Length==8,"transparent PNG sequence count");
        using var cts=new CancellationTokenSource();cts.CancelAfter(80);
        string cancelled=F("cancelled.mp4");
        try{await new Job(render with{Width=1920,Height=1080},EncodingOption.Options[0],cancelled).Execute(_=>{},cts.Token);}catch(Exception)when(cts.IsCancellationRequested){}
        Check(cts.IsCancellationRequested&&!File.Exists(cancelled)&&!Directory.GetFiles(dir,".swisscut-*").Any(),"cancelled job cleanup");
        try{await new Job(render,EncodingOption.Options[0],a.Path).Execute(_=>{},default);}catch(IOException){}
        Check(hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(a.Path))),"source protection");
        var large=new Project();var timer=Stopwatch.StartNew();
        for(int i=0;i<1000;i++){var asset=Disk.Clone(a);asset.Id=Guid.NewGuid();large.Media.Add(asset);large.Seq.Clips.Add(new(){Start=i*180,Length=90,AssetId=asset.Id});}
        Disk.Write(F("large.swisscut"),large);large=Disk.Load(F("large.swisscut"));
        Check(large.Media.Count==1000&&large.Seq.End==179910,$"1000 entries / 99m57s sparse timeline save & load in {timer.ElapsedMilliseconds} ms");
        var seek=Stopwatch.StartNew();
        await Playback.Show(r with{Project=large,Start=179820,Count=1},false,false,(_,_)=>{},default);
        Console.WriteLine($"PASS late single frame in {seek.ElapsedMilliseconds} ms");
        if(Environment.GetEnvironmentVariable("SWISSCUT_AUDIO_TEST")=="1"){
            var silent=Disk.Clone(r.Project);foreach(var t in silent.Seq.Tracks)t.Muted=true;
            await Playback.Show(r with{Project=silent},true,true,(_,_)=>{},default);
            Console.WriteLine("PASS waveOut playback (silent)");
        }
    }
}
