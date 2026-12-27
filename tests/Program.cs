using System.IO;
using System.Diagnostics;
using SwissCut;
using System.Globalization;
CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
var root=Directory.CreateDirectory(Path.GetFullPath("work/test-"+DateTime.Now.ToString("yyyyMMddHHmmss"))).FullName;
string At(string name)=>Path.Combine(root,name);
void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
var sw=Stopwatch.StartNew();
if(args.Length==2&&args[0]=="ollama"){
    var ai=new Inference(new(){Model=args[1],JsonMode=true,Stream=true,Tokens=16000,Context=16000});
    var models=await ai.Discover(default);Check(models.ContainsKey(args[1]),"Ollama model discovery");
    var timeline=new Project();var title=new Clip{Text="Title",Length=30};timeline.Seq.Clips.Add(title);
    var plan=await ai.Plan($"Set Saturation to 0 with one style action on clip {title.Id}. Only return the requested JSON.",[],_=>{},default);
    var changed=await Commands.Apply(timeline,plan["actions"]!.AsArray(),default);
    Check(changed.Seq.Clips[0].Fx.Saturation==0&&timeline.Seq.Clips[0].Fx.Saturation==1,"Ollama streaming plan, validation and editable result");return;
}
if(args.Length==2&&args[0]=="director"){
    var ai=new AiSettings{Model=args[1],JsonMode=true,Stream=true,Tokens=65536,Context=32768,Iterations=2};
    var input=At("source.mp4");
    await Media.Run(["-f","lavfi","-i","testsrc2=s=320x180:r=30:d=2","-f","lavfi","-i","sine=d=2","-c:v","libx264","-c:a","aac",input]);
    var media=await Media.Probe(input);var timeline=new Project{Media=[media]};
    timeline.Seq.Width=320;timeline.Seq.Height=180;timeline.Seq.Clips.Add(new(){AssetId=media.Id,Lane=1,Length=60});
    var director=new Director(ai,new(){Cache=root});
    var result=await director.Run(timeline,"Use a style action on clip "+timeline.Seq.Clips[0].Id+" to set Saturation to 0. If already zero, use empty actions.",true,"Text only",false,s=>{if(!s.StartsWith("Receiving"))Console.WriteLine(s);},default);
    Check(File.Exists(result.Draft)&&result.Candidate.Seq.Clips[0].Fx.Saturation==0&&timeline.Seq.Clips[0].Fx.Saturation==1,"Director two-pass local review with editable monochrome result");return;
}
if(args.Contains("benchmark")){await Benchmark.Run(root);return;}
if(args.Contains("formats")){await Formats.Run(root);return;}
var path=At("café test.mp4");
await Media.Run(["-f","lavfi","-i","testsrc2=s=640x360:r=30:d=3","-f","lavfi","-i","sine=frequency=440:duration=3","-c:v","libx264","-g","30","-c:a","aac",path]);
var asset=await Media.Probe(path);
Check(asset.Audio&&asset.W==640&&asset.Seconds==3,"probe Unicode path");
var p=new Project{Media=[asset]};var s=p.Seq;
var a=new Clip{AssetId=asset.Id,Lane=1,Length=60};s.Clips.Add(a);
var b=s.Split(a,30);
Check(a.Length==30&&b.Offset==1&&b.Start==30,"frame split");
b.Fx.Saturation=0;b.Fx.Rotate=5;b.Fx.In=.2;b.Fx.Effects.Add("Vignette");
b.Fx.Keys=[new(0,-15,0,60,.25),new(29,15,0,90,.8)];
s.Clips.Add(new(){Text="SwissCut • Zürich",Start=10,Length=44,Fx=new(){Y=30,Box=true}});
s.Clips.Add(new(){Lane=2,Start=15,Length=30,AssetId=asset.Id,Fx=new(){Pan=.3,Volume=.3,Compress=true}});
var prefs=new Preferences{Cache=root};
Disk.Write(At("test.swisscut"),p);Disk.Write(At("test.swisscut"),p,true);
Check(Disk.Load(At("test.swisscut")).Seq.End==60&&Directory.GetFiles(At("test.swisscut.history")).Length==1,"roundtrip & backup");
var r=new Render(p,prefs,0,60,640,360,30);
async Task Export(Render render,int index){
    var f=EncodingOption.Options[index];string dest=At($"output{index}-{render.Width}."+f.Ext);
    var timer=Stopwatch.StartNew();
    await new Job(render,f,dest).Execute(_=>{},default);
    Console.WriteLine($"PASS {f.Title} {render.Width}x{render.Height} {render.Duration:0.00}s in {timer.Elapsed.TotalSeconds:0.00}s");
}
await Export(r,11);
await Export(r with{Width=1920,Height=1080},0);
if(!args.Contains("cpu")){
prefs.Hardware=true;
prefs.CudaLayers=true;
var fixedSize=Disk.Clone(p);
foreach(var layer in fixedSize.Seq.Clips)layer.Fx.Keys.Clear();
using(var g=new Graph(r with{Project=fixedSize},true,false,true)){
    Check(File.ReadAllText(Path.Combine(g.Folder,"graph.txt")).Contains("overlay_cuda"),"CUDA graph selected");
    await Media.Run([..g.Args,"-f","null","-"],dir:g.Folder);
    Console.WriteLine("PASS explicit CUDA decode and overlay");
}
await Export(r with{Width=3840,Height=2160},1);
prefs.CudaLayers=false;
}
Console.WriteLine(root);
Visual.Test(root,p);
Console.WriteLine("PASS WPF layout");
foreach(var ext in new[]{".srt",".vtt",".ass"}){
    var captions=Captions.Parse(Captions.Serialize(s,ext),s.Fps);
    Check(captions.Count==1&&captions[0].Start==10&&captions[0].Length==44,ext+" roundtrip");
}
if(File.Exists("work/voice.wav")&&File.Exists("work/ggml-tiny.bin")){
    var voice=await Media.Probe("work/voice.wav");var spoken=new Project{Media=[voice]};
    spoken.Seq.Clips.Add(new(){AssetId=voice.Id,Length=(int)(voice.Seconds*30),Lane=2});
    var cues=await Captions.Transcribe(r with{Project=spoken,Count=spoken.Seq.End},Path.GetFullPath("work/ggml-tiny.bin"),false,false,default);
    Console.WriteLine(string.Join(" ",cues.Select(c=>c.Text)));
    Check(cues.Count>0,"Whisper CPU transcription");
}
prefs.Hardware=false;
int count=0;
var cache=new FrameCache(640*360*4*4);cache.Reset("test");
await Playback.Show(r,true,false,(bmp,frame)=>{count++;cache.Put(frame,bmp);},default);
Check(cache.Get(59)!=null&&cache.Get(0)==null,"bounded frame cache and eviction");
cache.Reset("changed");Check(cache.Get(59)==null,"cache invalidation");
Check(count>0,"video playback "+count+" frames");
foreach(int frame in new[]{0,12,30,42,59}){
    var bytes=await Media.Bytes(["-i",At("output11-640.mkv"),"-vf",$"select=eq(n\\,{frame})","-frames:v","1","-pix_fmt","bgra","-f","rawvideo","pipe:1"]);
    var actual=new byte[640*360*4];
    await Playback.Show(r with{Start=frame,Count=1},false,false,(bmp,f)=>bmp.CopyPixels(actual,640*4,0),default);
    var diff=bytes.Zip(actual,(a,b)=>Math.Abs(a-b)).Average();
    Console.WriteLine($"Frame {frame} mean error {diff:0.000}");
}
int tested=0;
foreach(string fx in Effects.Filters.Keys){
    var single=new Project{Media=[asset]};single.Seq.Clips.Add(new(){AssetId=asset.Id,Length=30,Fx=new(){Effects=[fx]}});
    try{using var graph=new Graph(r with{Project=single,Count=30},true,false);
        await Media.Run([..graph.Args,"-f","null","-"],dir:graph.Folder);
        tested++;
    }catch(Exception ex){Console.WriteLine("FAIL "+fx+" "+ex.Message[..Math.Min(150,ex.Message.Length)]);}
}
Check(tested==Effects.Filters.Count,$"{tested} individual effect graphs");
await Extended.Run(root,asset,r);
Console.WriteLine($"Elapsed {sw.Elapsed.TotalSeconds:0.0}s");
