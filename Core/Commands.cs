using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace SwissCut;

public static class Commands
{
    // Required fields have no '?'. These definitions also generate the MCP input schemas.
    public static readonly Dictionary<string,string> Specs=new(){
        ["range_edit"]="first:int end:int mode:str",
        ["sequence"]="width:int? height:int? fps:int? name:str?",
        ["new_sequence"]="name:str",["select_sequence"]="sequence:id",
        ["add_track"]="audio:bool name:str?",["remove_track"]="track:id",
        ["track"]="track:id muted:bool? hidden:bool? locked:bool? gain:num? name:str?",
        ["add_clip"]="asset:id track:id? start:int? length:int? offset:num? speed:num? fx:obj?",
        ["title"]="text:str start:int length:int track:id? fx:obj?",
        ["adjustment"]="start:int length:int track:id? fx:obj",
        ["nest"]="sequence:id start:int track:id?",
        ["copy_clip"]="clip:id start:int? track:id?",["edit_title"]="clip:id text:str",["reverse"]="clip:id enabled:bool",
        ["remove"]="clip:id ripple:bool?",["split"]="clip:id frame:int",
        ["trim"]="clip:id first:int end:int ripple:bool?",
        ["move"]="clip:id start:int track:id?",["duration"]="clip:id length:int",
        ["speed"]="clip:id speed:num",["speed_ramp"]="clip:id from:num to:num steps:int",
        ["style"]="clip:id fx:obj",["effect"]="clip:id name:str",["remove_effect"]="clip:id effect:id",
        ["keyframe"]="clip:id frame:int x:num? y:num? scale:num? volume:num?",
        ["crossfade"]="clip:id",["duck"]="clip:id reference:id gain:num",
        ["sync"]="clip:id reference:id",["remove_silence"]="clip:id threshold:num? minimum:num?",
        ["track_motion"]="clip:id steps:int",["marker"]="frame:int text:str"
    };
    public static readonly JsonSerializerOptions Strict=new(){UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    public static string Str(this JsonObject o,string key)=>o[key]?.GetValue<string>()??throw new ArgumentException("Missing "+key);
    public static int Int(this JsonObject o,string key,int fallback=0)=>o[key]?.GetValue<int>()??fallback;
    public static double Num(this JsonObject o,string key,double fallback=0)=>o[key]?.GetValue<double>()??fallback;
    public static bool Flag(this JsonObject o,string key)=>o[key]?.GetValue<bool>()??false;
    public static Guid Id(this JsonObject o,string key)=>Guid.Parse(o.Str(key));
    public static Dictionary<string,string> Fields(string spec)=>spec.Split(' ',StringSplitOptions.RemoveEmptyEntries)
        .Select(f=>f.Split(':')).ToDictionary(f=>f[0],f=>f[1]);
    public static void Check(string spec,JsonObject o){
        var fields=Fields(spec);
        foreach(var (k,v) in o)if(v==null||!fields.ContainsKey(k))throw new ArgumentException("Unexpected or null field: "+k);
        foreach(var (key,type) in fields){
            if(o[key]==null&&type.EndsWith('?'))continue;
            bool ok=type.TrimEnd('?') switch{
                "id"=>Guid.TryParse(o.Str(key),out _),"str"=>o.Str(key).Length<=8192,
                "bool"=>o[key]?.GetValue<bool>()!=null,"int"=>o[key]?.GetValue<int>() is >=0 and <=100000000,
                "num"=>o[key]!=null&&Math.Abs(o.Num(key))<=10000000,"obj"=>o[key] is JsonObject,
                "list"=>o[key] is JsonArray {Count:>0 and <=256},_=>false};
            if(!ok)throw new ArgumentException("Expected "+type+" for "+key);
        }
    }
    public static void Validate(Project p){
        p.Validate();
        if(p.Sequences.Count>64||p.Media.Count>1024||p.Sequences.Sum(s=>s.Clips.Count)>2048)throw new ArgumentException("Project too large for automation.");
        foreach(var s in p.Sequences){
            if(s.Width>8192||s.Height>8192||s.Width*s.Height>34000000||s.Fps>120||s.Tracks.Count>128||s.End>86400*s.Fps)
                throw new ArgumentException("Sequence exceeds automation limits.");
            if(s.Tracks.Any(t=>t.Gain is <0 or >8))throw new ArgumentException("Track gain must be 0–8.");
            foreach(var c in s.Clips){
                var f=c.Fx;
                if(c.Speed is <.1 or >8||c.Text.Length>8192||f.Effects.Count>32||f.Keys.Count>256||
                   f.Scale is <1 or >400||f.Size is <1 or >50||f.Volume is <0 or >8||f.Pan is <-1 or >1||
                   f.CropX is <0 or >49||f.CropY is <0 or >49||f.Opacity is <0 or >1||f.Gamma is <.1 or >10||
                   f.Pitch is <-24 or >24||f.RadiusX<=0||f.RadiusY<=0||f.Lut.Length>4000000||
                   f.Keys.Any(k=>k.Scale is <1 or >400||k.Volume is <0 or >8||Math.Abs(k.X)>400||Math.Abs(k.Y)>400)||
                   !Regex.IsMatch(f.Font,@"^[\p{L}\p{N} ._-]{1,100}$")||f.Mask is not ("None" or "Ellipse" or "Rectangle")||
                   f.Transition is not ("Fade" or "Slide left" or "Rise"))throw new ArgumentException("Unsupported clip, typography or effect parameters.");
                if(p.Source(c) is {Still:false} a&&!c.Freeze&&c.Offset+c.Length*c.Speed/s.Fps>a.Seconds+1.0/s.Fps)
                    throw new ArgumentException("Clip exceeds source duration.");
            }
        }
    }
    static void Patch(Clip clip,JsonObject changes){
        var data=JsonSerializer.SerializeToNode(clip.Fx)!.AsObject();
        foreach(var (k,v) in changes){
            if(!data.ContainsKey(k)||k is "EffectIds" or "Lut" or "LutName"||v==null)
                throw new ArgumentException("Unsupported style field: "+k);
            data[k]=v.DeepClone();
        }
        if(changes.ContainsKey("Effects"))data["EffectIds"]=new JsonArray();
        clip.Fx=data.Deserialize<Style>(Strict)!;
        clip.Fx.Keys=clip.Fx.Keys.OrderBy(k=>k.Frame).ToList();
    }
    public static async Task<Project> Apply(Project original,JsonArray actions,CancellationToken token){
        if(actions.Count>256)throw new ArgumentException("Batch exceeds 256 edits.");
        var p=Disk.Clone(original);
        foreach(var node in actions){
            token.ThrowIfCancellationRequested();
            var o=node!.AsObject();string op=o.Str("op");
            if(!Specs.TryGetValue(op,out var spec))throw new ArgumentException("Unknown command: "+op);
            Check("op:str "+spec,o);
            var s=p.Seq;
            int Lane(int fallback){
                int lane=o["track"]==null?fallback:s.Tracks.FindIndex(t=>t.Id==o.Id("track"));
                if(lane<0||s.Tracks[lane].Locked&&op!="track")throw new ArgumentException("Track missing or locked.");
                return lane;
            }
            Clip Get(string key)=>s.Clips.SingleOrDefault(c=>c.Id==o.Id(key))??throw new ArgumentException("Unknown "+key);
            int start=o.Int("start"),frame=o.Int("frame");
            if(o["clip"]!=null){
                var c=Get("clip");var a=p.Source(c);int oldEnd=c.End;
                if(s.Tracks[c.Lane].Locked)throw new ArgumentException("Track locked.");
                void Shift(int delta){
                    foreach(var b in s.Clips.Where(b=>b!=c&&b.Lane==c.Lane&&b.Start>=oldEnd))b.Start+=delta;
                }
                void Speed(Clip b,double speed){
                    if(speed is <.1 or >8)throw new ArgumentException("Speed must be 0.1–8.");
                    b.Length=Math.Max(1,checked((int)Math.Round(b.Length*b.Speed/speed)));b.Speed=speed;
                }
                switch(op){
                    case "copy_clip":
                        var copy=Disk.Clone(c);copy.Id=Guid.NewGuid();copy.Group=null;
                        copy.Start=o.Int("start",c.End);copy.Lane=Lane(c.Lane);s.Clips.Add(copy);break;
                    case "reverse":
                        if(a==null||a.Still||c.Freeze)throw new ArgumentException("Choose a moving or audio clip.");
                        c.Reverse=o.Flag("enabled");break;
                    case "edit_title":
                        if(c.AssetId!=null||c.Adjustment||c.SequenceId!=null)throw new ArgumentException("Choose a title clip.");
                        c.Text=o.Str("text");break;
                    case "move": c.Start=start;c.Lane=Lane(c.Lane);break;
                    case "duration": c.Length=o.Int("length");break;
                    case "split": s.Split(c,frame);break;
                    case "trim":
                        int first=o.Int("first"),end=o.Int("end"),oldStart=c.Start;
                        if(first<c.Start||end>c.End||end<=first)throw new ArgumentException("Trim inside the clip, with an exclusive end.");
                        c.Trim(first,end,s.Fps);
                        if(o.Flag("ripple")){c.Start=oldStart;Shift(c.End-oldEnd);}break;
                    case "remove": s.Clips.Remove(c);if(o.Flag("ripple"))Shift(-c.Length);break;
                    case "style": Patch(c,o["fx"]!.AsObject());break;
                    case "crossfade":s.Crossfade(c);break;
                    case "speed":Speed(c,o.Num("speed"));break;
                    case "speed_ramp":
                        int steps=o.Int("steps");
                        if(steps<2||steps>Math.Min(64,c.Length))throw new ArgumentException("Use 2–64 steps within clip length.");
                        int cursor=c.Start;var part=c;
                        for(int i=0;i<steps;i++){
                            var next=i==steps-1?null:s.Split(part,part.Start+part.Length/(steps-i));
                            part.Start=cursor;Speed(part,o.Num("from")+(o.Num("to")-o.Num("from"))*i/(steps-1));
                            cursor=part.End;part=next!;
                        }
                        break;
                    case "effect":c.Fx.Effects.Add(o.Str("name"));break;
                    case "remove_effect":
                        int ix=c.Fx.EffectIds.IndexOf(o.Id("effect"));
                        if(ix<0)throw new ArgumentException("Unknown effect ID.");
                        c.Fx.Effects.RemoveAt(ix);c.Fx.EffectIds.RemoveAt(ix);break;
                    case "keyframe":
                        var k=c.Fx.At(frame);
                        if(frame>=c.Length)throw new ArgumentException("Keyframe outside clip.");
                        c.Fx.Keys.RemoveAll(b=>b.Frame==frame);
                        c.Fx.Keys.Add(new(frame,o.Num("x",k.X),o.Num("y",k.Y),o.Num("scale",k.Scale),o.Num("volume",k.Volume)));
                        c.Fx.Keys.Sort((x,y)=>x.Frame.CompareTo(y.Frame));break;
                    case "duck":
                        var voice=Get("reference");int lo=Math.Max(0,voice.Start-c.Start),hi=Math.Min(c.Length,voice.End-c.Start);
                        if(hi<=lo)throw new ArgumentException("Ducking requires overlapping clips.");
                        int fade=Math.Max(1,s.Fps/6);
                        c.Fx.Keys=c.Fx.Keys.Where(key=>key.Frame<lo-fade||key.Frame>hi+fade)
                            .Concat(new[]{lo-fade,lo,hi-1,hi+fade}.Where(i=>i>=0&&i<c.Length).Distinct()
                            .Select(i=>c.Fx.At(i) with{Frame=i,Volume=c.Fx.At(i).Volume*(i>=lo&&i<hi?o.Num("gain"):1)}))
                            .OrderBy(key=>key.Frame).ToList();break;
                    case "sync": c.Start=(await AudioSync.Align(p,Get("reference"),c,token)).Start;break;
                    case "remove_silence":
                        if(a?.Audio!=true||c.Reverse||c.Speed!=1||c.Freeze)throw new ArgumentException("Use forward normal-speed audio.");
                        var gaps=(await Samples.Audio(a,c.Offset,c.Length/(double)s.Fps,o.Num("threshold",-40),o.Num("minimum",.4),token)).Gaps;
                        if(gaps.Count>256)throw new ArgumentException("Too many silent ranges. Split the clip first.");
                        int removed=0,begin=c.Start;
                        foreach(var gap in gaps.AsEnumerable().Reverse()){
                            int l=begin+(int)Math.Round(gap.From*s.Fps),h=Math.Min(c.End,begin+(int)Math.Round(gap.To*s.Fps));
                            if(l>=h)continue;
                            if(h<c.End)s.Split(c,h);
                            var cut=l>begin?s.Split(c,l):c;s.Clips.Remove(cut);
                            foreach(var b in s.Clips.Where(b=>b.Lane==c.Lane&&b.Start>=h&&b.Start<oldEnd-removed))b.Start-=h-l;
                            removed+=h-l;
                        }
                        Shift(-removed);break;
                    case "track_motion":
                        if(a?.Video!=true||c.Reverse||c.Freeze)throw new ArgumentException("Use a forward video clip.");
                        var points=await Samples.Motion(a,c.Offset,c.Length*c.Speed/s.Fps,o.Int("steps"),token);
                        c.Fx.Keys=points.Select(m=>new Key((int)(m.Time*s.Fps/c.Speed),c.Fx.X+points[0].X-m.X,c.Fx.Y+points[0].Y-m.Y,c.Fx.Scale,c.Fx.Volume)).DistinctBy(k=>k.Frame).ToList();break;
                    default:throw new ArgumentException("Invalid clip command.");
                }
            }else switch(op){
                case "range_edit":s.EditRange(o.Int("first"),o.Int("end"),o.Str("mode"));break;
                case "sequence":
                    s.Width=o.Int("width",s.Width);s.Height=o.Int("height",s.Height);
                    if(o["fps"]!=null)s.SetFps(o.Int("fps"));s.Name=o["name"]?.GetValue<string>()??s.Name;break;
                case "new_sequence":p.Sequences.Add(new(){Name=o.Str("name"),Fps=s.Fps,Width=s.Width,Height=s.Height});p.Index=p.Sequences.Count-1;break;
                case "select_sequence":p.Index=p.Sequences.FindIndex(x=>x.Id==o.Id("sequence"));break;
                case "marker":s.Marks.Add(new(frame,o.Str("text")));break;
                case "add_track":
                    s.AddTrack(o.Flag("audio"));
                    if(o["name"]!=null)s.Tracks[o.Flag("audio")?s.Tracks.Count-1:0].Name=o.Str("name");break;
                case "track":
                    var t=s.Tracks[Lane(-1)];
                    if(o["name"]!=null)t.Name=o.Str("name");
                    if(o["locked"]!=null)t.Locked=o.Flag("locked");
                    if(o["muted"]!=null)t.Muted=o.Flag("muted");
                    if(o["hidden"]!=null)t.Hidden=o.Flag("hidden");
                    t.Gain=o.Num("gain",t.Gain);break;
                case "remove_track":
                    int lane=Lane(-1);
                    if(s.Clips.Any(b=>b.Lane==lane))throw new ArgumentException("Remove clips from the track first.");
                    s.Tracks.RemoveAt(lane);foreach(var b in s.Clips)if(b.Lane>lane)b.Lane--;break;
                default:
                    var asset=op=="add_clip"?p.Media.Single(a=>a.Id==o.Id("asset")):null;
                    var child=op=="nest"?p.Sequences.Single(x=>x.Id==o.Id("sequence")):null;
                    if(child!=null&&(child==s||child.Fps!=s.Fps||child.Clips.Any(b=>b.SequenceId!=null)))throw new ArgumentException("Nest a separate, unnested sequence with matching fps.");
                    int target=Lane(asset==null?s.Tracks.FindIndex(t=>!t.Audio):s.Tracks.FindLastIndex(t=>t.Audio!=asset.Video));
                    if(s.Tracks[target].Audio&&asset?.Audio!=true)throw new ArgumentException("Choose a picture track.");
                    double offset=o.Num("offset"),speed=o.Num("speed",1);
                    if(speed is <.1 or >8)throw new ArgumentException("Speed must be 0.1–8.");
                    var item=new Clip{AssetId=asset?.Id,SequenceId=child?.Id,Adjustment=op=="adjustment",Text=child?.Name??o["text"]?.GetValue<string>()??(op=="adjustment"?"Adjustment":""),
                        Lane=target,Start=o.Int("start",s.Clips.Where(c=>c.Lane==target).Select(c=>c.End).DefaultIfEmpty().Max()),
                        Length=o.Int("length",child?.End??checked((int)Math.Round(((asset?.Seconds??0)-offset)*s.Fps/speed))),Speed=speed,Offset=offset};
                    if(o["fx"] is JsonObject fx)Patch(item,fx);
                    s.Clips.Add(item);break;
            }
            Validate(p);
        }
        return p;
    }
}
