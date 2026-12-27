using static SwissCut.UI;
namespace SwissCut;
public sealed class Timeline(Editor e):FrameworkElement
{
    public const int Ruler=33,HeightPerTrack=72,Header=124;
    public double Zoom=70;
    public bool Snap=true, Ripple;
    public ScrollViewer Host=null!;
    Sequence S=>e.P.Seq;
    double X(int f)=>Header+Zoom*f/S.Fps;
    int Frame(double x)=>Math.Max(0,(int)Math.Round((x-Header)*S.Fps/Zoom));
    int Lane(double y)=>(int)Math.Floor((y-Ruler)/HeightPerTrack);
    Point origin;
    Clip? drag;
    string mode="";
    Project? before;
    int start,length,track;
    public void Resize(){
        Width=Math.Max(Math.Max(Host.ActualWidth-18,Host.ViewportWidth-1),X(S.End)+Math.Max(300,Zoom*5));
        Height=Math.Max(Math.Max(Host.ActualHeight-18,Host.ViewportHeight-1),Ruler+HeightPerTrack*S.Tracks.Count+28);
        InvalidateVisual();
    }
    public void Fit(){Zoom=Math.Clamp((Host.ViewportWidth-Header-35)*S.Fps/Math.Max(S.End,S.Fps*4),.001,2000);Host.ScrollToLeftEnd();Resize();}
    public void Follow(){var x=X(e.Head)-Host.HorizontalOffset;if(x<Header||x>Host.ViewportWidth-10)Host.ScrollToHorizontalOffset(Math.Max(0,X(e.Head)-Header-20));InvalidateVisual();}
    protected override void OnRender(DrawingContext d){
        var left=Host.HorizontalOffset;var right=left+Host.ViewportWidth;
        if(right<=left)return;
        var top=Host.VerticalOffset;
        void Rect(Brush b,double x,double y,double w,double h,double r=0)=>d.DrawRoundedRectangle(b,null,new(x,y,Math.Max(0,w),Math.Max(0,h)),r,r);
        void Label(string text,double x,double y,Brush brush,double width=120,double size=11,bool glyph=false){
            var t=new FormattedText(text.Replace('\n',' '),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(glyph?"Segoe MDL2 Assets":"Segoe UI"),size,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(1,width),MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};d.DrawText(t,new(x,y));
        }
        Rect(B("Canvas"),left,0,right-left,Height);
        for(int i=0;i<S.Tracks.Count;i++){
            var y=Ruler+HeightPerTrack*i;var t=S.Tracks[i];Rect(B("Panel"),left,y,right-left,HeightPerTrack-2);
            foreach(var c in S.Clips.Where(c=>c.Lane==i&&X(c.End)>left+Header&&X(c.Start)<right)){
                var a=e.P.Source(c);var x=X(c.Start);var width=Math.Max(2,X(c.End)-x);
                var area=new Rect(x,y+3,width-1,HeightPerTrack-8);
                d.PushClip(new RectangleGeometry(area,4,4));d.PushOpacity(t.Hidden&&!t.Audio||t.Muted&&t.Audio?.45:1);
                var color=c.AssetId==null?"#744F9D":t.Audio||a?.Video==false?"#176459":"#28517C";
                d.DrawRectangle(Hex(color),null,area);
                if(a!=null&&e.Thumbs.TryGetValue(a.Id,out var thumb)&&!t.Audio)d.DrawImage(thumb,new(x,y+23,74,41));
                if(a!=null&&e.Waves.TryGetValue(a.Id,out var wave)){
                    d.PushOpacity(.7);d.PushClip(new RectangleGeometry(new Rect(x,y+26,width,36)));
                    double full=Zoom*a.Seconds/c.Speed;
                    if(c.Reverse)d.PushTransform(new ScaleTransform(-1,1,x+width/2,0));
                    d.DrawImage(wave,new(x-c.Offset*Zoom/c.Speed,y+26,full,36));
                    if(c.Reverse)d.Pop();d.Pop();d.Pop();
                }
                Label(e.P.Label(c),Math.Max(x+7,left+Header+6),y+6,Brushes.White,width-10,12);
                foreach(var k in c.Fx.Keys)if(k.Frame>=0&&k.Frame<c.Length)Label("◆",X(c.Start+k.Frame)-5,y+47,Hex("#FFD573"),16,12);
                d.Pop();d.Pop();
                if(c.Id==e.Selected?.Id)d.DrawRoundedRectangle(null,new Pen(Brushes.White,1.8),area,4,4);
            }
            Rect(B("Panel"),left,y,Header,HeightPerTrack-2);Rect(B("Stroke"),left+Header-1,y,1,HeightPerTrack);
            Label(t.Name,left+12,y+9,B("Ink"),105,13);
            Label(t.Locked?"\uE72E":"\uE785",left+13,y+39,t.Locked?B("Accent"):B("Muted"),22,15,true);
            Label(t.Muted?"\uE74F":"\uE767",left+49,y+39,t.Muted?B("Accent"):B("Muted"),22,15,true);
            if(!t.Audio)Label(t.Hidden?"\uED1A":"\uE890",left+86,y+39,t.Hidden?B("Accent"):B("Muted"),22,15,true);
        }
        Rect(B("Canvas"),left,top,right-left,Ruler);
        d.PushClip(new RectangleGeometry(new Rect(left+Header,top,Math.Max(1,right-left-Header),Height)));
        double step=new double[]{1.0/S.Fps,2.0/S.Fps,5.0/S.Fps,.25,.5,1,2,5,10,15,30,60,120,300,600,1800,3600,7200,36000,86400}.FirstOrDefault(n=>n*Zoom>82,86400);
        for(double time=Math.Floor(left/Zoom/step)*step;time*Zoom<right;time+=step){
            var x=Header+time*Zoom;
            Label(TC((int)Math.Round(time*S.Fps),S.Fps),x+3,top+2,B("Muted"),86,10.5);
            for(int j=0;j<5;j++)Rect(B("Stroke"),x+j*step*Zoom/5,top+(j==0?18:25),1,j==0?14:6);
        }
        foreach(var m in S.Marks)Label("◆ "+m.Label,X(m.Frame)-5,top+15,Hex("#ECAF49"));
        if(e.InPoint!=null&&e.OutPoint>e.InPoint)Rect(Hex("#669ABBF0"),X(e.InPoint.Value),top+29,X(e.OutPoint.Value)-X(e.InPoint.Value),3);
        var head=X(e.Head);Rect(B("Accent"),head-.75,top+12,1.5,Height);Rect(B("Accent"),head-5,top+3,10,12,2);
        d.Pop();Label("TRACKS",left+12,top+10,B("Muted"),88,10);
    }
    protected override void OnMouseDown(MouseButtonEventArgs ev){
        e.Focus();var p=origin=ev.GetPosition(this);int lane=Lane(p.Y);
        if(p.X<Host.HorizontalOffset+Header){
            if(p.Y>Host.VerticalOffset+Ruler&&lane>=0&&lane<S.Tracks.Count){
                var t=S.Tracks[lane];var x=p.X-Host.HorizontalOffset;
                if((p.Y-Ruler)%HeightPerTrack<32){e.Mixer();return;}
                e.Change(()=>{if(x<39)t.Locked=!t.Locked;else if(x<77)t.Muted=!t.Muted;else if(!t.Audio)t.Hidden=!t.Hidden;});
            }return;
        }
        int f=Frame(p.X);
        if(p.Y<Host.VerticalOffset+Ruler&&ev.ChangedButton==MouseButton.Right){e.Marker(f);return;}
        var clip=p.Y>Host.VerticalOffset+Ruler?S.Clips.LastOrDefault(c=>c.Lane==lane&&c.Start<=f&&c.End>=f):null;
        if(clip==null){mode="seek";CaptureMouse();e.Seek(f);return;}
        e.Select(clip);
        if(ev.ChangedButton==MouseButton.Right){e.ClipMenu(this);return;}
        if(S.Tracks[lane].Locked)return;
        drag=clip;before=Disk.Clone(e.P);start=clip.Start;length=clip.Length;track=clip.Lane;
        mode=Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)?"slip":p.X-X(start)<7?"left":X(clip.End)-p.X<7?"right":"move";
        CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs ev){
        var p=ev.GetPosition(this);
        if(!IsMouseCaptured){
            Cursor=p.X>Host.HorizontalOffset+Header&&S.Clips.Any(c=>c.Lane==Lane(p.Y)&&(Math.Abs(X(c.Start)-p.X)<7||Math.Abs(X(c.End)-p.X)<7))?Cursors.SizeWE:Cursors.Arrow;return;
        }
        if(mode=="seek"){e.Seek(Frame(p.X));return;}
        if(drag==null||before==null)return;
        var c=drag;var b=before.Seq.Clips.First(x=>x.Id==c.Id);int delta=Frame(p.X)-Frame(origin.X);
        var a=e.P.Source(c);
        int SnapTo(int x){
            if(!Snap||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))return x;
            return S.Clips.Where(k=>k!=c).SelectMany(k=>new[]{k.Start,k.End}).Concat(S.Marks.Select(m=>m.Frame)).Append(e.Head).Append(0).Where(k=>Math.Abs(k-x)*Zoom/S.Fps<8).OrderBy(k=>Math.Abs(k-x)).FirstOrDefault(x);
        }
        if(mode=="move"){
            int lane=Lane(p.Y);
            c.Lane=lane>=0&&lane<S.Tracks.Count&&!S.Tracks[lane].Locked&&S.Tracks[lane].Audio==S.Tracks[track].Audio?lane:track;
            int x=SnapTo(start+delta);if(x==start+delta)x=SnapTo(x+length)-length;c.Start=Math.Max(0,x);
            if(c.Group!=null){
                var members=before.Seq.Clips.Where(k=>k.Group==c.Group).ToArray();
                int shift=members.Any(k=>S.Tracks[k.Lane].Locked)?0:Math.Max(c.Start-start,-members.Min(k=>k.Start));
                foreach(var item in members)S.Clips.First(k=>k.Id==item.Id).Start=item.Start+shift;
                c.Lane=track;
            }
        }else if(mode=="slip"){
            if(a!=null&&!a.Still)c.Offset=Math.Clamp(b.Offset+delta*c.Speed/S.Fps,0,Math.Max(0,a.Seconds-c.Length*c.Speed/S.Fps));
        }else{
            bool free=a==null||a.Still||b.Freeze;
            int front=free?start:(int)Math.Round((b.Reverse?a!.Seconds-b.Offset-length*c.Speed/S.Fps:b.Offset)*S.Fps/c.Speed);
            int back=free?int.MaxValue/2:(int)Math.Round((b.Reverse?b.Offset:a!.Seconds-b.Offset-length*c.Speed/S.Fps)*S.Fps/c.Speed);
            int lo=mode=="left"?Math.Clamp(SnapTo(start+delta),Math.Max(0,start-Math.Max(0,front)),start+length-1):start;
            int hi=mode=="right"?Math.Clamp(SnapTo(start+length+delta),start+1,start+length+Math.Max(0,back)):start+length;
            c.Start=start;c.Length=length;c.Offset=b.Offset;c.Fx.Keys=b.Fx.Keys;c.Trim(lo,hi,S.Fps);c.Offset=free?b.Offset:Math.Max(0,c.Offset);
            if(Ripple&&mode=="right")foreach(var other in S.Clips.Where(k=>k!=c&&k.Lane==track)){
                var orig=before.Seq.Clips.First(z=>z.Id==other.Id);if(orig.Start>=b.End)other.Start=orig.Start+c.Length-length;
            }
        }
        InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs ev){
        if(!IsMouseCaptured)return;
        ReleaseMouseCapture();
        if(drag!=null&&before!=null){
            if(drag.Start!=start||drag.Length!=length||drag.Lane!=track||drag.Offset!=before.Seq.Clips.First(c=>c.Id==drag.Id).Offset)e.Commit(before);
            drag=null;before=null;
        }mode="";
    }
    protected override void OnDrop(DragEventArgs ev){
        if(ev.Data.GetData(typeof(Asset)) is Asset a){var pos=ev.GetPosition(this);e.Insert(a,Frame(pos.X),Lane(pos.Y));ev.Handled=true;}
    }
    protected override void OnMouseWheel(MouseWheelEventArgs ev){
        if(Keyboard.Modifiers==ModifierKeys.Control){Zoom=Math.Clamp(Zoom*(ev.Delta>0?1.25:.8),.001,2000);Resize();Follow();ev.Handled=true;}
        else if(Keyboard.Modifiers==ModifierKeys.Shift){Host.ScrollToHorizontalOffset(Host.HorizontalOffset-ev.Delta);ev.Handled=true;}
    }
}
