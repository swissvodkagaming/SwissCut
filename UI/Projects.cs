using Microsoft.Win32;
using static SwissCut.UI;
using K=System.Windows.Input.Key;
namespace SwissCut;
public sealed partial class Editor
{
    IEnumerable<(string,Action)> FileItems(){
        yield return ("New project     Ctrl+N",New);
        yield return ("Open…     Ctrl+O",()=>Open());
        yield return ("Import media…     Ctrl+I",Browse);
        yield return ("Save     Ctrl+S",()=>Save(false));yield return ("Save as…",()=>Save(true));
        yield return ("Collect project and media…",Collect);
        if(current!=null&&Directory.Exists(current+".history"))yield return ("Version history…",()=>Open(null,true,current+".history"));
        yield return ("Import subtitles…",ImportSubs);yield return ("Export subtitles…",SaveSubs);
        yield return ("Local captions…",Whisper);
        yield return ("Export…     Ctrl+E",ExportDialog);
        foreach(var path in prefs.Recent.Where(File.Exists))yield return ("Recent    "+Path.GetFileNameWithoutExtension(path),()=>Open(path));
    }
    IEnumerable<(string,Action)> Sequences(){
        yield return ("Sequence settings…",()=>SequenceSettings(false));
        yield return ("New sequence…",()=>SequenceSettings(true));
        yield return ("Duplicate sequence",()=>Change(()=>{var s=Disk.Clone(S);s.Id=Guid.NewGuid();s.Name+=" copy";P.Sequences.Add(s);P.Index=P.Sequences.Count-1;ClearRange();}));
        foreach(var seq in P.Sequences)yield return ((seq==S?"✓    ":"      ")+seq.Name,()=>{P.Index=P.Sequences.IndexOf(seq);Head=0;ClearRange();source=null;Refresh();timeline.Fit();});
    }
    void SequenceSettings(bool fresh){
        var seq=fresh?new Sequence{Name="Sequence "+(P.Sequences.Count+1)}:Disk.Clone(S);
        var name=Field(seq.Name);var w=Field(""+seq.Width);var h=Field(""+seq.Height);var fps=Field(""+seq.Fps);
        var form=Col(Pair("Name",name),Pair("Width",w),Pair("Height",h),Pair("Frames / sec",fps),Note("Changing frame rate rounds cuts to the nearest frame."));
        var win=Dialog(this,"Sequence",form,410,310);
        form.Children.Add(Btn("Apply",()=>{
            seq.Name=name.Text;seq.Width=Int(w,2);seq.Height=Int(h,2);seq.SetFps(Int(fps));
            Change(()=>{if(fresh){P.Sequences.Add(seq);P.Index=P.Sequences.Count-1;}else P.Sequences[P.Index]=seq;Head=0;source=null;ClearRange();});
            win.Close();timeline.Fit();
        },"","Accent"));win.ShowDialog();
    }
    bool Confirm(){
        if(!dirty)return true;
        var ans=MessageBox.Show(this,"Save changes to this project?","SwissCut",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
        return ans==MessageBoxResult.No||ans==MessageBoxResult.Yes&&Save(false);
    }
    void Recent(string path){
        prefs.Recent.Remove(path);prefs.Recent.Insert(0,path);prefs.Recent=prefs.Recent.Take(10).ToList();Store();
    }
    void Reset(Project p,string? path,bool restored){
        Stop();P=p;Selected=null;source=null;Head=0;ClearRange();undo.Clear();redo.Clear();current=path;dirty=restored;revision++;
        Thumbs.Clear();Waves.Clear();Refresh();timeline.Fit();foreach(var a in P.Media)LoadArt(a);
    }
    void New(){if(Confirm())Reset(new(),null,false);}
    void Open(string? path=null,bool restored=false,string? folder=null){
        if(path==null){var d=new OpenFileDialog{InitialDirectory=folder??prefs.Projects,Filter="SwissCut project|*.swisscut"};if(d.ShowDialog(this)!=true)return;path=d.FileName;}
        if(!Confirm())return;
        var p=Disk.Load(path);foreach(var a in p.Media)if(!File.Exists(a.Path)){
            var candidate=Path.Combine(Path.GetDirectoryName(path)!,Path.GetFileName(a.Path));if(File.Exists(candidate))a.Path=candidate;
        }
        Reset(p,restored?null:path,restored);protectOpened=!restored;
        if(!restored)Recent(path);
        if(P.Media.Any(a=>!File.Exists(a.Path)))Say("Media offline. Select Relink in the library.");
    }
    bool protectOpened;
    bool Save(bool copy){
        bool fresh=copy||protectOpened||current==null;
        var path=current;
        if(fresh){
            Directory.CreateDirectory(prefs.Projects);
            var d=new SaveFileDialog{Title="Save a new project copy",InitialDirectory=Path.GetDirectoryName(path)??prefs.Projects,Filter="SwissCut project|*.swisscut",FileName=path==null?"Untitled":Delivery.Unused(Path.GetDirectoryName(path)!,Path.GetFileNameWithoutExtension(path), "swisscut")};
            if(d.ShowDialog(this)!=true)return false;path=d.FileName;
        }
        if(fresh&&File.Exists(path))throw new IOException("Choose a new project name. Existing projects are protected.");
        if(path==null||!path.EndsWith(".swisscut",StringComparison.OrdinalIgnoreCase)||P.Media.Any(a=>a.Path.Equals(path,StringComparison.OrdinalIgnoreCase)))throw new IOException("Choose a separate .swisscut project file.");
        P.Validate();Disk.Write(path,P,!fresh,!fresh);protectOpened=false;dirty=false;current=path;Recent(path);File.Delete(recovery);Refresh();Say("Saved   "+path);return true;
    }
    async void Collect(){
        var d=new OpenFolderDialog{Title="Choose a parent folder for the portable project"};if(d.ShowDialog(this)!=true)return;
        string folder=Path.Combine(d.FolderName,"SwissCut "+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Say("Copying original media…");await Disk.Collect(P,folder);Say("Collected project   "+folder);
    }
    Dictionary<string,(string Key,Action Action)> Shortcuts()=>new(){
        ["Play"]=("Space",Play),["Next frame"]=("Right",()=>Step(1)),["Previous frame"]=("Left",()=>Step(-1)),
        ["Split"]=("S",Split),["Delete"]=("Delete",Delete),["Duplicate"]=("Ctrl+D",Duplicate),["Marker"]=("M",()=>Marker(Head)),
        ["In point"]=("I",()=>Mark(true)),["Out point"]=("O",()=>Mark(false)),["Fit"]=("F",timeline.Fit),["Full screen"]=("F11",Fullscreen),
        ["New"]=("Ctrl+N",New),["Open"]=("Ctrl+O",()=>Open()),["Save"]=("Ctrl+S",()=>Save(false)),["Import"]=("Ctrl+I",Browse),
        ["Export"]=("Ctrl+E",ExportDialog),["Undo"]=("Ctrl+Z",()=>Undo(false)),["Redo"]=("Ctrl+Y",()=>Undo(true)),
        ["Start"]=("Home",()=>Seek(0)),["End"]=("End",()=>Seek(Math.Max(0,S.End-1)))};
    void Keys(object sender,KeyEventArgs ev){
        if(Keyboard.FocusedElement is TextBox tb){
            if(ev.Key==K.Enter&&!tb.AcceptsReturn||ev.Key==K.Escape){Focus();ev.Handled=true;}return;
        }
        if(ev.OriginalSource is ComboBox {IsDropDownOpen:true})return;
        string k=(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?"Shift+":"")+(Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)?"Alt+":"")+(ev.Key==K.System?ev.SystemKey:ev.Key);
        foreach(var (name,entry) in Shortcuts())if(k.Equals(prefs.Keys.GetValueOrDefault(name,entry.Key),StringComparison.OrdinalIgnoreCase)){
            ev.Handled=true;if(!ev.IsRepeat||ev.Key is K.Right or K.Left)entry.Action();return;
        }
    }
    void Settings(){
        var panel=Col(Heading("Storage"));
        TextBox Folder(string label,string path){
            var edit=Field(path);panel.Children.Add(T(label,12,"Muted"));panel.Children.Add(Dock(edit,right:Btn("Browse",()=>{
                var d=new OpenFolderDialog{InitialDirectory=edit.Text};if(d.ShowDialog()==true)edit.Text=d.FolderName;
            })));return edit;
        }
        var projects=Folder("Projects",prefs.Projects);var cache=Folder("Cache",prefs.Cache);var models=Folder("Whisper models",prefs.Models);
        var dir=Path.Combine(prefs.Cache,"SwissCut-v1");
        var cached=Directory.Exists(dir)?Directory.GetFiles(dir).Where(f=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^[A-F0-9]{64}\.(thumb\.png|wave\.png|proxy\.mp4)$")).ToArray():[];
        var clear=Btn($"Clear generated previews   ·   {cached.Sum(f=>new FileInfo(f).Length)/1048576.0:0.0} MiB",()=>{
            if(Ask("Remove generated proxies, thumbnails and waveforms from the current cache?"))foreach(var file in cached)File.Delete(file);
        });
        var threads=Field(prefs.Threads.ToString());var hw=Check("Try NVIDIA decoding with software fallback",prefs.Hardware);
        var cudaLayers=Check("CUDA compositing for 4:2:0 delivery and preview",prefs.CudaLayers);
        var report=Note($"{Environment.ProcessorCount} logical processors   ·   WPF tier {RenderCapability.Tier>>16}");
        var detect=Btn("Test hardware encoders",()=>{});
        detect.Click+=async (_,_)=>{
            detect.IsEnabled=false;
            var results=new List<string>();
            foreach(var codec in EncodingOption.Options.Where(o=>o.Gpu)){
                report.Text="Checking "+codec.Title+"…";
                if(await Capabilities.Available(codec,true))results.Add(codec.Title);
            }
            report.Text=results.Count>0?"Available   "+string.Join(", ",results):"No supported hardware encoder detected. Choose CPU.";
            detect.IsEnabled=true;
        };
        panel.Children.Add(cudaLayers);
        panel.Children.Add(report);panel.Children.Add(detect);
        var proxy=Check("Automatically create 540p video proxies",prefs.Proxies);var light=Check("Light theme",prefs.Light);
        foreach(var c in new UIElement[]{clear,Heading("Performance"),Pair("Filter threads",threads),hw,proxy,light,Heading("Keyboard shortcuts"),Note("Use key names such as Space, Ctrl+S or Shift+F. Use Ctrl, Shift, Alt in that order.")})panel.Children.Add(c);
        Dictionary<string,TextBox> entries=[];
        foreach(var (name,item) in Shortcuts()){entries[name]=Field(prefs.Keys.GetValueOrDefault(name,item.Key));panel.Children.Add(Pair(name,entries[name],150));}
        var dock=Dock(Scroll(panel));var win=Dialog(this,"Preferences",dock,510,715);
        var apply=Btn("Save preferences",()=>{
            var keys=entries.ToDictionary(e=>e.Key,e=>e.Value.Text.Trim());
            if(keys.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=keys.Count||keys.Values.Any(k=>!Enum.TryParse<K>(k.Split('+')[^1],true,out _)))throw new ArgumentException("Check duplicate or invalid keys.");
            int n=Int(threads,1,Math.Max(1,Environment.ProcessorCount));
            foreach(string path in new[]{cache.Text,projects.Text,models.Text})Directory.CreateDirectory(path);
            prefs.Keys=keys;prefs.Cache=Path.GetFullPath(cache.Text);prefs.Projects=Path.GetFullPath(projects.Text);prefs.Models=Path.GetFullPath(models.Text);
            prefs.Threads=n;prefs.Hardware=hw.IsChecked==true;prefs.Proxies=proxy.IsChecked==true;prefs.Light=light.IsChecked==true;
            prefs.CudaLayers=cudaLayers.IsChecked==true;Theme(prefs.Light);Store();win.Close();Refresh();foreach(var a in P.Media)LoadArt(a);
        },"","Accent");
        DockPanel.SetDock(apply,System.Windows.Controls.Dock.Bottom);dock.Children.Insert(0,apply);win.ShowDialog();
    }
}
