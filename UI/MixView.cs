using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    void MixView(){
        if(S.End<1){Say("Place audio on the timeline first.");return;}
        Stop();
        var start=InPoint??0;var end=OutPoint??S.End;
        var request=new Render(Disk.Clone(P),Disk.Clone(prefs),start,end-start,S.Width,S.Height,S.Fps);
        var pane=Col(Heading("Measuring stereo mix…"),Note("This includes clip effects, track gains and fades."));
        var win=Dialog(this,"Audio mix   ·   "+TC(start,S.Fps)+" – "+TC(end,S.Fps),Scroll(pane),785,500);
        using var cancel=new CancellationTokenSource();
        win.Closed+=(_,_)=>cancel.Cancel();
        win.Loaded+=async (_,_)=>{
            try{
                var meter=await Task.Run(()=>MixAnalysis.Inspect(request,cancel.Token));
                if(!win.IsLoaded)return;
                pane.Children.Clear();
                int cursor=start;
                var position=Heading("");
                var graphs=new List<Canvas>();
                void Draw(){
                    position.Text=$"Selected frame    {TC(cursor,S.Fps)}";
                    for(int j=0;j<graphs.Count;j++){
                        var view=graphs[j];view.Children.Clear();
                        var channel=j==0?meter.Left:meter.Right;
                        double w=view.ActualWidth;
                        var geometry=new StreamGeometry();
                        using(var g=geometry.Open()){
                            for(int i=0;i<channel.Envelope.Length;i++){
                                double x=w*i/channel.Envelope.Length,h=47*Math.Min(channel.Envelope[i],1);
                                g.BeginFigure(new(x,50-h),false,false);g.LineTo(new(x,50+h),true,false);
                            }
                        }
                        geometry.Freeze();
                        view.Children.Add(new System.Windows.Shapes.Path{Data=geometry,Stroke=Hex("#63D5BD"),StrokeThickness=1});
                        for(int i=0;i<channel.Envelope.Length;i++)if(channel.Envelope[i]>1){
                            var spike=new Border{Width=2,Height=100,Background=B("Accent")};
                            Canvas.SetLeft(spike,w*i/channel.Envelope.Length);view.Children.Add(spike);
                        }
                        var line=new Border{Width=2,Height=100,Background=Brushes.White};
                        Canvas.SetLeft(line,w*(cursor-start)/(end-start));view.Children.Add(line);
                    }
                }
                foreach(var (name,ch) in new[]{("Left",meter.Left),("Right",meter.Right)}){
                    pane.Children.Add(Heading($"{name}     Peak {ch.PeakDb:0.00} dBFS     RMS {ch.RmsDb:0.00} dBFS     {ch.Overloads} samples above full scale"));
                    var canvas=new Canvas{Height=100,ClipToBounds=true,Background=Hex("#0E1219")};
                    graphs.Add(canvas);pane.Children.Add(canvas);
                    canvas.SizeChanged+=(_,_)=>Draw();
                    canvas.MouseLeftButtonDown+=(_,ev)=>{
                        cursor=Math.Clamp(start+(int)(ev.GetPosition(canvas).X/canvas.ActualWidth*(end-start)),start,end-1);
                        Draw();
                    };
                }
                pane.Children.Add(Note("Click either waveform to choose a frame. Red marks samples above 0 dBFS before encoding. Silence reads −140 dBFS."));
                pane.Children.Add(Dock(position,right:Btn("Jump to frame",()=>{win.Close();Seek(cursor);timeline.Follow();},"","Accent")));
                Draw();
            }catch(OperationCanceledException){}catch(Exception ex){if(win.IsLoaded){pane.Children.Clear();pane.Children.Add(Note(ex.Message));}}
        };
        win.ShowDialog();
    }
}
