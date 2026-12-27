using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Threading;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    sealed class Item(Job job)
    {
        public Job Job=job;
        public CancellationTokenSource Cancel=new();
        public string State="Waiting";
        public bool Done;
        public double Progress;
    }
    readonly List<Item> jobs=[];
    readonly SemaphoreSlim encoder=new(1);
    Window? queueWindow;
    void QueueWindow(){
        if(queueWindow!=null){queueWindow.Activate();return;}
        var body=Col();var win=queueWindow=Dialog(this,"Export queue",Scroll(body),530,420);
        var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
        void Update(){
            body.Children.Clear();
            if(jobs.Count==0)body.Children.Add(Note("No exports in this session."));
            foreach(var item in jobs.AsEnumerable().Reverse()){
                var text=Heading(Path.GetFileName(item.Job.Destination));text.ToolTip=item.Job.Destination;
                body.Children.Add(item.Done?text:Dock(text,right:Btn("Cancel",()=>item.Cancel.Cancel())));
                body.Children.Add(new ProgressBar{Maximum=1,Value=item.Progress,Height=4,Foreground=B("Accent"),Background=B("Field")});
                body.Children.Add(Note(item.State));
            }
        }
        win.Closed+=(_,_)=>{poll.Stop();queueWindow=null;};
        poll.Tick+=(_,_)=>Update();Update();poll.Start();win.Show();
    }
    async void Enqueue(Job job){
        var item=new Item(job);jobs.Add(item);QueueWindow();
        try{
            await encoder.WaitAsync(item.Cancel.Token);
            try{
                item.State="Rendering…";var timer=Stopwatch.StartNew();
                await Task.Run(()=>job.Execute(progress=>{
                    item.Progress=progress;
                    double eta=timer.Elapsed.TotalSeconds*(1-progress)/Math.Max(progress,.0001);
                    item.State=$"{progress:P1}    ·    {eta:0} s remaining";
                },item.Cancel.Token));
                item.State="Completed   "+(job.Format==EncodingOption.Options[^1]?Path.Combine(Path.GetDirectoryName(job.Destination)!,Path.GetFileNameWithoutExtension(job.Destination)+" frames"):job.Destination);
            }finally{encoder.Release();}
        }catch(Exception ex){item.State=item.Cancel.IsCancellationRequested?"Cancelled":"Export failed   "+ex.Message;}
        item.Done=true;Say(item.State);
    }
    void ExportDialog(){
        Stop();if(S.End==0){Warn("Add clips before exporting.");return;}
        var w=Field(""+S.Width);var h=Field(""+S.Height);var fps=Field(""+S.Fps);var rate=Field("18");var mb=Field("20");var kb=Field("192");
        var opts=EncodingOption.Options.Concat(Delivery.Photos).ToArray();
        var fmt=Pick(opts,Delivery.Default(P));var mode=Pick(new[]{"Quality","VBR","CBR"},"Quality");
        var hz=Pick(new[]{44100,48000,96000},48000);
        var from=Field(""+(InPoint??0));var to=Field(""+(OutPoint??S.End));
        var note=Note("");var estimate=Note("");
        var presets=new Dictionary<string,(int W,int H,int Rate,int Index,int Quality)>{
            ["Match sequence"]=(S.Width,S.Height,S.Fps,0,18),["720p"]=(1280,720,30,0,19),["YouTube   ·   1080p"]=(1920,1080,30,0,18),
            ["Shorts / Reels / TikTok"]=(1080,1920,30,0,18),["Discord"]=(1280,720,30,0,25),["Steam trailer"]=(1920,1080,60,0,17),
            ["1440p"]=(2560,1440,60,0,18),["4K UHD"]=(3840,2160,60,1,18),["8K UHD"]=(7680,4320,30,2,18),
            ["Cinema 2.39"]=(2048,858,24,0,16),["Master   ·   ProRes"]=(S.Width,S.Height,S.Fps,8,16),["Archive   ·   FFV1"]=(S.Width,S.Height,S.Fps,11,16)};
        var preset=Pick(presets.Keys,"Match sequence",name=>{
            var p=presets[name];w.Text=""+p.W;h.Text=""+p.H;fps.Text=""+p.Rate;fmt.SelectedIndex=p.Index;rate.Text=""+p.Quality;mode.SelectedIndex=0;
        });
        void Update(){
            var opt=(EncodingOption)fmt.SelectedItem;
            bool adjustable=opt.Ext=="mp4"||opt.Ext=="webm";
            w.IsEnabled=h.IsEnabled=fps.IsEnabled=opt.Video!=null;mode.IsEnabled=adjustable;
            rate.IsEnabled=adjustable&&mode.SelectedIndex==0;mb.IsEnabled=adjustable&&!rate.IsEnabled;
            hz.IsEnabled=opt.Audio!=null&&opt.Audio!="libopus";kb.IsEnabled=opt.Audio is "aac" or "libmp3lame" or "libopus" or "libvorbis";
            note.Text=(opt.Gpu?"Requires compatible hardware. Select CPU if the encoder is unavailable. ":"")+(opt.Pixel.Contains("yuva")?"Transparent background. ":"")+(opt.Audio=="libopus"?"Opus uses 48 kHz.":"");
            if(Delivery.Photos.Contains(opt))note.Text="Saves the frame at the playhead. PNG and WebP preserve transparency.";
            else if(opt.Ext=="png")note.Text="Writes an RGBA sequence to a new folder named after the selected file with ‘ frames’ appended.";
            estimate.Text=mb.IsEnabled&&int.TryParse(mb.Text,out var m)&&int.TryParse(kb.Text,out var k)&&int.TryParse(from.Text,out var start)&&int.TryParse(to.Text,out var end)?$"Target size   ≈ {Math.Max(0,end-start)*(m+k/1000.0)/S.Fps/8:0.0} MB":"Size depends on picture complexity and encoding.";
        }
        fmt.SelectionChanged+=(_,_)=>Update();mode.SelectionChanged+=(_,_)=>Update();
        foreach(var field in new[]{mb,kb,from,to})field.TextChanged+=(_,_)=>Update();Update();
        var panel=Col(Heading("Delivery"),Pair("Preset",preset),Pair("Codec",fmt),note,
            Heading("Picture"),Pair("Width × height",Even(w,h)),Pair("Frames / sec",fps),Pair("Rate control",mode),Pair("Quality · lower is better",rate,155),Pair("Video Mb/s",mb),
            Heading("Audio"),Pair("Sample rate",hz),Pair("Audio kb/s",kb),Heading("Range in timeline frames"),Pair("First / end¹",Even(from,to)),Note("¹ End frame is excluded."),estimate);
        var go=Btn("Choose destination and queue…",()=>{},"","Accent");
        var win=Dialog(this,"Export",Dock(Scroll(panel),bottom:go),485,745);
        go.Click+=async (_,_)=>{
            var opt=(EncodingOption)fmt.SelectedItem;
            if(opt.Gpu){
                panel.IsEnabled=go.IsEnabled=false;note.Text="Checking "+opt.Title+"…";
                bool available=await Capabilities.Available(opt);
                if(!win.IsLoaded)return;
                panel.IsEnabled=go.IsEnabled=true;
                if(!available){note.Text="This encoder failed its hardware test. Choose a CPU codec or another GPU.";return;}
                Update();
            }
            int start=Int(from,0,S.End-1),end=Int(to,start+1,S.End);
            int width=Int(w,2),height=Int(h,2);
            if(opt.Video!=null&&(width%2!=0||height%2!=0))throw new ArgumentException("Use even dimensions for video.");
            var r=new Render(Disk.Clone(P),Disk.Clone(prefs),start,end-start,width,height,Int(fps),(int)hz.SelectedItem,Alpha:opt.Pixel.Contains("yuva"));
            if(Delivery.Photos.Contains(opt))r=r with{Start=Math.Clamp(Head,0,S.End-1),Count=1};
            var first=P.Media.FirstOrDefault()?.Path;
            string dir=Path.GetDirectoryName(current??first)??prefs.Projects;
            var d=new SaveFileDialog{Filter=$"{opt.Title}|*.{opt.Ext}",InitialDirectory=dir,FileName=Delivery.Unused(dir,Path.GetFileNameWithoutExtension(current??first??"Untitled"),opt.Ext),OverwritePrompt=false};
            if(d.ShowDialog(win)!=true)return;
            if(File.Exists(d.FileName)||!d.FileName.EndsWith("."+opt.Ext,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an unused ."+opt.Ext+" filename.");
            var job=new Job(r,opt,d.FileName,(string)mode.SelectedItem,rate.IsEnabled?Int(rate,0,51):18,mb.IsEnabled?Int(mb):20,kb.IsEnabled?Int(kb):192);
            win.Close();Enqueue(job);
        };win.ShowDialog();
    }
}
