namespace SwissCut;
public record EncodingOption(string Title,string Ext,string? Video,string? Audio,string Pixel="yuv420p")
{
    public override string ToString()=>Title;
    public bool Gpu=>Video?.EndsWith("_nvenc")==true||Video?.EndsWith("_amf")==true||Video?.EndsWith("_qsv")==true;
    public static EncodingOption[] Options=[
        new("H.264  ·  CPU","mp4","libx264","aac"),
        new("H.264  ·  NVIDIA","mp4","h264_nvenc","aac"),
        new("HEVC  ·  NVIDIA","mp4","hevc_nvenc","aac"),
        new("AV1  ·  NVIDIA","mp4","av1_nvenc","aac"),
        new("HEVC  ·  CPU","mp4","libx265","aac"),
        new("H.264  ·  Intel","mp4","h264_qsv","aac"),
        new("H.264  ·  AMD","mp4","h264_amf","aac"),
        new("VP9  ·  WebM","webm","libvpx-vp9","libopus"),
        new("ProRes 422 HQ","mov","prores_ks","pcm_s24le","yuv422p10le"),
        new("ProRes 4444  ·  Alpha","mov","prores_ks","pcm_s24le","yuva444p10le"),
        new("DNxHR HQ","mov","dnxhd","pcm_s24le","yuv422p"),
        new("Lossless FFV1","mkv","ffv1","flac","bgra"),
        new("GIF","gif","gif",null,"rgb8"),
        new("WAV","wav",null,"pcm_s24le"),new("FLAC","flac",null,"flac"),
        new("MP3","mp3",null,"libmp3lame"),new("AAC","m4a",null,"aac"),
        new("Opus","opus",null,"libopus"),new("Vorbis","ogg",null,"libvorbis"),
        new("PNG sequence  ·  Alpha","png","png",null,"rgba")
    ];
}
public record Job(Render R,EncodingOption Format,string Destination,string Mode="Quality",int Quality=18,int Mbps=20,int Kbps=192)
{
    public async Task Execute(Action<double> progress,CancellationToken ct)
    {
        var opt=Format;
        if(Delivery.Photos.Contains(opt)){await Delivery.Photo(R,opt,Destination,ct);progress(1);return;}
        if(opt.Video=="png"){await Images(progress,ct);return;}
        if(File.Exists(Destination))throw new IOException("Choose a new filename. Existing files are protected.");
        if(R.Project.Media.Any(a=>StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(a.Path),Path.GetFullPath(Destination))))throw new IOException("Source path is protected.");
        string tmp=Path.Combine(Path.GetDirectoryName(Destination)!,".swisscut-"+Guid.NewGuid()+"."+opt.Ext);
        try{
            async Task Encode(bool hw){
                var render=R;
                if(opt.Pixel!="yuv420p"&&R.Prefs.CudaLayers){
                    var prefs=Disk.Clone(R.Prefs);prefs.CudaLayers=false;render=R with{Prefs=prefs};
                }
                using var g=new Graph(render,opt.Video!=null,opt.Audio!=null,hw);
                var args=g.Args;
                if(opt.Video is string codec){
                    args.AddRange(["-c:v",codec,"-pix_fmt",opt.Pixel,"-threads",R.Prefs.Threads.ToString()]);
                    if(codec=="prores_ks")args.AddRange(["-profile:v",R.Alpha?"4":"3"]);
                    if(codec=="dnxhd")args.AddRange(["-profile:v","dnxhr_hq"]);
                    if(opt.Ext is "mp4" or "webm"){
                        if(codec.EndsWith("_nvenc"))args.AddRange(["-preset","p5"]);
                        if(Mode=="Quality"){
                            if(codec.EndsWith("_nvenc"))args.AddRange(["-rc","vbr","-cq",Quality.ToString(),"-b:v","0"]);
                            else if(codec.EndsWith("_qsv"))args.AddRange(["-global_quality",Quality.ToString()]);
                            else if(codec.EndsWith("_amf"))args.AddRange(["-rc","cqp","-qp_i",Quality.ToString(),"-qp_p",Quality.ToString()]);
                            else {args.AddRange(["-crf",Quality.ToString()]);if(opt.Ext=="webm")args.AddRange(["-b:v","0"]);}
                        }else{
                            args.AddRange(["-b:v",Mbps+"M","-maxrate",(Mode=="CBR"?Mbps:2*Mbps)+"M","-bufsize",2*Mbps+"M"]);
                            if(Mode=="CBR"){
                                args.AddRange(["-minrate",Mbps+"M"]);
                                if(codec.EndsWith("_nvenc"))args.AddRange(["-rc","cbr"]);
                                if(codec=="libx264")args.AddRange(["-x264-params","nal-hrd=cbr"]);
                            }
                        }
                        if(opt.Ext=="mp4")args.AddRange(["-movflags","+faststart"]);
                    }
                }
                if(opt.Audio is string ac){
                    args.AddRange(["-c:a",ac,"-ar",(ac=="libopus"?48000:R.Samples).ToString()]);
                    if(ac!="flac"&&!ac.StartsWith("pcm"))args.AddRange(["-b:a",Kbps+"k"]);
                }
                args.AddRange(["-progress","pipe:1","-nostats",tmp]);
                await Media.Run(args,ct:ct,dir:g.Folder,line:s=>{
                    if(s.StartsWith("out_time_us=")&&long.TryParse(s[12..],out var us))progress(Math.Clamp(us/1e6/R.Duration,0,.999));
                });
            }
            bool hw=R.Prefs.Hardware||R.Prefs.CudaLayers;
            try{await Encode(hw);}catch(IOException)when(hw&&!ct.IsCancellationRequested){File.Delete(tmp);await Encode(false);}
            var info=await Media.Probe(tmp,ct);
            if(opt.Video!=null&&(info.W!=R.Width||info.H!=R.Height)||opt.Audio!=null&&!info.Audio||Math.Abs(info.Seconds-R.Duration)>Math.Max(.25,2.0/R.Rate))throw new InvalidDataException("Export failed duration or stream validation.");
            ct.ThrowIfCancellationRequested();File.Move(tmp,Destination);progress(1);
        }finally{File.Delete(tmp);}
    }
    async Task Images(Action<double> progress,CancellationToken ct){
        var folder=Path.Combine(Path.GetDirectoryName(Destination)!,Path.GetFileNameWithoutExtension(Destination)+" frames");
        if(Directory.Exists(folder))throw new IOException("The frame folder already exists. Pick a different name.");
        var temp=folder+"."+Guid.NewGuid().ToString("N");Directory.CreateDirectory(temp);
        try{
            using var graph=new Graph(R with{Alpha=true},true,false);
            await Media.Run([..graph.Args,"-c:v","png","-pix_fmt","rgba","-threads",R.Prefs.Threads.ToString(),"-progress","pipe:1",Path.Combine(temp,"frame-%08d.png")],ct:ct,dir:graph.Folder,line:s=>{
                if(s.StartsWith("frame=")&&int.TryParse(s[6..],out int frame))progress(Math.Min(.999,frame/R.Duration/R.Rate));
            });
            ct.ThrowIfCancellationRequested();
            int n=Directory.EnumerateFiles(temp,"frame-*.png").Count();
            if(n==0||Math.Abs(n-R.Duration*R.Rate)>1)throw new IOException("Unexpected number of exported frames.");
            Directory.Move(temp,folder);progress(1);
        }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
}
