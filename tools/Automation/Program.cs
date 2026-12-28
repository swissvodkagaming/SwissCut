using System.Text.Json;
using System.Text.Json.Serialization;
using SwissCut;
using Style=SwissCut.Style;

static class Program
{
    sealed record Segment(string? File=null,string? Text=null,string? Track=null,double? At=null,
        double From=0,double? Duration=null,double Speed=1,bool Reverse=false,bool Freeze=false,Style? Fx=null);
    sealed record Recipe(string Project,List<Segment> Clips,string? Output=null,string? Name=null,
        int? Width=null,int? Height=null,int? Fps=null,string? Codec=null,int Quality=18,string? Subtitles=null);
    static readonly JsonSerializerOptions Strict=new(){PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    static readonly CancellationTokenSource Stop=new();
    static CancellationToken Token=>Stop.Token;
    static void Print(object result)=>Console.WriteLine(JsonSerializer.Serialize(result));
    static int Frames(double seconds,int fps)=>checked((int)Math.Round(seconds*fps,MidpointRounding.AwayFromZero));
    static string Fresh(string path,string? extension=null){
        path=Path.GetFullPath(path);
        if(extension!=null&&!Path.GetExtension(path).Equals(extension,StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected a "+extension+" destination.");
        if(File.Exists(path)||Directory.Exists(path))throw new IOException("Destination already exists. Choose a new filename: "+path);
        return path;
    }
    // Stage every project, caption and frame beside its destination. Never replace an existing file.
    static void Publish(string path,byte[] bytes){
        string folder=Path.GetDirectoryName(path)!;Directory.CreateDirectory(folder);
        string temp=Path.Combine(folder,Guid.NewGuid()+".tmp");
        try{File.WriteAllBytes(temp,bytes);Token.ThrowIfCancellationRequested();File.Move(temp,path);}
        finally{File.Delete(temp);}
    }
    static async Task<double> Rate(Asset asset){
        if(asset.Still||!asset.Video)return 0;
        var bytes=await Media.Bytes(["-protocol_whitelist","file,pipe","-select_streams","V:0","-show_entries","stream=avg_frame_rate","-of","csv=p=0",asset.Path],Token,"ffprobe");
        var parts=System.Text.Encoding.UTF8.GetString(bytes).Trim().Split('/');
        return parts.Length==2&&double.TryParse(parts[0],out var n)&&double.TryParse(parts[1],out var d)&&d>0?n/d:0;
    }
    static async Task<Project> Build(Recipe job,string folder){
        var p=new Project();var s=p.Seq;s.Name=job.Name??"Sequence 1";
        var sources=new Dictionary<string,Asset>(OperatingSystem.IsWindows()?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal);
        foreach(var item in job.Clips){
            if((item.File==null)==(item.Text==null))throw new ArgumentException("Supply exactly one File or Text per clip.");
            if(item.File==null)continue;
            var path=Path.GetFullPath(item.File,folder);
            if(!sources.ContainsKey(path)){
                var asset=await Media.Probe(path,Token);sources.Add(path,asset);p.Media.Add(asset);
            }
        }
        var main=p.Media.FirstOrDefault(a=>a.Video&&!a.Still)??p.Media.FirstOrDefault(a=>a.Video);
        var rate=main==null||job.Fps!=null?0:await Rate(main);
        s.Fps=job.Fps??(rate>=1?(int)Math.Round(rate):30);
        s.Width=job.Width??((main?.W??1920)+1)/2*2;s.Height=job.Height??((main?.H??1080)+1)/2*2;
        if(s.Fps<1||s.Width<2||s.Height<2||s.Width%2!=0||s.Height%2!=0)
            throw new ArgumentException("Use positive integer fps and even canvas dimensions.");
        var tracks=new List<(Segment Part,Asset? Media,string Bus,int Order)>();
        foreach(var item in job.Clips){
            var a=item.File==null?null:sources[Path.GetFullPath(item.File,folder)];
            string bus=(item.Track??(a==null?"V2":a.Video?"V1":"A1")).ToUpperInvariant();
            if(!System.Text.RegularExpressions.Regex.IsMatch(bus,"^[AV][1-9][0-9]*$"))throw new ArgumentException("Expected V1, V2, A1 or another numbered track.");
            if(bus[0]=='A'?a?.Audio!=true:a?.Video==false)throw new ArgumentException("Track incompatible with media: "+bus);
            tracks.Add((item,a,bus,int.Parse(bus[1..])));
        }
        foreach(var (_,_,name,_) in tracks.Where(t=>!s.Tracks.Any(x=>x.Name==t.Bus)))
            s.Tracks.Add(new Track(name,name[0]=='A'));
        s.Tracks=s.Tracks.OrderBy(t=>t.Audio).ThenBy(t=>int.Parse(t.Name[1..])*(t.Audio?1:-1)).ToList();
        var ends=new Dictionary<string,int>();
        foreach(var (item,a,bus,_) in tracks){
            bool timed=a!=null&&!a.Still;
            if(item.At<0||item.From<0||item.Speed<.1||item.Speed>8||item.Duration<=0||
               (timed&&item.From>=a!.Seconds)||(!timed&&item.From!=0)||
               (item.Freeze&&(!timed||!a!.Video||bus[0]=='A')))
                throw new ArgumentException("Invalid timing, source offset, speed or freeze for "+(item.File??"title"));
            double duration=item.Duration??(timed&&!item.Freeze?(a!.Seconds-item.From)/item.Speed:3);
            if(timed&&!item.Freeze&&item.From+duration*item.Speed>a!.Seconds+.5/s.Fps)
                throw new ArgumentException("Requested duration exceeds source: "+item.File);
            int start=item.At.HasValue?Frames(item.At.Value,s.Fps):ends.GetValueOrDefault(bus);
            int length=Frames(duration,s.Fps);
            if(length<1)throw new ArgumentException("Clip is shorter than one timeline frame.");
            var style=item.Fx??new Style();
            style.Keys=style.Keys.OrderBy(k=>k.Frame).ToList();
            if(style.Keys.Select(k=>k.Frame).Distinct().Count()!=style.Keys.Count||
               style.Keys.Any(k=>k.Frame<0||k.Scale<=0)||style.Scale<=0||style.CropX is <0 or >=50||
               style.CropY is <0 or >=50||style.Opacity is <0 or >1||style.In<0||style.Out<0)
                throw new ArgumentException("Invalid transform, fade or duplicate keyframe.");
            s.Clips.Add(new Clip{Lane=s.Tracks.FindIndex(t=>t.Name==bus),Start=start,Length=length,
                AssetId=a?.Id,Text=item.Text??"",Offset=item.From,Speed=item.Speed,Reverse=item.Reverse,
                Freeze=item.Freeze,Fx=style});
            ends[bus]=Math.Max(ends.GetValueOrDefault(bus),checked(start+length));
        }
        if(job.Subtitles!=null){
            var cues=Captions.Parse(await File.ReadAllTextAsync(Path.GetFullPath(job.Subtitles,folder),Token),s.Fps);
            if(cues.Count==0)throw new InvalidDataException("No subtitle cues parsed.");
            s.AddTrack(false);s.Tracks[0].Name="Captions";s.Clips.AddRange(cues);
        }
        if(s.End==0)throw new ArgumentException("Empty sequence.");
        p.Validate();return p;
    }
    static Render Request(Project p){
        var s=p.Seq;
        if(s.End<1)throw new InvalidDataException("No clips to render.");
        var prefs=new Preferences{Cache=Path.Combine(Path.GetTempPath(),"SwissCut-cli")};
        return new(p,prefs,0,s.End,s.Width,s.Height,s.Fps);
    }
    internal static EncodingOption Format(string path,string? codec){
        string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        return EncodingOption.Options.Concat(Delivery.Photos).FirstOrDefault(o=>o.Ext==ext&&o!=EncodingOption.Options[^1]&&
            (codec==null||codec==(o.Video??o.Audio)||codec==o.Pixel))??
            throw new ArgumentException("Unsupported format or codec. Run schema for supported choices.");
    }
    static async Task Export(Project p,string path,string? codec,int quality){
        var fmt=Format(path,codec);var request=Request(p) with{Alpha=fmt.Pixel.Contains("yuva")};
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        int last=-1;
        await new Job(request,fmt,path,Quality:quality).Execute(x=>{
            int percent=(int)(x*100);
            if(percent/10>last){last=percent/10;Console.Error.WriteLine($"Render {percent}%");}
        },Token);
    }
    static async Task Edit(string file){
        file=Path.GetFullPath(file);var folder=Path.GetDirectoryName(file)!;
        var job=JsonSerializer.Deserialize<Recipe>(await File.ReadAllTextAsync(file,Token),Strict)??throw new InvalidDataException("Missing recipe.");
        var project=Fresh(Path.GetFullPath(job.Project,folder),".swisscut");
        var output=job.Output==null?null:Fresh(Path.GetFullPath(job.Output,folder));
        if(output!=null)Format(output,job.Codec);
        if(job.Quality is <0 or >51)throw new ArgumentException("Quality must be 0–51.");
        var p=await Build(job,folder);
        Publish(project,JsonSerializer.SerializeToUtf8Bytes(p));
        Console.Error.WriteLine("Saved project "+project);
        if(output!=null)await Export(p,output,job.Codec,job.Quality);
        Print(new{project,output,frames=p.Seq.End,p.Seq.Fps,p.Seq.Width,p.Seq.Height,clips=p.Seq.Clips.Count});
    }
    static async Task<int> Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        // Minimal MCP environments may omit WINDIR, which WPF uses to locate fonts.
        if(OperatingSystem.IsWindows()&&string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WINDIR")))
            Environment.SetEnvironmentVariable("WINDIR",Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        Console.CancelKeyPress+=(_,ev)=>{ev.Cancel=true;Stop.Cancel();};
        try{
            switch(args){
                case ["mcp",var root,..var options] when options.Length<=1:
                    await Protocol.Serve(new(root,options.FirstOrDefault()??"read"),Token);break;
                case ["probe",var source]:
                    var asset=await Media.Probe(source,Token);Print(new{asset,averageFps=await Rate(asset)});break;
                case ["schema"]:
                    Print(new{effects=Effects.Filters.Keys,style=new Style(),key=new SwissCut.Key(0,0,0,100,1),formats=EncodingOption.Options.SkipLast(1).Concat(Delivery.Photos)});break;
                case ["edit",var recipe]:await Edit(recipe);break;
                case ["render",var project,var dest,..var extra] when extra.Length<=1:
                    var path=Fresh(dest);await Export(Disk.Load(project),path,extra.FirstOrDefault(),18);Print(new{output=path});break;
                case ["frame",var project,var number,var dest]:
                    var preview=Fresh(dest,".png");var request=Request(Disk.Load(project));
                    int frame=int.Parse(number);
                    if(frame<0||frame>=request.Count)throw new ArgumentException("Frame outside timeline.");
                    using(var graph=new Graph(request with{Start=frame,Count=1},true,false)){
                        using var bytes=new MemoryStream();
                        await Media.Run([..graph.Args,"-frames:v","1","-c:v","png","-f","image2pipe","pipe:1"],s=>s.CopyToAsync(bytes,Token),Token,graph.Folder);
                        if(bytes.Length==0)throw new IOException("Empty preview.");
                        Publish(preview,bytes.ToArray());Print(new{preview,frame});
                    }break;
                case ["transcribe",var project,var model,var dest]:
                    var sub=Fresh(dest,".srt");var timeline=Disk.Load(project);
                    var cues=await Captions.Transcribe(Request(timeline),Path.GetFullPath(model),false,false,Token);
                    if(cues.Count==0)throw new InvalidDataException("No speech recognized.");
                    timeline.Seq.Clips=cues;
                    Publish(sub,System.Text.Encoding.UTF8.GetBytes(Captions.Serialize(timeline.Seq,".srt")));Print(new{srt=sub,count=cues.Count});break;
                default:
                    Console.WriteLine("SwissCut.Cli probe MEDIA | schema | edit RECIPE.json | render PROJECT OUTPUT [CODEC] | frame PROJECT FRAME OUTPUT.png | transcribe PROJECT MODEL.bin OUTPUT.srt");
                    return args.Length==0||args[0]=="--help"?0:2;
            }
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(Stop.IsCancellationRequested?"Cancelled":ex.Message);return Stop.IsCancellationRequested?130:1;}
    }
}
