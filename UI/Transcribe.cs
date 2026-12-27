using Microsoft.Win32;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    void InsertCues(List<Clip> cues){
        if(cues.Count==0){Say("No timed captions found.");return;}
        Change(()=>{S.AddTrack(false);S.Tracks[0].Name="Captions";S.Clips.AddRange(cues);Selected=cues[0];inspectorTab=0;Head=Selected.Start;source=null;});timeline.Fit();
    }
    void ImportSubs(){
        var d=new OpenFileDialog{Filter="Timed text|*.srt;*.vtt;*.ass"};
        if(d.ShowDialog(this)==true)InsertCues(Captions.Parse(File.ReadAllText(d.FileName),S.Fps));
    }
    void SaveSubs(){
        if(!S.Clips.Any(c=>c.AssetId==null)){Warn("There are no titles in this sequence.");return;}
        var d=new SaveFileDialog{Filter="SubRip|*.srt|WebVTT|*.vtt|ASS|*.ass",OverwritePrompt=false};
        if(d.ShowDialog(this)!=true)return;
        string ext=Path.GetExtension(d.FileName).ToLowerInvariant();
        if(ext is not (".ass" or ".srt" or ".vtt"))throw new ArgumentException("Choose SRT, ASS or VTT.");
        using var writer=new StreamWriter(new FileStream(d.FileName,FileMode.CreateNew));writer.Write(Captions.Serialize(S,ext));
    }
    void Whisper(){
        Stop();var model=Pick(new[]{"Tiny   ·   75 MiB","Base   ·   142 MiB"},"Tiny   ·   75 MiB");
        string Name()=>model.SelectedIndex==0?"tiny":"base";
        string FileName()=>Path.Combine(prefs.Models,"ggml-"+Name()+".bin");
        var gpu=Check("Request GPU inference if supported",false);var english=Check("Translate speech into English",false);
        var info=Note("");var bar=new ProgressBar{Height=5,Maximum=1,Foreground=B("Accent"),Margin=new(5)};
        var download=Btn("Download",()=>{});var remove=Btn("Remove",()=>{});var generate=Btn("Transcribe sequence",()=>{},"","Accent");
        var form=Col(Heading("Whisper  /  Multilingual"),model,Note("Approximate working memory, excluding backend overhead: Tiny 273 MB, Base 388 MB. GPU allocation varies."),Note(prefs.Models),Even(download,remove),gpu,english,Note("Audio stays local. Only Download contacts Hugging Face. Models are optional and MIT licensed."),generate,bar,info);
        var win=Dialog(this,"Local captions",form,460,470);
        using var cts=new CancellationTokenSource();
        void Update(){
            bool exists=File.Exists(FileName());download.IsEnabled=!exists;remove.IsEnabled=exists;generate.IsEnabled=exists&&S.End>0;info.Text=exists?"Installed":"Model not installed";
        }
        model.SelectionChanged+=(_,_)=>Update();Update();
        win.Closed+=(_,_)=>cts.Cancel();
        remove.Click+=(_,_)=>{if(Ask("Remove "+FileName()+"?")){File.Delete(FileName());Update();}};
        download.Click+=async (_,_)=>{
            form.IsEnabled=false;var token=cts.Token;
            try{await Captions.Download(Name(),FileName(),x=>bar.Value=x,token);Update();}catch(Exception ex){info.Text=ex.Message;}finally{form.IsEnabled=true;}
        };
        generate.Click+=async (_,_)=>{
            var r=new Render(Disk.Clone(P),Disk.Clone(prefs),0,S.End,S.Width,S.Height,S.Fps);
            string path=FileName();bool use=gpu.IsChecked==true,translate=english.IsChecked==true;
            var token=cts.Token;form.IsEnabled=false;info.Text="Transcribing… Close to cancel.";bar.IsIndeterminate=true;
            try{
                var cues=await Task.Run(()=>Captions.Transcribe(r,path,use,translate,token),token);
                if(!token.IsCancellationRequested){win.Close();InsertCues(cues);}
            }catch(Exception ex){info.Text=ex.Message;}finally{form.IsEnabled=true;bar.IsIndeterminate=false;}
        };win.ShowDialog();
    }
}
