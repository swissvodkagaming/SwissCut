namespace SwissCut;
public static class Samples
{
    public record Gap(double From,double To);
    public record Levels(double[] Peaks,List<Gap> Gaps,double Seconds);
    public record Point(double Time,double X,double Y,double Change,double Brightness);
    static string[] Input(Asset a,double start,double duration)=>["-nostdin","-protocol_whitelist","file,pipe","-ss",start.ToString(),"-t",duration.ToString(),"-i",a.Path];
    public static async Task<Levels> Audio(Asset a,double start,double duration,double db,double minimum,CancellationToken ct){
        if(!a.Audio||duration<=0||duration>7200||db is <-96 or >0||minimum is <.05 or >120)throw new ArgumentException("Use audio up to two hours, -96 to 0 dB and 0.05–120 s silence.");
        List<Gap> gaps=[];List<double> peaks=[];double? quiet=null;double seconds=0,limit=Math.Pow(10,db/20),peak=0;
        void Close(){if(quiet is double at&&seconds-at>=minimum)gaps.Add(new(at,seconds));quiet=null;}
        await Media.Run([..Input(a,start,duration),"-vn","-ar","8000","-ac","1","-f","s16le","pipe:1"],async stream=>{
            var block=new byte[800];int n,i=0;
            while((n=await stream.ReadAtLeastAsync(block,block.Length,false,ct))>0){
                double high=0;
                for(int j=0;j+1<n;j+=2)high=Math.Max(high,Math.Abs((double)BitConverter.ToInt16(block,j))/32768);
                if(high<limit)quiet??=seconds;else Close();
                seconds+=n/16000.0;peak=Math.Max(peak,high);
                if(++i%Math.Max(1,Math.Ceiling(duration*20/512))==0){peaks.Add(Math.Round(peak,4));peak=0;}
            }
            Close();if(peak>0)peaks.Add(peak);
        },ct);
        return new(peaks.ToArray(),gaps,seconds);
    }
    public static async Task<List<Point>> Motion(Asset a,double start,double duration,int count,CancellationToken ct){
        if(!a.Video||count is <2 or >128||duration<=0)throw new ArgumentException("Use video and 2–128 samples.");
        List<Point> points=[];byte[]? last=null;
        await Media.Run([..Input(a,start,duration),"-an","-vf",$"fps={count}/{duration}:round=up,scale=64:36,format=gray","-frames:v",count.ToString(),"-f","rawvideo","pipe:1"],async stream=>{
            var buf=new byte[64*36];
            while(await stream.ReadAtLeastAsync(buf,buf.Length,false,ct)==buf.Length){
                double x=0,y=0,energy=0,motion=0;
                for(int i=0;i<buf.Length;i++){
                    double weight=buf[i];x+=weight*(i%64);y+=weight*(i/64);energy+=weight;
                    if(last!=null)motion+=Math.Abs(buf[i]-last[i]);
                }
                points.Add(new(points.Count*duration/count,100*x/Math.Max(1,energy)/64,100*y/Math.Max(1,energy)/36,motion/buf.Length/255,energy/buf.Length/255));
                last=buf.ToArray();
            }
        },ct);
        if(points.Count==0)throw new IOException("No frames decoded.");
        return points;
    }
    public static async Task<byte[]> Frame(Render r,int frame,int width,CancellationToken ct){
        if(frame<0||frame>=r.Project.Seq.End||width is <64 or >4096)throw new ArgumentException("Invalid timeline frame or sample width.");
        int height=Math.Clamp((int)Math.Round((double)width*r.Height/r.Width/2)*2,2,4096);
        using var g=new Graph(r with{Start=frame,Count=1,Width=width,Height=height},true,false);
        using var bytes=new MemoryStream();
        await Media.Run([..g.Args,"-frames:v","1","-c:v","png","-f","image2pipe","pipe:1"],s=>s.CopyToAsync(bytes,ct),ct,g.Folder);
        if(bytes.Length==0)throw new IOException("No frame rendered.");
        return bytes.ToArray();
    }
}
