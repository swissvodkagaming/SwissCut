namespace SwissCut;

/// <summary>Measure the float stereo mix before encoding. No intermediate audio file is written.</summary>
public static class MixAnalysis
{
    public record Channel(double PeakDb,double RmsDb,long Overloads,double[] Envelope);
    public record Meter(int First,int End,Channel Left,Channel Right);

    sealed class MeterChannel(int bins)
    {
        readonly double[] envelope=new double[bins];
        double peak,squares;
        long clips,samples;
        public void Add(double sample,int column){
            double value=Math.Abs(sample);
            envelope[column]=Math.Max(envelope[column],value);
            peak=Math.Max(peak,value);
            if(value>1)clips++;
            squares+=value*value;samples++;
        }
        static double Db(double amplitude)=>Math.Round(20*Math.Log10(Math.Max(.0000001,amplitude)),2);
        public Channel Result()=>new(Db(peak),Db(Math.Sqrt(squares/Math.Max(1,samples))),clips,
            envelope.Select(x=>Math.Round(x,5)).ToArray());
    }

    public static async Task<Meter> Inspect(Render r,CancellationToken ct){
        if(r.Start<0||r.Count<=0||(long)r.Start+r.Count>r.Project.Seq.End||r.Duration>7200)
            throw new ArgumentException("Select a nonempty range of up to two hours.");
        using var g=new Graph(r,false,true);
        const int bins=1024;
        var left=new MeterChannel(bins);var right=new MeterChannel(bins);
        long frames=0,total=Math.Max(1,(long)Math.Round(r.Duration*r.Samples));
        await Media.Run([..g.Args,"-ac","2","-ar",r.Samples.ToString(),"-f","f32le","pipe:1"],async stream=>{
            var data=new byte[65536];int n;
            while((n=await stream.ReadAtLeastAsync(data,data.Length,false,ct))>0){
                for(int i=0;i+7<n;i+=8){
                    int index=(int)Math.Min(bins-1,frames++*bins/total);
                    left.Add(BitConverter.ToSingle(data,i),index);
                    right.Add(BitConverter.ToSingle(data,i+4),index);
                }
            }
        },ct,g.Folder);
        if(frames==0)throw new IOException("No audio samples returned.");
        return new(r.Start,r.Start+r.Count,left.Result(),right.Result());
    }
}
