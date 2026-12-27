namespace SwissCut;
public static class AudioSync
{
    // Correlate positive energy changes over 10 ms windows. Reject silence and short overlaps.
    static async Task<double[]> Envelope(Clip c,Asset a,int fps,CancellationToken ct){
        if(!a.Audio||c.Reverse||c.Freeze||c.Speed!=1)throw new InvalidOperationException("Choose two forward clips with original-speed audio.");
        var samples=await Media.Bytes(["-protocol_whitelist","file,pipe","-ss",c.Offset.ToString(CultureInfo.InvariantCulture),"-t",Math.Min(180.0,(double)c.Length/fps).ToString(CultureInfo.InvariantCulture),"-i",a.Path,"-vn","-ar","8000","-ac","1","-f","s16le","pipe:1"],ct);
        double[] values=new double[samples.Length/160];
        double prev=0;
        for(int i=0;i<values.Length;i++){
            double energy=0;
            for(int j=0;j<160;j+=2){double sample=BitConverter.ToInt16(samples,160*i+j);energy+=sample*sample;}
            double v=Math.Log(1+energy/80000);
            values[i]=Math.Max(0,v-prev);prev=v;
        }
        if(values.Length>0)values[0]=0;
        return values;
    }
    public static async Task<(int Start,double Score)> Align(Project p,Clip reference,Clip candidate,CancellationToken ct){
        int fps=p.Seq.Fps;
        var a=await Envelope(reference,p.Source(reference)!,fps,ct);
        var b=await Envelope(candidate,p.Source(candidate)!,fps,ct);
        int best=0,required=Math.Max(50,Math.Min(500,Math.Min(a.Length,b.Length)/2));
        double score=0;
        for(int offset=Math.Max(-1500,required-b.Length);offset<=Math.Min(1500,a.Length-required);offset++){
            ct.ThrowIfCancellationRequested();
            int start=Math.Max(0,offset),end=Math.Min(a.Length,b.Length+offset);
            double xx=0,yy=0,xy=0;
            for(int i=start;i<end;i++){
                double x=a[i],y=b[i-offset];xx+=x*x;yy+=y*y;xy+=x*y;
            }
            double corr=xy/Math.Sqrt(xx*yy+1e-12);
            if(corr>score){score=corr;best=offset;}
        }
        if(score<.28)throw new InvalidOperationException("No reliable match within 15 seconds. Check the recordings or align them manually.");
        int frame=reference.Start+(int)Math.Round(best*fps/100.0);
        if(frame<0)throw new InvalidOperationException("The match starts before frame zero. Move the reference later.");
        return (frame,score);
    }
}
