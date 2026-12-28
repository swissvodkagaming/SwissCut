using System.Text.Json;
using System.Text.Json.Serialization;
namespace SwissCut;

public sealed class Asset
{
    public Guid Id {get; set;} = Guid.NewGuid();
    public string Path {get;set;} = "";
    public double Seconds {get;set;}
    public bool Audio {get;set;}
    public int W {get;set;}
    public int H {get;set;}
    public bool Still {get;set;}
    public string Codec {get;set;}="";
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path);
    [JsonIgnore] public bool Video => W>0;
}
public sealed class Track(string name="",bool audio=false)
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public string Name {get;set;}=name;
    public bool Audio {get;set;}=audio;
    public bool Locked {get;set;}
    public bool Muted {get;set;}
    public bool Hidden {get;set;}
    public double Gain {get;set;}=1;
}
public record Key(int Frame,double X,double Y,double Scale,double Volume);
public sealed class Style
{
    public double X {get;set;}
    public double Y {get;set;}
    public double Scale {get;set;}=100;
    public double Rotate {get;set;}
    public double Opacity {get;set;}=1;
    public string Framing {get;set;}="Fit";
    public double Left {get;set;}
    public double Right {get;set;}
    public double Top {get;set;}
    public double Bottom {get;set;}
    public double Detail {get;set;}
    public double Softness {get;set;}
    public double CropX {get;set;}
    public double CropY {get;set;}
    public string Blend {get;set;}="normal";
    public string Chroma {get;set;}="";
    public double Tolerance {get;set;}=.2;
    public string Mask {get;set;}="None";
    public double RadiusX {get;set;}=.48;
    public double RadiusY {get;set;}=.48;
    public double Feather {get;set;}=.05;
    public bool Invert {get;set;}
    public bool Luma {get;set;}
    public double LumaTarget {get;set;}
    public double Brightness {get;set;}
    public double Contrast {get;set;}=1;
    public double Saturation {get;set;}=1;
    public double Gamma {get;set;}=1;
    public double Temperature {get;set;}=6500;
    public double Exposure {get;set;}
    public double Shadows {get;set;}
    public double Highlights {get;set;}
    public double Tint {get;set;}
    public double Red {get;set;}
    public double Green {get;set;}
    public double Blue {get;set;}
    public string Lut {get;set;}="";
    public string LutName {get;set;}="";
    public double Volume {get;set;}=1;
    public double Pan {get;set;}
    public double HighPass {get;set;}
    public double LowPass {get;set;}
    public double Mid {get;set;}
    public double MidHz {get;set;}=1500;
    public double MidQ {get;set;}=1;
    public double DeEss {get;set;}
    public double StereoWidth {get;set;}=1;
    public double Bass {get;set;}
    public double Treble {get;set;}
    public double Pitch {get;set;}
    public bool Denoise {get;set;}
    public bool Compress {get;set;}
    public bool Echo {get;set;}
    public bool Normalize {get;set;}
    public bool Gate {get;set;}
    public bool Limit {get;set;}
    public double In {get;set;}
    public double Out {get;set;}
    public double AudioOut {get;set;}
    public string Transition {get;set;}="Fade";
    public string Font {get;set;}="Segoe UI";
    public double Size {get;set;}=6;
    public string Ink {get;set;}="#FFFFFF";
    public bool Box {get;set;}
    public bool Bold {get;set;}=true;
    public bool Shadow {get;set;}=true;
    public bool Outline {get;set;}
    public bool RTL {get;set;}
    public bool Smooth {get;set;}
    public List<Key> Keys {get;set;}=[];
    public List<Guid> EffectIds {get;set;}=[];
    public List<string> Effects {get;set;}=[];
    public Key At(int frame)
    {
        if(Keys.Count==0)return new(frame,X,Y,Scale,Volume);
        var a=Keys.LastOrDefault(k=>k.Frame<=frame)??Keys[0];
        var b=Keys.FirstOrDefault(k=>k.Frame>=frame)??Keys[^1];
        double t=a.Frame==b.Frame?0:(double)(frame-a.Frame)/(b.Frame-a.Frame);
        if(Smooth)t=t*t*(3-2*t);
        double F(double x,double y)=>x+(y-x)*t;
        return new(frame,F(a.X,b.X),F(a.Y,b.Y),F(a.Scale,b.Scale),F(a.Volume,b.Volume));
    }
}
public sealed class Clip
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid? SequenceId {get;set;}
    public bool Adjustment {get;set;}
    public Guid? AssetId {get;set;}
    public Guid? Group {get;set;}
    public string Text {get;set;}="";
    public int Lane {get;set;}
    public int Start {get;set;}
    public int Length {get;set;}
    public double Offset {get;set;}
    public double Speed {get;set;}=1;
    public bool Reverse {get;set;}
    public bool Freeze {get;set;}
    public Style Fx {get;set;}=new();
    [JsonIgnore] public int End=>Start+Length;
    public void Trim(int first,int last,int fps)
    {
        if(!Freeze)Offset+=Speed*(Reverse?End-last:first-Start)/fps;
        Fx.Keys=Fx.Keys.Select(k=>k with{Frame=k.Frame+Start-first}).ToList();
        Start=first; Length=last-first;
    }
}
public record Marker(int Frame,string Label);
public sealed partial class Sequence
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public string Name {get;set;}="Sequence 1";
    public int Width {get;set;}=1920;
    public int Height {get;set;}=1080;
    public int Fps {get;set;}=30;
    public List<Track> Tracks {get;set;}=[new("V2"),new("V1"),new("A1",true)];
    public List<Clip> Clips {get;set;}=[];
    public List<Marker> Marks {get;set;}=[];
    [JsonIgnore] public int End=>Clips.Count==0?0:Clips.Max(c=>c.End);
    public Clip Split(Clip c,int frame)
    {
        if(frame<=c.Start||frame>=c.End||Tracks[c.Lane].Locked)throw new InvalidOperationException("Choose a frame inside an unlocked clip.");
        var b=Disk.Clone(c); b.Id=Guid.NewGuid();
        c.Trim(c.Start,frame,Fps); b.Trim(frame,b.End,Fps);
        c.Fx.Out=c.Fx.AudioOut=b.Fx.In=0;
        Clips.Insert(Clips.IndexOf(c)+1,b);return b;
    }
    public void AddTrack(bool audio)
    {
        Tracks.Insert(audio?Tracks.Count:0,new((audio?"A":"V")+(1+Tracks.Count(t=>t.Audio==audio)),audio));
        if(!audio)foreach(var c in Clips)c.Lane++;
    }
    public void SetFps(int fps)
    {
        int Convert(int f)=>(int)Math.Round((double)f*fps/Fps);
        foreach(var c in Clips){
            c.Length=Math.Max(1,Convert(c.End)-Convert(c.Start));c.Start=Convert(c.Start);
            c.Fx.Keys=c.Fx.Keys.Select(k=>k with{Frame=Convert(k.Frame)}).DistinctBy(k=>k.Frame).ToList();
        }
        Marks=Marks.Select(m=>m with{Frame=Convert(m.Frame)}).ToList();Fps=fps;
    }
}
public sealed class Project
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public int Version {get;set;}=1;
    public List<Asset> Media {get;set;}=[];
    public List<Sequence> Sequences {get;set;}=[new()];
    public int Index {get;set;}
    [JsonIgnore] public Sequence Seq=>Sequences[Index];
    public Asset? Source(Clip c)=>c.AssetId==null?null:Media.First(a=>a.Id==c.AssetId);
    public string Label(Clip c)=>Source(c)?.Name??c.Text;
    public void Validate()
    {
        if(Version!=1||Index<0||Index>=Sequences.Count)throw new InvalidDataException("Unsupported or invalid SwissCut project.");
        var ids=Media.ToDictionary(a=>a.Id);
        foreach(var a in Media)if(!Path.IsPathFullyQualified(a.Path)||a.Seconds<0)throw new InvalidDataException("Invalid media path or duration.");
        foreach(var s in Sequences){
            if(s.Fps<1||s.Width<2||s.Height<2||s.Tracks.Count==0)throw new InvalidDataException("Invalid sequence.");
            foreach(var c in s.Clips){
                if(c.Lane<0||c.Lane>=s.Tracks.Count||c.Length<=0||c.Start<0||c.End<=c.Start||c.Offset<-.0001||c.Speed<=0||c.AssetId is Guid id&&!ids.ContainsKey(id)) throw new InvalidDataException("Invalid clip.");
                var fx=c.Fx;
                if(fx.Framing is not ("Fit" or "Fill" or "Stretch")||
                   fx.Left<0||fx.Right<0||fx.Top<0||fx.Bottom<0||
                   fx.Left+fx.Right>98||fx.Top+fx.Bottom>98||
                   fx.Detail is <0 or >3||fx.Softness is <0 or >30||
                   fx.HighPass is <0 or >1000||fx.LowPass is <0 or >20000||
                   fx.Mid is <-20 or >20||fx.MidHz is <20 or >20000||fx.MidQ is <.1 or >10||
                   fx.DeEss is <0 or >1||fx.StereoWidth is <0 or >2)
                    throw new InvalidDataException("Invalid crop, framing or audio filter value.");
                if(c.Fx.Blend is not ("normal" or "screen" or "multiply" or "difference" or "addition"))throw new InvalidDataException("Unknown blend.");
                while(c.Fx.EffectIds.Count<c.Fx.Effects.Count)c.Fx.EffectIds.Add(Guid.NewGuid());
                if(c.Fx.EffectIds.Count>c.Fx.Effects.Count)c.Fx.EffectIds.RemoveRange(c.Fx.Effects.Count,c.Fx.EffectIds.Count-c.Fx.Effects.Count);
                foreach(string effect in c.Fx.Effects)if(!Effects.Filters.ContainsKey(effect))throw new InvalidDataException("Unknown effect "+effect);
            }
        }
    }
}
public sealed class Preferences
{
    public string Cache {get;set;}=Path.Combine(Disk.Home,"Cache");
    public string Models {get;set;}=Path.Combine(Disk.Home,"Models");
    public string Projects {get;set;}=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    public int Preview {get;set;}=540;
    public int Threads {get;set;}=6;
    public bool Hardware {get;set;}
    public bool CudaLayers {get;set;}
    public bool Proxies {get;set;}
    public bool Light {get;set;}
    public List<string> Recent {get;set;}=[];
    public Dictionary<string,string> Keys {get;set;}=new();
}
public static class Disk
{
    public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SwissCut");
    public static T Clone<T>(T item)=>JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(item))!;
    public static T Read<T>(string path)=>JsonSerializer.Deserialize<T>(File.ReadAllBytes(path))??throw new InvalidDataException();
    public static Project Load(string path){
        var p=Read<Project>(path);
        // Only collected media can use portable, single-component relative references.
        foreach(var a in p.Media){
            if(a.Path.StartsWith(a.Id+"_",StringComparison.Ordinal)&&a.Path.IndexOfAny(['/', '\\', ':'])<0)
                a.Path=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,a.Path);
        }
        p.Validate();return p;
    }
    public static void Write<T>(string path,T value,bool history=false,bool replace=true)
    {
        var dir=Path.GetDirectoryName(Path.GetFullPath(path))!; Directory.CreateDirectory(dir);
        var tmp=Path.Combine(dir,Guid.NewGuid()+".tmp");
        try{
            using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                JsonSerializer.Serialize(file,value);file.Flush(true);
            }
            if(history&&File.Exists(path)){
                var backup=path+".history";Directory.CreateDirectory(backup);
                File.Copy(path,Path.Combine(backup,DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff")+".swisscut"));
            }
            File.Move(tmp,path,replace);
        }finally{File.Delete(tmp);}
    }
    public static async Task Collect(Project original,string folder)
    {
        var p=Clone(original);
        Directory.CreateDirectory(folder);
        foreach(var a in p.Media){
            var dest=Path.Combine(folder,a.Id+"_"+a.Name);
            await using(var src=File.OpenRead(a.Path))
            await using(var target=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))await src.CopyToAsync(target);
            a.Path=Path.GetFileName(dest);
        }
        Write(Path.Combine(folder,"Project.swisscut"),p,replace:false);
    }
}
