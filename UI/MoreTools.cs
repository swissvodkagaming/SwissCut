using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    void MoreTools(ContextMenu menu){
        void Entry(string label,Action run){var item=new MenuItem{Header=label,IsEnabled=Editable()};item.Click+=(_,_)=>run();menu.Items.Add(item);}
        Entry("Roll left cut…",()=>ShiftCut(false));Entry("Slide clip…",()=>ShiftCut(true));
        Entry("Crossfade from previous",()=>Change(()=>Head=S.Crossfade(Selected!)));
        Entry("Group clips at playhead",()=>{
            var clips=S.Clips.Where(c=>c.Start<=Head&&c.End>Head&&!S.Tracks[c.Lane].Locked).ToList();
            if(clips.Count<2){Say("Place the playhead over at least two unlocked clips.");return;}
            var id=Guid.NewGuid();Change(()=>clips.ForEach(c=>c.Group=id));
        });
        Entry("Ungroup",()=>{if(Selected?.Group is Guid group)Change(()=>S.Clips.Where(c=>c.Group==group&&!S.Tracks[c.Lane].Locked).ToList().ForEach(c=>c.Group=null));});
        if(Selected!=null&&P.Source(Selected) is Asset a&&!Selected.Freeze){
            if(a.Video&&!a.Still)Entry("Detect scene markers",()=>Analyze(false));
            if(a.Audio)Entry("Detect beat markers",()=>Analyze(true));
            if(a.Audio)Entry("Synchronize to audio…",Sync);
        }
    }
    void Sync(){
        var clip=Selected!;var list=S.Clips.Where(c=>c!=clip&&P.Source(c)?.Audio==true&&!c.Freeze&&!c.Reverse&&c.Speed==1).ToArray();
        if(list.Length==0){Warn("Add another clip with audio to serve as the reference.");return;}
        var choices=list.Select((c,i)=>$"{i+1}    {S.Tracks[c.Lane].Name}   {TC(c.Start,S.Fps)}   {P.Label(c)}").ToArray();
        var pick=Pick(choices,choices[0]);var note=Note("Match the first three minutes of original audio within ±15 seconds of the reference start. Only the selected clip moves.");
        var go=Btn("Find alignment",()=>{},"","Accent");var form=Col(Heading("Reference clip"),pick,note,go);
        var win=Dialog(this,"Audio synchronization",form,470,280);
        using var stop=new CancellationTokenSource();win.Closed+=(_,_)=>stop.Cancel();
        go.Click+=async (_,_)=>{
            var token=stop.Token;form.IsEnabled=false;
            try{
                var reference=list[pick.SelectedIndex];
                var result=await Task.Run(()=>AudioSync.Align(P,reference,clip,token),token);
                if(token.IsCancellationRequested)return;
                if(MessageBox.Show(win,$"Move to {TC(result.Start,S.Fps)}?\nEnergy correlation {result.Score:0.00}. Check the alignment by ear.","SwissCut",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
                    Change(()=>Head=clip.Start=result.Start);win.Close();
                }
            }catch(Exception ex){note.Text=ex.Message;}finally{form.IsEnabled=true;}
        };
        win.ShowDialog();
    }
    void ShiftCut(bool slide){
        if(!Editable())return;
        var field=Field("1");var body=Col(Pair("Offset · frames",field),Note("Use a negative number to move earlier."));
        var win=Dialog(this,slide?"Slide clip":"Roll left cut",body,400,205);
        body.Children.Add(Btn("Apply",()=>{
            int frames=Int(field,-Selected!.End,S.End);var c=Selected!;
            Change(()=>{S.ShiftCut(P,c,frames,slide);Head=S.Clips.First(k=>k.Id==c.Id).Start;});win.Close();
        },"","Accent"));win.ShowDialog();
    }
    async void Analyze(bool beats){
        var c=Selected!;var seq=S;int at=revision;Say("Analyzing "+P.Label(c)+"…");
        try{
            var times=await Analysis.Times(c,P.Source(c)!,S.Fps,beats,lifetime.Token);
            if(seq!=S||at!=revision){Say("Sequence changed during analysis. Run again to update markers.");return;}
            var markers=times.Select(t=>(int)Math.Round(t*S.Fps/c.Speed)).Select(n=>c.Reverse?c.End-1-n:c.Start+n).Where(n=>n>=c.Start&&n<c.End).Distinct().Select(n=>new Marker(n,beats?"Beat":"Cut")).ToList();
            if(markers.Count!=0)Change(()=>S.Marks=S.Marks.Union(markers).OrderBy(m=>m.Frame).ToList());
            Say($"{markers.Count} markers detected");
        }catch(OperationCanceledException){}
    }
}
