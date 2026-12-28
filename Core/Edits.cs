namespace SwissCut;
public sealed partial class Sequence
{
    // In/out edits split at frame boundaries to keep source offsets, automation and reverse playback intact.
    public void EditRange(int first,int end,string mode){
        if(first<0||end<=first||end>End||mode is not ("lift" or "extract" or "keep" or "mute"))
            throw new ArgumentException("Choose a valid in/out range.");
        if(mode=="keep"&&Tracks.Any(t=>t.Locked))throw new InvalidOperationException("Unlock all tracks to isolate a range.");
        foreach(var boundary in new[]{end,first})
            foreach(var c in Clips.Where(c=>!Tracks[c.Lane].Locked&&c.Start<boundary&&boundary<c.End).ToArray())
                Split(c,boundary);
        foreach(var c in Clips.Where(c=>!Tracks[c.Lane].Locked).ToArray()){
            bool inside=c.Start>=first&&c.End<=end;
            if(mode=="mute"){
                if(inside){
                    c.Fx.Volume=0;
                    c.Fx.Keys=c.Fx.Keys.Select(k=>k with{Volume=0}).ToList();
                }
            }else if(inside==(mode!="keep"))Clips.Remove(c);
            else if(mode=="keep")c.Start-=first;
            else if(mode=="extract"&&c.Start>=end)c.Start-=end-first;
        }
        if(mode=="extract")Marks=Marks.Where(m=>m.Frame<first||m.Frame>=end)
            .Select(m=>m.Frame>=end?m with{Frame=m.Frame-(end-first)}:m).ToList();
        if(mode=="keep")Marks=Marks.Where(m=>m.Frame>=first&&m.Frame<end)
            .Select(m=>m with{Frame=m.Frame-first}).ToList();
    }
    public void ShiftCut(Project p,Clip c,int delta,bool slide){
        if(Tracks[c.Lane].Locked)throw new InvalidOperationException("Track locked.");
        var left=Clips.LastOrDefault(b=>b.Lane==c.Lane&&b.End==c.Start);
        var right=slide?Clips.FirstOrDefault(b=>b.Lane==c.Lane&&b.Start==c.End):c;
        if(left==null||right==null)throw new InvalidOperationException(slide?"Slide needs clips on both sides.":"Roll needs a clip on the left.");
        int lo=left.End+delta,hi=right.Start+delta;
        Clip CheckTrim(Clip clip,int first,int last){
            var a=p.Source(clip);if(first<0||last<=first)throw new ArgumentException("This edit removes an entire clip.");
            var copy=Disk.Clone(clip);copy.Trim(first,last,Fps);
            if(a==null||a.Still||clip.Freeze)copy.Offset=clip.Offset;
            else if(copy.Offset<-.0001||copy.Offset+copy.Length*copy.Speed/Fps>a.Seconds+.5/Fps)throw new InvalidOperationException("Insufficient source handles for this edit.");
            return copy;
        }
        var l=CheckTrim(left,left.Start,lo);var r=CheckTrim(right,hi,right.End);
        Clips[Clips.IndexOf(left)]=l;Clips[Clips.IndexOf(right)]=r;if(slide)c.Start+=delta;
    }
    public int Crossfade(Clip c){
        var left=Clips.LastOrDefault(k=>k.Lane==c.Lane&&k.End==c.Start);
        if(left==null||Tracks[c.Lane].Locked)throw new ArgumentException("Place this clip immediately after another on the same unlocked track.");
        int frames=Math.Min(Fps/2,Math.Min(left.Length,c.Length)/2);
        if(frames<1)throw new ArgumentException("Clips are too short.");
        foreach(var item in Clips.Where(i=>i.Lane==c.Lane&&i.Start>=c.Start).ToList())item.Start-=frames;
        c.Fx.Transition="Fade";c.Fx.In=(double)frames/Fps;left.Fx.AudioOut=c.Fx.In;left.Fx.Out=0;
        Clips.Remove(c);Clips.Add(c);return c.Start;
    }
}
public static class Analysis
{
    public static async Task<List<double>> Times(Clip clip,Asset a,int fps,bool beats,CancellationToken token){
        var times=new List<double>();
        string[] input=["-protocol_whitelist","file,pipe","-ss",clip.Offset.ToString(CultureInfo.InvariantCulture),"-t",(clip.Length*clip.Speed/fps).ToString(CultureInfo.InvariantCulture),"-i",a.Path];
        if(beats){
            await Media.Run([..input,"-vn","-af","lowpass=f=180","-ar","8000","-ac","1","-f","s16le","pipe:1"],async stream=>{
                byte[] data=new byte[320];double avg=0,previous=0;int n=0;
                while(await stream.ReadAtLeastAsync(data,data.Length,false,token)==data.Length){
                    double power=0;for(int i=0;i<data.Length;i+=2)power+=Math.Abs((double)BitConverter.ToInt16(data,i));
                    double t=n++*.02;
                    if(power>Math.Max(18000,avg*1.7)&&power>previous*1.3&&t-times.LastOrDefault(-1)>.23)times.Add(t);
                    avg=.92*avg+.08*power;previous=power;
                }
            },token);
        }else{
            await Media.Run([..input,"-an","-vf","scale=320:-2,scdet=threshold=10,metadata=mode=print:key=lavfi.scd.time:file=-","-f","null","-"],ct:token,line:line=>{
                if(line.StartsWith("lavfi.scd.time=")&&double.TryParse(line.Split('=')[1],CultureInfo.InvariantCulture,out double t))times.Add(t);
            });
        }return times;
    }
}
