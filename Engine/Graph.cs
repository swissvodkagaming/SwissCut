#if WINDOWS
using System.Windows.Media.Imaging;
#endif
using System.Text.RegularExpressions;
namespace SwissCut;
public record Render(Project Project,Preferences Prefs,int Start,int Count,int Width,int Height,int Rate,int Samples=48000,bool Preview=false,bool Alpha=false)
{
    public double Duration=>(double)Count/Project.Seq.Fps;
}
public sealed class Graph:IDisposable
{
    public readonly List<string> Args=["-nostdin","-hide_banner"];
    public readonly string Folder;
    readonly List<string> lines=[];
    int input;
    static string F(double x)=>x.ToString("0.#########",CultureInfo.InvariantCulture);
    static string ColorCode(string s)=>Regex.IsMatch(s,@"^#[0-9A-Fa-f]{6}$")?s:throw new InvalidDataException("Use a six-digit color, for example #FF3560.");
#if WINDOWS
    static void Title(string file,string text,Style f,int w,int h)
    {
        Exception? error=null;
        var thread=new Thread(()=>{
            try{
                var v=new DrawingVisual();
                var font=new Typeface(new FontFamily(f.Font),FontStyles.Normal,f.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                var t=new FormattedText(text,CultureInfo.CurrentUICulture,f.RTL?FlowDirection.RightToLeft:FlowDirection.LeftToRight,font,h*f.Size/100,new SolidColorBrush((Color)ColorConverter.ConvertFromString(ColorCode(f.Ink))),1)
                {TextAlignment=TextAlignment.Center,MaxTextWidth=w*.96};
                using(var d=v.RenderOpen()){
                    double x=w*.02,y=(h-t.Height)/2;
                    if(f.Box)d.DrawRectangle(new SolidColorBrush(Color.FromArgb(180,0,0,0)),null,new Rect((w-t.Width)/2-h*.018,y-h*.006,t.Width+h*.036,t.Height+h*.012));
                    if(f.Shadow)d.DrawGeometry(new SolidColorBrush(Color.FromArgb(155,0,0,0)),null,t.BuildGeometry(new(x+h*.003,y+h*.004)));
                    if(f.Outline)d.DrawGeometry(null,new Pen(Brushes.Black,h*.006),t.BuildGeometry(new(x,y)));
                    d.DrawText(t,new(x,y));
                }
                var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(v);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Create(file);png.Save(fs);
            }catch(Exception e){error=e;}
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(error!=null)throw error;
    }
#else
    static void Title(string file,string text,Style f,int w,int h)=>LinuxTitle.Write(file,text,f,w,h,ColorCode(f.Ink));
#endif
    public Graph(Render r,bool video,bool audio,bool hw=false)
    {
        Folder=Path.Combine(r.Prefs.Cache,"Jobs",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Folder);
        try{Build(r,video,audio,hw);}catch{Dispose();throw;}
    }
    public void Dispose(){try{Directory.Delete(Folder,true);}catch(IOException){}}
    int Input(string path,double seek,double length,bool still,int rate,bool cuda)
    {
        if(!File.Exists(path))throw new IOException("Relink missing file: "+path);
        Args.AddRange(["-protocol_whitelist","file,pipe","-threads","2"]);
        if(cuda)Args.AddRange(["-hwaccel","cuda"]);
        if(still)Args.AddRange(["-loop","1","-framerate",rate.ToString()]);
        else if(seek>0)Args.AddRange(["-ss",F(seek)]);
        Args.AddRange(["-t",F(length),"-i",path]);return input++;
    }
    static string Animation(Style f,Func<Key,double> field,double initial,string clock,int fps)
    {
        if(f.Keys.Count==0)return F(initial);
        string expr=F(field(f.Keys[^1]));
        for(int i=f.Keys.Count-2;i>=0;i--){
            var a=f.Keys[i];var b=f.Keys[i+1];
            var t=$"clip((({clock})*{fps}-{a.Frame})/{b.Frame-a.Frame},0,1)";
            if(f.Smooth)t=$"({t}*{t}*(3-2*{t}))";
            expr=$"if(lt(({clock})*{fps},{b.Frame}),{F(field(a))}+({F(field(b)-field(a))})*{t},{expr})";
        }
        return expr;
    }
    // Expand linked sequences at render time, keeping their source clips editable.
    static IEnumerable<(Clip,Track)> Layers(Project p,Sequence seq,int first,int last,int at,int depth=0){
        if(depth>8)throw new InvalidDataException("Nested sequence cycle or depth over eight.");
        foreach(var original in seq.Clips.Where(c=>c.Start<last&&c.End>first).OrderByDescending(c=>c.Lane)){
            var track=seq.Tracks[original.Lane];
            if(original.SequenceId is Guid id){
                var child=p.Sequences.Single(s=>s.Id==id);
                if(seq.Fps!=child.Fps||original.Speed!=1||original.Reverse)throw new InvalidDataException("Linked sequences require matching frame rates and normal speed.");
                int start=Math.Max(first,original.Start),offset=(int)Math.Round(original.Offset*seq.Fps)+start-original.Start;
                foreach(var (item,lane) in Layers(p,child,offset,offset+Math.Min(last,original.End)-start,at+start-first,depth+1)){
                    var nested=Disk.Clone(lane);nested.Hidden|=track.Hidden||track.Audio;
                    nested.Muted|=track.Muted;nested.Gain*=track.Gain*original.Fx.Volume;
                    yield return (item,nested);
                }
            }else if(depth==0)yield return (original,track);
            else{
                var copy=Disk.Clone(original);
                copy.Trim(Math.Max(first,copy.Start),Math.Min(last,copy.End),seq.Fps);
                copy.Start+=at-first;
                yield return (copy,track);
            }
        }
    }
    void Build(Render r,bool video,bool audio,bool hw)
    {
        var p=r.Project;var s=p.Seq;int fps=s.Fps,w=r.Width,h=r.Height,rate=r.Rate;
        string length=F(r.Duration);
        Args.AddRange(["-filter_complex_threads",r.Prefs.Threads.ToString()]);
        int layer=0;var mixes=new List<string>();
        var layers=Layers(p,s,0,s.End,0).Take(4097).ToList();
        if(layers.Count>4096)throw new InvalidDataException("Too many expanded layers.");
        bool gpu=hw&&layers.All(x=>x.Item1.SequenceId==null&&!x.Item1.Adjustment&&x.Item1.Fx.Blend=="normal")&&r.Prefs.CudaLayers&&!r.Alpha&&!s.Clips.Any(c=>c.Fx.Keys.Select(k=>k.Scale).Distinct().Skip(1).Any());
        if(video)lines.Add($"color=black{(r.Alpha?"@0":"")}:s={w}x{h}:r={rate}:d={length},"+(gpu?"format=yuv420p,hwupload_cuda":"format=rgba")+"[v0]");
        if(audio){
            lines.Add($"anullsrc=r={r.Samples}:cl=stereo:d={length}[bed]");mixes.Add("[bed]");
        }
        foreach(var (c,track) in layers){
            if(c.Start>=r.Start+r.Count||c.End<=r.Start)continue;
            var a=p.Source(c);var f=c.Fx;
            bool vis=video&&!track.Hidden&&!track.Audio&&(a?.Video??true);
            bool sound=audio&&!track.Muted&&!c.Freeze&&a?.Audio==true;
            if(!vis&&!sound)continue;
            double local=(double)Math.Max(0,r.Start-c.Start)/fps;
            double pos=(double)Math.Max(0,c.Start-r.Start)/fps;
            double duration=(double)c.Length/fps;
            double part=(double)(Math.Min(c.End,r.Start+r.Count)-Math.Max(c.Start,r.Start))/fps;
            if(c.Adjustment){
                if(vis){
                    lines.Add($"[v{layer}]eq=brightness={F(f.Brightness)}:contrast={F(f.Contrast)}:saturation={F(f.Saturation)}:gamma={F(f.Gamma)}:enable='gte(t,{F(pos)})*lt(t,{F(pos+part)})',format=rgba[v{layer+1}]");
                    layer++;
                }
                continue;
            }
            bool still=a==null||a.Still;
            var path=a?.Path??Path.Combine(Folder,"title"+input+".png");
            if(a==null)Title(path,c.Text,f,w,h);
            double seek=c.Offset+(c.Freeze?0:c.Speed*(c.Reverse?duration-local-part:local));
            double read=still?part+.1:c.Freeze?.5:part*c.Speed+(c.Reverse?0:.15);
            bool cuda=vis&&hw&&r.Prefs.Hardware&&!still&&a?.Codec is "h264" or "hevc" or "av1" or "vp9";
            bool proxy=vis&&r.Preview&&r.Prefs.Proxies&&!still&&File.Exists(Media.CacheFile(a!,r.Prefs,".proxy.mp4"));
            int index=Input(proxy?Media.CacheFile(a!,r.Prefs,".proxy.mp4"):path,seek,read,still,rate,cuda);
            if(vis){
                var v=new List<string>();
                if(c.Freeze&&!still)v.Add("trim=end_frame=1");
                if(c.Reverse&&!still&&!c.Freeze)v.Add("reverse");
                v.Add($"setpts=(PTS-STARTPTS)/{F(still?1:c.Speed)}");
                if(f.Effects.Contains("Optical flow"))v.Add(Effects.Filters["Optical flow"].Replace("{fps}",rate.ToString()));
                v.Add($"fps={rate}:round=near:eof_action=pass");
                v.Add($"tpad=stop_mode=clone:stop_duration={F(part+.1)}");
                v.Add("trim=duration="+F(part));
                if(f.CropX!=0||f.CropY!=0)v.Add($"crop=iw*{F(1-f.CropX/50)}:ih*{F(1-f.CropY/50)}");
                if(f.Left+f.Right+f.Top+f.Bottom>0)
                    v.Add($"crop=w='max(2,iw*{F(1-(f.Left+f.Right)/100)})':h='max(2,ih*{F(1-(f.Top+f.Bottom)/100)})':x=iw*{F(f.Left/100)}:y=ih*{F(f.Top/100)}:exact=1");
                if(f.Framing=="Fill")
                    v.Add($"crop=w='max(2,min(iw,ih*{w}/{h}/sar))':h='max(2,min(ih,iw*{h}/{w}*sar))':exact=1");
                if(f.Framing=="Stretch")v.Add($"setdar={w}/{h}");
                var scale=f.Keys.Count==0?F(f.Scale):"100";
                v.Add($"scale=w='max(2,round(min({w},dar*{h})*({scale})/100))':h='max(2,round(min({h},{w}/dar)*({scale})/100))':eval=frame:flags={(r.Preview?"bilinear":"lanczos")}");
                v.Add("setsar=1");
                if(f.Exposure!=0)v.Add("exposure=exposure="+F(f.Exposure));
                if(f.Temperature!=6500)v.Add("colortemperature=temperature="+F(f.Temperature));
                if(f.Tint!=0)v.Add("colorbalance=gm="+F(f.Tint));
                if(f.Shadows!=0||f.Highlights!=0)v.Add($"curves=master='0/0 0.25/{F(.25+f.Shadows)} 0.75/{F(.75+f.Highlights)} 1/1'");
                if(f.Red!=0||f.Green!=0||f.Blue!=0)v.Add($"curves=r='0/0 0.5/{F(.5+f.Red)} 1/1':g='0/0 0.5/{F(.5+f.Green)} 1/1':b='0/0 0.5/{F(.5+f.Blue)} 1/1'");
                if(f.Lut.Length>0){
                    File.WriteAllText(Path.Combine(Folder,$"grade{index}.cube"),f.Lut);
                    v.Add($"lut3d=file=grade{index}.cube:interp=tetrahedral");
                }
                if(f.Brightness!=0||f.Contrast!=1||f.Saturation!=1||f.Gamma!=1)v.Add($"eq=brightness={F(f.Brightness)}:contrast={F(f.Contrast)}:saturation={F(f.Saturation)}:gamma={F(f.Gamma)}");
                if(f.Softness>0)v.Add("gblur=sigma="+F(f.Softness));
                if(f.Detail>0)v.Add("unsharp=5:5:"+F(f.Detail));
                foreach(string name in f.Effects)if(name!="Optical flow")v.Add(Effects.Filters[name]);
                v.Add("format=rgba");
                if(f.Chroma.Length>0)v.Add("colorkey=0x"+ColorCode(f.Chroma)[1..]+":"+F(f.Tolerance)+":0.08");
                if(f.Luma)v.Add($"format=yuva444p,lumakey=threshold={F(f.LumaTarget)}:tolerance={F(f.Tolerance)}:softness=0.04,format=rgba");
                if(f.Mask!="None"){
                    string dx=$"abs(X/W-0.5)/{F(f.RadiusX)}",dy=$"abs(Y/H-0.5)/{F(f.RadiusY)}";
                    string distance=f.Mask=="Ellipse"?$"hypot({dx},{dy})":$"max({dx},{dy})";
                    string amount=$"clip((1-{distance})/{F(Math.Max(.0001,f.Feather))},0,1)";
                    if(f.Invert)amount="1-"+amount;
                    v.Add($"format=gbrap,geq=r='r(X,Y)':g='g(X,Y)':b='b(X,Y)':a='alpha(X,Y)*({amount})':i=nearest,format=rgba");
                }
                if(f.Rotate!=0)v.Add($"rotate={F(f.Rotate*Math.PI/180)}:ow=rotw(iw*0+{F(f.Rotate*Math.PI/180)}):oh=roth({F(f.Rotate*Math.PI/180)}):c=none");
                if(f.Opacity!=1)v.Add("colorchannelmixer=aa="+F(f.Opacity));
                v.Add($"setpts=PTS-STARTPTS+{F(local)}/TB");
                if(f.In>0&&f.Transition=="Fade")v.Add($"fade=t=in:st=0:d={F(f.In)}:alpha=1");
                if(f.Out>0)v.Add($"fade=t=out:st={F(Math.Max(0,duration-f.Out))}:d={F(f.Out)}:alpha=1");
                v.Add($"setpts=PTS-STARTPTS+{F(pos)}/TB");
                if(f.Keys.Count>0){
                    var zoom=Animation(f,k=>k.Scale,f.Scale,"t+"+F(local-pos),fps);
                    v.Add($"scale=w='max(2,round(iw*({zoom})/100))':h='max(2,round(ih*({zoom})/100))':eval=frame");
                }
                if(gpu)v.Add("format=yuva420p,hwupload_cuda");
                lines.Add($"[{index}:V:0]"+string.Join(',',v)+$"[l{layer}]");
                var clock="t+"+F(local-pos);
                var x=Animation(f,k=>k.X,f.X,clock,fps);var y=Animation(f,k=>k.Y,f.Y,clock,fps);
                string slide=f.In>0?$"*(1-clip(({clock})/{F(f.In)},0,1))":"*0";
                if(f.Transition=="Slide left")x+="+100"+slide;
                if(f.Transition=="Rise")y+="+100"+slide;
                string filter=gpu?"overlay_cuda=":"overlay=format=rgb:";
                string background=$"v{layer}",output=$"v{layer+1}";
                if(f.Blend!="normal"){
                    background=$"matte{layer}";output=$"top{layer}";
                    lines.Add($"color={(f.Blend=="multiply"?"white":"black")}:s={w}x{h}:r={rate}:d={length},format=rgba[{background}]");
                }
                lines.Add($"[{background}][l{layer}]{filter}x='round((W-w)/2+W*({x})/100)':y='round((H-h)/2+H*({y})/100)':eof_action=pass:enable='gte(t,{F(pos-.000001)})*lt(t,{F(pos+part-.000001)})'[{output}]");
                if(f.Blend!="normal")lines.Add($"[v{layer}][{output}]blend=all_mode={f.Blend},format=rgba[v{layer+1}]");
                layer++;
            }
            if(sound){
                int id=proxy?Input(path,seek,read,false,rate,false):index;
                List<string> b=[$"aresample={r.Samples}","aformat=sample_fmts=fltp:channel_layouts=stereo","asetpts=PTS-STARTPTS"];
                if(c.Reverse)b.Add("areverse");
                double speed=c.Speed;
                while(speed<.5){b.Add("atempo=0.5");speed*=2;}
                while(speed>2){b.Add("atempo=2");speed/=2;}
                if(speed!=1)b.Add("atempo="+F(speed));
                if(f.Pitch!=0)b.Add("rubberband=pitch="+F(Math.Pow(2,f.Pitch/12)));
                if(f.HighPass>0)b.Add("highpass=f="+F(f.HighPass));
                if(f.LowPass>0)b.Add("lowpass=f="+F(f.LowPass));
                if(f.Mid!=0)b.Add($"equalizer=f={F(f.MidHz)}:t=q:w={F(f.MidQ)}:g={F(f.Mid)}");
                if(f.DeEss>0)b.Add("deesser=i="+F(f.DeEss));
                if(f.StereoWidth!=1){
                    string same=F((1+f.StereoWidth)/2),other=F((1-f.StereoWidth)/2);
                    b.Add($"pan=stereo|c0={same}*c0+{other}*c1|c1={same}*c1+{other}*c0".Replace("+-","-"));
                }
                if(f.Denoise)b.Add("afftdn=nf=-25");
                if(f.Gate)b.Add("agate");
                if(f.Bass!=0)b.Add("bass=g="+F(f.Bass));
                if(f.Treble!=0)b.Add("treble=g="+F(f.Treble));
                if(f.Compress)b.Add("acompressor=threshold=0.125:ratio=3");
                if(f.Echo)b.Add("aecho=0.8:0.75:160|300:0.32|0.18");
                if(f.Normalize)b.Add("dynaudnorm=f=150:g=5");
                if(f.Pan!=0)b.Add($"pan=stereo|c0={F(Math.Min(1,1-f.Pan))}*c0|c1={F(Math.Min(1,1+f.Pan))}*c1");
                string gain=Animation(f,k=>k.Volume,f.Volume,"t+"+F(local),fps);
                b.Add($"volume='({gain})*{F(track.Gain)}':eval=frame");
                if(f.Limit)b.Add("alimiter=limit=0.96:latency=1");
                b.Add("asetpts=PTS-STARTPTS+"+F(local)+"/TB");
                if(f.In>0)b.Add($"afade=t=in:d={F(f.In)}");
                var fadeOut=Math.Max(f.Out,f.AudioOut);
                if(fadeOut>0)b.Add($"afade=t=out:st={F(Math.Max(0,duration-fadeOut))}:d={F(fadeOut)}");
                b.Add("atrim=duration="+F(part));b.Add("asetpts=PTS-STARTPTS");
                b.Add($"adelay={Math.Round(pos*r.Samples)}S:all=1");
                string tag=$"[a{mixes.Count}]";lines.Add($"[{id}:a:0]"+string.Join(',',b)+tag);mixes.Add(tag);
            }
        }
        if(video)lines.Add($"[v{layer}]"+(gpu?"hwdownload,format=yuv420p,":"")+$"trim=duration={length}[picture]");
        if(audio)lines.Add(string.Concat(mixes)+$"amix=inputs={mixes.Count}:normalize=0:duration=first,atrim=duration={length}[sound]");
        File.WriteAllText(Path.Combine(Folder,"graph.txt"),string.Join(";\n",lines));
        Args.AddRange([Media.GraphOption,"graph.txt"]);
        if(video)Args.AddRange(["-map","[picture]"]);
        if(audio)Args.AddRange(["-map","[sound]"]);
        Args.AddRange(["-t",length]);
    }
}
