using Microsoft.Win32;
using System.Windows.Media.Imaging;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    public readonly Dictionary<Guid,BitmapImage> Thumbs=[],Waves=[];
    readonly SemaphoreSlim loading=new(3),proxyQueue=new(1);
    readonly CancellationTokenSource lifetime=new();
    int libraryTab;
    string query="";
    static readonly string[] tabs=["Media","Titles","Effects"];
    static FrameworkElement Tabs(string[] names,int current,Action<int> change){
        return Even(names.Select((n,i)=>{
            var b=Btn(n,()=>change(i),"",i==current?"Field":"Panel");b.Padding=new(3,6,3,6);b.FontWeight=FontWeights.SemiBold;
            if(i!=current)b.SetResourceReference(ForegroundProperty,"Muted");
            return (UIElement)new Border{Child=b,BorderThickness=new(0,0,0,2),BorderBrush=i==current?B("Accent"):Brushes.Transparent};
        }).ToArray());
    }
    void Browse(){
        var d=new OpenFileDialog{Multiselect=true,Title="Import media",Filter="Media|*.mp4;*.mov;*.mkv;*.avi;*.webm;*.mpeg;*.mpg;*.m4v;*.mts;*.mxf;*.mp3;*.m4a;*.aac;*.wav;*.ogg;*.opus;*.flac;*.png;*.jpeg;*.jpg;*.bmp;*.tif;*.tiff;*.webp;*.exr;*.gif|All files|*.*"};
        if(d.ShowDialog(this)==true)_=Import(d.FileNames);
    }
    async Task Import(string[] files){
        var original=P;var errors=new List<string>();var result=new List<Asset>();
        var paths=files.Distinct(StringComparer.OrdinalIgnoreCase).Where(f=>P.Media.All(a=>!a.Path.Equals(f,StringComparison.OrdinalIgnoreCase))).ToArray();
        Say($"Reading {paths.Length} files…");
        await Parallel.ForEachAsync(paths,new ParallelOptions{MaxDegreeOfParallelism=4},async (path,ct)=>{
            try{var a=await Media.Probe(path,lifetime.Token);lock(result)result.Add(a);}
            catch(Exception ex){lock(errors)errors.Add(Path.GetFileName(path)+"  "+ex.Message);}
        });
        if(P!=original)return;
        if(result.Count>0){
            libraryTab=0;query="";result.Sort((a,b)=>Array.IndexOf(paths,a.Path).CompareTo(Array.IndexOf(paths,b.Path)));
            Change(()=>P.Media.AddRange(result));foreach(var a in result)LoadArt(a);
        }
        Say($"{result.Count} imported   ·   {P.Media.Count} items in project");
        if(errors.Count!=0)Warn(string.Join("\n",errors.Take(5)));
    }
    readonly Dictionary<Guid,Image> posters=[];
    async void LoadArt(Asset a){
        if(!File.Exists(a.Path))return;
        try{
            await loading.WaitAsync(lifetime.Token);
            try{
                if(a.Video)Thumbs[a.Id]=await Media.Thumb(a,prefs,false,lifetime.Token);
                if(a.Audio)Waves[a.Id]=await Media.Thumb(a,prefs,true,lifetime.Token);
                if(posters.TryGetValue(a.Id,out var img))img.Source=Thumbs.GetValueOrDefault(a.Id)??Waves.GetValueOrDefault(a.Id);
                timeline.InvalidateVisual();
            }finally{loading.Release();}
            if(prefs.Proxies&&a.Video&&!a.Still&&(a.W>960||a.H>540)){
                await proxyQueue.WaitAsync(lifetime.Token);try{await Media.Proxy(a,prefs,lifetime.Token);frames.Reset("");}finally{proxyQueue.Release();}
            }
        }catch(Exception ex){if(!lifetime.IsCancellationRequested)Say("Media preview   "+ex.Message);}
    }
    async void Relink(Asset a){
        var d=new OpenFileDialog{Title="Relink "+a.Name};if(d.ShowDialog(this)!=true)return;
        var replacement=await Media.Probe(d.FileName);
        if(replacement.Video!=a.Video||replacement.Audio!=a.Audio)throw new InvalidDataException("Select matching audio/video streams.");
        replacement.Id=a.Id;Thumbs.Remove(a.Id);Waves.Remove(a.Id);
        Change(()=>P.Media[P.Media.IndexOf(a)]=replacement);LoadArt(replacement);
    }
    public void Insert(Asset a,int? frame=null,int? lane=null){
        if(!P.Media.Contains(a))return;
        int i=lane??S.Tracks.FindLastIndex(t=>!t.Locked&&t.Audio!=a.Video);
        if(i<0||i>=S.Tracks.Count||S.Tracks[i].Locked||S.Tracks[i].Audio&&!a.Audio){Say("Choose an unlocked, compatible track.");return;}
        int start=frame??S.Clips.Where(c=>c.Lane==i).Select(c=>c.End).DefaultIfEmpty().Max();
        var clip=new Clip{AssetId=a.Id,Lane=i,Start=start,Length=Math.Max(1,(int)Math.Round(a.Seconds*S.Fps))};
        source=null;Head=start;Change(()=>{if(S.Clips.Count==0&&a.Still&&S.Width==1920&&S.Height==1080){S.Width=(a.W+1)&~1;S.Height=(a.H+1)&~1;}Selected=clip;S.Clips.Add(clip);});if(S.Clips.Count==1)timeline.Fit();else timeline.Follow();
    }
    void AddTitle(string text,Style fx){
        Change(()=>{
            if(S.Tracks[0].Locked||S.Tracks[0].Audio||S.Clips.Any(c=>c.Lane==0&&c.End>Head&&c.Start<Head+3*S.Fps))S.AddTrack(false);
            source=null;inspectorTab=0;Selected=new(){Start=Head,Length=S.Fps*3,Text=text,Fx=fx};S.Clips.Add(Selected);
        });
    }
    void Library(){
        var top=Col(Tabs(tabs,libraryTab,i=>{libraryTab=i;Library();}));
        var body=new StackPanel();posters.Clear();bin.Child=Dock(Scroll(body),top:top);
        if(libraryTab==0){
            var search=Field(query);search.ToolTip="Search by filename";
            var import=Btn("+  Import",Browse,"Ctrl+I","Accent");
            top.Children.Add(Dock(search,import));top.Children.Add(T($"{P.Media.Count} items    /    Project media",11,"Muted"));
            void Fill(){
                posters.Clear();body.Children.Clear();
                if(P.Media.Count==0){
                    var empty=Col(Glyph("\uE8B7",Browse,"Import media","Canvas"),T("Drop media here",15,"Ink",true),Note("Video, audio and still images"));
                    foreach(FrameworkElement child in empty.Children)child.HorizontalAlignment=HorizontalAlignment.Center;
                    var drop=Box(empty,"Canvas",20);drop.Margin=new(3,12,3,0);drop.MouseDown+=(_,_)=>Browse();body.Children.Add(drop);
                    body.Children.Add(Heading("Recent projects"));
                    foreach(var file in prefs.Recent.Where(File.Exists).Take(6))body.Children.Add(Btn(Path.GetFileNameWithoutExtension(file),()=>Open(file),file));
                    if(!prefs.Recent.Any(File.Exists))body.Children.Add(Btn("Open project…",()=>Open()));
                }
                foreach(var a in P.Media.Where(a=>a.Name.Contains(query,StringComparison.OrdinalIgnoreCase))){
                    var img=new Image{Source=Thumbs.GetValueOrDefault(a.Id)??Waves.GetValueOrDefault(a.Id),Stretch=Stretch.UniformToFill,Width=83,Height=50};
                    posters[a.Id]=img;
                    var info=Col(T(a.Name,12,"Ink",true),T((a.Video?$"{a.W}×{a.H}":"Audio")+(a.Still?"":$"  ·  {TimeSpan.FromSeconds(a.Seconds):mm\\:ss}"),11,"Muted"));
                    info.VerticalAlignment=VerticalAlignment.Center;
                    var plus=File.Exists(a.Path)?Glyph("\uE710",()=>Insert(a),"Append to timeline","Field"):Btn("Relink",()=>Relink(a));
                    var row=Box(Dock(info,Box(img,"Canvas"),plus),"Panel",3);row.ToolTip=a.Path+"\nPreview with a click. Drag to a track or double-click to append.";
                    var context=new ContextMenu();
                    var link=new MenuItem{Header="Relink…"};link.Click+=(_,_)=>Relink(a);context.Items.Add(link);
                    var remove=new MenuItem{Header="Remove from library",IsEnabled=!P.Sequences.Any(s=>s.Clips.Any(c=>c.AssetId==a.Id))};
                    remove.Click+=(_,_)=>Change(()=>{if(source==a)source=null;P.Media.Remove(a);});context.Items.Add(remove);row.ContextMenu=context;
                    Point origin=new();
                    row.MouseLeftButtonDown+=(_,ev)=>{origin=ev.GetPosition(row);if(ev.ClickCount==2)Insert(a);else{source=a;sourceFrame=0;RefreshFrame();Say("Source   "+a.Name+"   ·   Click timeline to return to Program");}};
                    row.MouseMove+=(_,ev)=>{if(ev.LeftButton==MouseButtonState.Pressed&&(ev.GetPosition(row)-origin).Length>6)DragDrop.DoDragDrop(row,a,DragDropEffects.Copy);};
                    row.MouseEnter+=(_,_)=>row.Background=B("Field");row.MouseLeave+=(_,_)=>row.Background=B("Panel");body.Children.Add(row);
                }
            }
            search.TextChanged+=(_,_)=>{query=search.Text;Fill();};Fill();
        }else if(libraryTab==1){
            body.Children.Add(Heading("Titles at playhead"));
            foreach(var (name,style) in new (string,Style)[]{
                ("Title",new(){Size=9}),("Lower third",new(){Y=32,X=-22,Size=5,Box=true,In=.45,Transition="Rise"}),
                ("Documentary",new(){Font="Georgia",Bold=false,Size=6,In=.6,Out=.6}),
                ("Social caption",new(){Size=5,Y=28,Ink="#FFDF45",Outline=true}),
                ("Chapter",new(){Box=true,Size=8,In=.4,Transition="Slide left"}),
                ("Subtitle",new(){Y=37,Size=4.2,Box=true,Bold=false})})
            {var b=Btn(name,()=>AddTitle(name,Disk.Clone(style)));b.FontSize=15;b.Height=47;body.Children.Add(b);}
            body.Children.Add(Heading("Captions"));body.Children.Add(Btn("Transcribe locally…",Whisper));body.Children.Add(Even(Btn("Import…",ImportSubs),Btn("Export…",SaveSubs)));
        }else{
            body.Children.Add(Note("Choose a clip, then apply effects in order."));
            foreach(var name in Effects.Filters.Keys)body.Children.Add(Btn(name,()=>{
                if(!Editable()){Say("Select an unlocked clip first.");return;}inspectorTab=0;Change(()=>Selected!.Fx.Effects.Add(name));
            }));
        }
    }
}
