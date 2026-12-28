using Microsoft.Win32;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor:Window
{
    public Project P=new();
    Sequence S=>P.Seq;
    public int Head;
    public int? InPoint,OutPoint;
    public Clip? Selected;
    readonly List<Project> undo=[],redo=[];
    readonly Preferences prefs;
    readonly Timeline timeline;
    readonly string settings=Path.Combine(Disk.Home,"preferences.json");
    readonly string recovery=Path.Combine(Disk.Home,"Recovery.swisscut");
    string? current;
    bool dirty,playing,quiet;
    int revision,savedRevision;
    readonly Image monitor=new(){Stretch=Stretch.Uniform};
    readonly TextBlock clock=T("",12,"Ink",true),total=T("",12,"Muted"),status=T("Ready",12,"Muted"),projectName=T("",14,"Ink",true),monitorName=T("Program",13,"Ink",true),format=T("",11,"Muted");
    readonly Border inspect=new(),bin=new();
    readonly ScrollViewer scroll;
    readonly Button playButton;
    readonly Button undoBtn,redoBtn;
    readonly CheckBox snapping,ripple;
    readonly FrameworkElement welcome;
    readonly ComboBox resolution;
    readonly Grid preview=new(){Background=Brushes.Black};
    readonly DispatcherTimer autosave=new(){Interval=TimeSpan.FromSeconds(15)};
    CancellationTokenSource playback=new();
    Asset? source;
    int sourceFrame;
    Window? full;
    readonly FrameCache frames=new(144L*1024*1024);
    public Editor(string? file=null,bool test=false){
        try{prefs=Disk.Read<Preferences>(settings);}catch{prefs=new();}
        Theme(prefs.Light);Decorate(this,prefs.Light);
        Title="SwissCut";Width=1480;Height=910;MinWidth=1030;MinHeight=674;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;WindowState=WindowState.Maximized;
        FontSize=13;AllowDrop=true;Drop+=async (_,ev)=>{if(ev.Data.GetData(DataFormats.FileDrop) is string[] paths)await Import(paths);};
        timeline=new(this){AllowDrop=true};scroll=new ScrollViewer{Content=timeline,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};timeline.Host=scroll;
        timeline.HorizontalAlignment=HorizontalAlignment.Left;timeline.VerticalAlignment=VerticalAlignment.Top;
        scroll.ScrollChanged+=(_,ev)=>{if(ev.ViewportWidthChange!=0||ev.ViewportHeightChange!=0)timeline.Resize();else timeline.InvalidateVisual();};scroll.SizeChanged+=(_,_)=>timeline.Resize();
        Button Pop(string title,Func<IEnumerable<(string,Action)>> entries){
            Button? button=null;button=Btn(title,()=>Menu(button!,entries()),"","Panel");return button;
        }
        var files=Pop("File",FileItems);
        var edit=Pop("Edit",()=>[("Undo       Ctrl+Z",()=>Undo(false)),("Redo       Ctrl+Y",()=>Undo(true)),("Split       S",Split),("Duplicate       Ctrl+D",Duplicate),("Copy style",Copy),("Paste style",Paste),("Delete       Del",Delete),("Lift range",()=>RangeEdit("lift")),("Ripple delete range",()=>RangeEdit("extract")),("Keep only range",()=>RangeEdit("keep")),("Silence range",()=>RangeEdit("mute")),("Inspect audio mix…",MixView),("Preferences",Settings)]);
        var seq=Pop("Sequence",Sequences);
        var toolbar=Dock(projectName,Row(new Image{Source=new BitmapImage(new Uri("pack://application:,,,/Assets/SwissCut.png")),Width=32,Margin=new(6,0,2,0)},T("SwissCut",16,"Ink",true),files,edit,seq,Pop("AI",AiMenu)),Row(Glyph("\uE713",Settings,"Preferences"),Glyph("\uE74E",()=>Save(false),"Save project  ·  Ctrl+S"),Btn("Queue",QueueWindow,"Background exports","Panel"),Btn("  Export   ↗  ",ExportDialog,"Ctrl+E","Accent")));
        projectName.HorizontalAlignment=HorizontalAlignment.Center;
        resolution=Pick(new[]{270,360,540,720,1080,1440,2160},prefs.Preview,v=>{prefs.Preview=v;Store();RefreshFrame();});
        resolution.Width=76;
        var head=Dock(format,monitorName,Row(T("Preview",11,"Muted"),resolution));
        format.HorizontalAlignment=HorizontalAlignment.Center;
        welcome=Col(T("Program monitor",17,"Muted",true),T("Add a clip to the timeline to begin",12,"Muted"));
        welcome.HorizontalAlignment=HorizontalAlignment.Center;welcome.VerticalAlignment=VerticalAlignment.Center;
        preview.Children.Add(monitor);preview.Children.Add(welcome);
        playButton=Glyph("\uE768",Play,"Play / pause   Space","Field");
        var mute=Glyph("\uE767",()=>{},"Mute preview");
        mute.Click+=(_,_)=>{quiet=!quiet;mute.Content=quiet?"\uE74F":"\uE767";if(playing){Stop();Play();}};
        var transport=Row(Glyph("\uE892",()=>Step(-1),"Previous frame"),playButton,Glyph("\uE893",()=>Step(1),"Next frame"));
        transport.HorizontalAlignment=HorizontalAlignment.Center;
        clock.FontFamily=total.FontFamily=new FontFamily("Consolas");
        var time=Row(clock,total);
        var controls=Dock(transport,time,Row(mute,Glyph("\uE740",Fullscreen,"Full screen  ·  F11")));
        controls.SizeChanged+=(_,_)=>total.Visibility=controls.ActualWidth>480?Visibility.Visible:Visibility.Collapsed;
        var viewer=Box(Dock(preview,top:head,bottom:controls),"Panel",6);
        undoBtn=Glyph("\uE7A7",()=>Undo(false),"Undo");redoBtn=Glyph("\uE7A6",()=>Undo(true),"Redo");
        snapping=Check("Snap",true,b=>timeline.Snap=b);ripple=Check("Ripple",false,b=>timeline.Ripple=b);
        var tools=Row(Pop("+ Track",()=>[("Video track",()=>Change(()=>S.AddTrack(false))),("Audio track",()=>Change(()=>S.AddTrack(true)))]),
            undoBtn,redoBtn,Glyph("\uE8C6",Split,"Split at playhead  ·  S"),Glyph("\uE74D",Delete,"Delete clip"),
            Glyph("\uE8C8",Duplicate,"Duplicate  ·  Ctrl+D"),Glyph("\uE7C1",()=>Marker(Head),"Add / remove marker  ·  M"),
            snapping,ripple,Btn("In",()=>Mark(true),"I","Panel"),Btn("Out",()=>Mark(false),"O","Panel"),Btn("Clear",ClearRange,"Clear export range","Panel"),Btn("Mixer",Mixer,"","Panel"));
        void Zoom(double ratio){timeline.Zoom=Math.Clamp(timeline.Zoom*ratio,.001,2000);timeline.Resize();timeline.Follow();}
        var timelineBar=Dock(new Border(),tools,Row(Glyph("\uE71F",()=>Zoom(.75),"Zoom out"),Glyph("\uE71E",()=>Zoom(1.333),"Zoom in"),Btn("Fit",timeline.Fit,"Fit timeline","Panel")));
        var tracks=Dock(scroll,top:Box(timelineBar,"Panel",3));
        GridSplitter Divider(bool horizontal=false){
            var splitter=new GridSplitter{ResizeDirection=horizontal?GridResizeDirection.Rows:GridResizeDirection.Columns,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
            splitter.SetResourceReference(BackgroundProperty,"Base");return splitter;
        }
        var workspace=new Grid();
        foreach(var (value,min) in new[]{(300,225),(5,5),(0,330),(5,5),(323,248)})workspace.ColumnDefinitions.Add(new(){Width=value==0?new(1,GridUnitType.Star):new(value),MinWidth=min});
        var panels=new UIElement[]{Box(bin,"Panel",7),Divider(),viewer,Divider(),Box(inspect,"Panel",7)};
        for(int i=0;i<panels.Length;i++){Grid.SetColumn(panels[i],i);workspace.Children.Add(panels[i]);}
        var body=new Grid{Margin=new(0,5,0,0)};
        body.RowDefinitions.Add(new(){Height=new(1.48,GridUnitType.Star),MinHeight=260});body.RowDefinitions.Add(new(){Height=new(5)});body.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star),MinHeight=185});
        var split=Divider(true);Grid.SetRow(split,1);Grid.SetRow(tracks,2);
        body.Children.Add(workspace);body.Children.Add(split);body.Children.Add(tracks);
        Content=Dock(body,top:Box(toolbar,"Panel",6),bottom:Box(status,"Base",2));
        PreviewKeyDown+=Keys;
        Loaded+=(_,_)=>{
            if(test){Refresh();return;}
            if(File.Exists(recovery)&&Ask("Open the last automatically saved session?"))Open(recovery,true);
            else if(file!=null)Open(file);else Refresh();
            autosave.Start();
        };
        autosave.Tick+=(_,_)=>{if(dirty&&savedRevision!=revision){Disk.Write(recovery,P);savedRevision=revision;Say("Recovery copy saved locally");}};
        Closing+=(_,ev)=>{
            if(test){Stop();return;}
            if(jobs.Any(j=>!j.Done)&&!Ask("Cancel all pending exports and close SwissCut?")){ev.Cancel=true;return;}
            if(!Confirm()){ev.Cancel=true;return;}
            foreach(var j in jobs)j.Cancel.Cancel();Stop();lifetime.Cancel();autosave.Stop();Store();
            if(File.Exists(recovery))File.Delete(recovery);
        };
    }
    void Store()=>Disk.Write(settings,prefs);
    void Say(string s){status.Text=s;status.ToolTip=s;}
    bool Ask(string text)=>MessageBox.Show(this,text,"SwissCut",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
    void Warn(string s)=>MessageBox.Show(this,s,"SwissCut",MessageBoxButton.OK,MessageBoxImage.Warning);
    public void Change(Action edit){var prev=Disk.Clone(P);try{edit();Commit(prev);}catch{P=prev;Refresh();throw;}}
    public void Commit(Project previous){
        undo.Add(previous);if(undo.Count>100)undo.RemoveAt(0);redo.Clear();dirty=true;revision++;Refresh();
    }
    void Undo(bool forward){
        var from=forward?redo:undo;if(from.Count==0)return;
        (forward?undo:redo).Add(P);P=from[^1];from.RemoveAt(from.Count-1);dirty=true;revision++;Refresh();
    }
    void Refresh(){
        Selected=S.Clips.FirstOrDefault(c=>c.Id==Selected?.Id);
        undoBtn.IsEnabled=undo.Count>0;redoBtn.IsEnabled=redo.Count>0;
        projectName.Text=(current==null?"Untitled":Path.GetFileNameWithoutExtension(current))+(dirty?"  •":"")+"     /     "+S.Name;
        Title="SwissCut   —   "+projectName.Text;
        timeline.Resize();Library();Inspector();RefreshFrame();
    }
    public void Select(Clip? c){Selected=c;Inspector();timeline.InvalidateVisual();if(source!=null)Seek(Head);}
    bool Editable()=>Selected!=null&&!S.Tracks[Selected.Lane].Locked;
    void Split(){
        var c=Editable()&&Selected!.Start<Head&&Selected.End>Head?Selected:S.Clips.Where(c=>c.Start<Head&&c.End>Head&&!S.Tracks[c.Lane].Locked).MinBy(c=>c.Lane);
        if(c!=null)Change(()=>Selected=S.Split(c,Head));else Say("Position the playhead inside an unlocked clip.");
    }
    void Delete(){
        if(!Editable())return;var c=Selected!;
        Change(()=>{S.Clips.Remove(c);if(timeline.Ripple)foreach(var b in S.Clips.Where(k=>k.Lane==c.Lane&&k.Start>=c.End))b.Start-=c.Length;Selected=null;});
    }
    void Duplicate(){
        if(!Editable())return;var c=Disk.Clone(Selected!);c.Id=Guid.NewGuid();c.Start=c.End;c.Group=null;
        Change(()=>{S.Clips.Add(c);Selected=c;Head=c.Start;});timeline.Follow();
    }
    Style? copied;
    void Copy(){if(Selected!=null){copied=Disk.Clone(Selected.Fx);Say("Clip attributes copied");}}
    void Paste(){if(Editable()&&copied!=null)Change(()=>Selected!.Fx=Disk.Clone(copied));}
    public void ClipMenu(FrameworkElement target){
        var menu=new ContextMenu{PlacementTarget=target};
        foreach(var (name,act) in new (string,Action)[]{("Split at playhead",Split),("Freeze frame here",Freeze),("Duplicate",Duplicate),("Copy attributes",Copy),("Paste attributes",Paste),("Delete",Delete)}){
            var item=new MenuItem{Header=name};item.Click+=(_,_)=>act();menu.Items.Add(item);
        }
        MoreTools(menu);menu.IsOpen=true;
    }
    void Freeze(){
        if(!Editable()||P.Source(Selected!) is not {Video:true,Still:false}||Head<Selected!.Start||Head>=Selected.End)return;
        var c=Disk.Clone(Selected);c.Id=Guid.NewGuid();c.Offset+=c.Speed*(c.Reverse?c.End-Head-1:Head-c.Start)/S.Fps;
        c.Freeze=true;c.Start=Head;c.Length=3*S.Fps;c.Lane=0;
        Change(()=>{S.AddTrack(false);S.Clips.Add(c);Selected=c;});
    }
    public void Marker(int f){Change(()=>{if(S.Marks.RemoveAll(m=>m.Frame==f)==0)S.Marks.Add(new(f,(S.Marks.Count+1).ToString()));});}
    void RangeEdit(string mode){
        if(InPoint==null||OutPoint==null){Say("Set In and Out first with I and O.");return;}
        int start=InPoint.Value,end=OutPoint.Value;
        Stop();
        Change(()=>{S.EditRange(start,end,mode);Head=mode=="keep"?0:Math.Min(start,Math.Max(0,S.End-1));Selected=null;ClearRange();});
    }
    void Mark(bool first){if(first)InPoint=Head;else OutPoint=Head+1;timeline.InvalidateVisual();Say($"Range   {InPoint??0} – {OutPoint??S.End}   (exclusive end)");}
    void ClearRange(){InPoint=OutPoint=null;timeline.InvalidateVisual();}
    void Stop(){playing=false;playback.Cancel();playButton.Content="\uE768";}
    public void Seek(int frame){Head=Math.Max(frame,0);source=null;RefreshFrame();timeline.InvalidateVisual();}
    void Step(int n){if(source==null){Seek(Math.Clamp(Head+n,0,Math.Max(0,S.End-1)));timeline.Follow();}else{sourceFrame=Math.Clamp(sourceFrame+n,0,(int)(source.Seconds*S.Fps)-1);RefreshFrame();}}
    void Play(){if(playing){Stop();return;}if(source==null&&Head>=S.End-1)Head=0;else if(source!=null&&sourceFrame>=source.Seconds*S.Fps-1)sourceFrame=0;RefreshFrame(true);}
    async void RefreshFrame(bool run=false){
        Stop();playback=new();var ct=playback.Token;
        int f=source==null?Head:sourceFrame;
        int end=source==null?S.End:Math.Max(1,(int)Math.Round(source.Seconds*S.Fps));
        clock.Text=TC(f,S.Fps);total.Text="/ "+TC(end,S.Fps);
        format.Text=$"{S.Width} × {S.Height}   {S.Fps} fps";
        frames.Reset($"{revision}/{P.Index}/{source?.Id}/{prefs.Preview}/{prefs.Hardware}/{prefs.CudaLayers}/{prefs.Proxies}");
        monitorName.Text=source==null?"Program":"Source";
        welcome.Visibility=end==0?Visibility.Visible:Visibility.Collapsed;
        if(f>=end){monitor.Source=null;return;}
        if(!run&&frames.Get(f) is BitmapSource cached){monitor.Source=cached;return;}
        playing=run;playButton.Content=run?"\uE769":"\uE768";
        try{
            if(!run)await Task.Delay(55,ct);
            var project=Disk.Clone(P);
            if(source!=null){
                project.Seq.Clips=[new Clip{AssetId=source.Id,Length=end}];project.Seq.Tracks=[new("Source")];
                if(source.Video){project.Seq.Width=source.W;project.Seq.Height=source.H;}
            }
            var seq=project.Seq;
            double scale=Math.Min(1,(double)prefs.Preview/Math.Max(seq.Height,seq.Width*9/16));
            int width=Math.Max(2,(int)Math.Round(seq.Width*scale/2)*2),height=Math.Max(2,(int)Math.Round(seq.Height*scale/2)*2);
            var r=new Render(project,Disk.Clone(prefs),f,run?end-f:1,width,height,seq.Fps,Preview:true);
            await Task.Run(()=>Playback.Show(r,run,!quiet,(bmp,position)=>{
                Dispatcher.Invoke(()=>{if(ct.IsCancellationRequested)return;monitor.Source=bmp;frames.Put(position,bmp);
                    if(source==null){Head=position;timeline.Follow();}else sourceFrame=position;
                    clock.Text=TC(position,seq.Fps);});
            },ct),ct);
        }catch(Exception ex){if(!ct.IsCancellationRequested){monitor.Source=null;Say("Preview   "+ex.Message);}}
        finally{if(!ct.IsCancellationRequested){playing=false;playButton.Content="\uE768";}}
    }
    void Fullscreen(){
        if(full!=null){full.Close();return;}
        var image=new Image();image.SetBinding(Image.SourceProperty,new System.Windows.Data.Binding("Source"){Source=monitor});
        full=new Window{WindowStyle=WindowStyle.None,WindowState=WindowState.Maximized,Background=Brushes.Black,Content=image,Owner=this};
        full.KeyDown+=(_,ev)=>{if(ev.Key is System.Windows.Input.Key.Escape or System.Windows.Input.Key.F11)full.Close();else if(ev.Key==System.Windows.Input.Key.Space)Play();};
        full.MouseDown+=(_,_)=>full.Close();full.Closed+=(_,_)=>full=null;full.Show();
    }
}
