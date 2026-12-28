using Microsoft.Win32;
using static SwissCut.UI;
namespace SwissCut;
public sealed partial class Editor
{
    int inspectorTab;
    ScrollViewer? properties;
    Guid? inspecting;
    void Inspector(){
        var c=Selected;
        var top=Col(Tabs(["Clip","Color","Sound","Motion"],inspectorTab,i=>{inspectorTab=i;inspecting=null;Inspector();}));
        var panel=new StackPanel();
        double previous=inspecting==c?.Id?properties?.VerticalOffset??0:0;inspecting=c?.Id;
        properties=Scroll(panel);properties.ScrollToVerticalOffset(previous);inspect.Child=Dock(properties,top:top);
        void Add(params UIElement[] items){foreach(var item in items)panel.Children.Add(item);}
        if(c==null){
            Add(Heading("Sequence"),Pair("Name",T(S.Name)),Pair("Canvas",T($"{S.Width} × {S.Height}")),Pair("Frame rate",T($"{S.Fps} fps")),Pair("Duration",T(TC(S.End,S.Fps))),Pair("Tracks",T($"{S.Tracks.Count}")),Btn("Sequence settings",()=>SequenceSettings(false)),Heading("Editing"),Note("Select a clip to adjust its picture, sound and motion."),Note("Drag either edge to trim. Hold Alt and drag to slip the source."));return;
        }
        top.Children.Add(T(P.Label(c),12,"Muted"));
        if(!Editable()){Add(Note("Unlock this track to edit the clip."));return;}
        var a=P.Source(c);var f=c.Fx;
        void Num(string label,double value,double min,double max,Action<double> setter,double tick=.01){
            var field=Field(value.ToString("0.###"));field.Width=67;
            var slider=new Slider{Minimum=min,Maximum=max,Value=Math.Clamp(value,min,max),TickFrequency=tick,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center,Margin=new(2,0,5,0),Focusable=false};
            slider.ValueChanged+=(_,_)=>field.Text=slider.Value.ToString("0.###");
            void Apply(){
                if(!double.TryParse(field.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double x)||!double.IsFinite(x)||x<min||x>max){field.Text=value.ToString("0.###");Say($"Enter {min} to {max}");return;}
                if(Math.Abs(x-value)>.00051)Change(()=>setter(x));
            }
            slider.PreviewMouseLeftButtonUp+=(_,_)=>Apply();
            field.LostKeyboardFocus+=(_,_)=>Apply();
            Add(Pair(label,Dock(slider,right:field),82));
        }
        void Flag(string label,bool v,Action<bool> change)=>Add(Check(label,v,x=>Change(()=>change(x))));
        void Text(string name,string value,Action<string> set){
            var field=Field(value);field.LostKeyboardFocus+=(_,_)=>{if(field.Text!=value)Change(()=>set(field.Text));};Add(Pair(name,field,82));
        }
        if(inspectorTab==0){
            if(a==null&&c.SequenceId==null&&!c.Adjustment){
                var input=Field(c.Text);input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.MinHeight=62;
                var font=Pick(Fonts.SystemFontFamilies.Select(fam=>fam.Source).Order(),f.Font,name=>Change(()=>f.Font=name));
                Add(Heading("Text"),input,Btn("Apply text",()=>Change(()=>c.Text=input.Text)),Pair("Font",font,82));
                Num("Size %",f.Size,1,50,x=>f.Size=x,.1);Text("Color",f.Ink,x=>f.Ink=x);
                Flag("Bold",f.Bold,x=>f.Bold=x);Flag("Shadow",f.Shadow,x=>f.Shadow=x);Flag("Outline",f.Outline,x=>f.Outline=x);Flag("Background",f.Box,x=>f.Box=x);Flag("Right to left",f.RTL,x=>f.RTL=x);
            }
            if(a is {Still:false}&&!c.Freeze){
                Add(Heading("Timing"));Num("Speed ×",c.Speed,.1,8,x=>{c.Length=Math.Max(1,(int)Math.Round(c.Length*c.Speed/x));c.Speed=x;},.05);
                Flag("Reverse clip",c.Reverse,x=>c.Reverse=x);
            }
            if(!S.Tracks[c.Lane].Audio){
                Add(Heading("Transform"),Pair("Blend",Pick(new[]{"normal","screen","multiply","difference","addition"},f.Blend,v=>Change(()=>f.Blend=v)),82));
                Add(Pair("Framing",Pick(new[]{"Fit","Fill","Stretch"},f.Framing,v=>Change(()=>f.Framing=v)),82));
                if(f.Keys.Count==0){Num("Scale %",f.Scale,1,400,x=>f.Scale=x,.5);Num("X %",f.X,-100,100,x=>f.X=x,.1);Num("Y %",f.Y,-100,100,x=>f.Y=x,.1);}
                else Add(Note("Edit position and scale in Motion."));
                Num("Rotation",f.Rotate,-180,180,x=>f.Rotate=x,1);Num("Opacity",f.Opacity,0,1,x=>f.Opacity=x);
                Num("Crop X %",f.CropX,0,49,x=>f.CropX=x,.5);Num("Crop Y %",f.CropY,0,49,x=>f.CropY=x,.5);
                Add(Heading("Crop edges · %"));
                Num("Left",f.Left,0,98-f.Right,x=>f.Left=x,.1);Num("Right",f.Right,0,98-f.Left,x=>f.Right=x,.1);
                Num("Top",f.Top,0,98-f.Bottom,x=>f.Top=x,.1);Num("Bottom",f.Bottom,0,98-f.Top,x=>f.Bottom=x,.1);
                Num("Sharpen",f.Detail,0,3,x=>f.Detail=x,.05);Num("Blur",f.Softness,0,30,x=>f.Softness=x,.1);
                Add(Btn("Reset framing",()=>Change(()=>{f.Framing="Fit";f.Left=f.Right=f.Top=f.Bottom=f.CropX=f.CropY=0;})));
                Flag("Chroma key",f.Chroma!="",x=>f.Chroma=x?"#00FF00":"");
                if(f.Chroma!="")Text("Key color",f.Chroma,x=>f.Chroma=x);
                Flag("Luma key",f.Luma,x=>f.Luma=x);
                if(f.Luma)Num("Target",f.LumaTarget,0,1,x=>f.LumaTarget=x);
                if(f.Chroma!=""||f.Luma)Num("Tolerance",f.Tolerance,.01,1,x=>f.Tolerance=x);
                Add(Pair("Mask",Pick(new[]{"None","Ellipse","Rectangle"},f.Mask,v=>Change(()=>f.Mask=v)),82));
                if(f.Mask!="None"){
                    Num("Radius X",f.RadiusX,.01,.75,x=>f.RadiusX=x);Num("Radius Y",f.RadiusY,.01,.75,x=>f.RadiusY=x);
                    Num("Feather",f.Feather,0,1,x=>f.Feather=x);Flag("Invert mask",f.Invert,x=>f.Invert=x);
                }
            }
            Add(Heading("Transitions"),Pair("Entrance",Pick(new[]{"Fade","Rise","Slide left"},f.Transition,v=>Change(()=>f.Transition=v)),82));
            Num("In · sec",f.In,0,Math.Max(.1,(double)c.Length/S.Fps),x=>f.In=x,.05);Num("Out · sec",f.Out,0,Math.Max(.1,(double)c.Length/S.Fps),x=>f.Out=x,.05);
            Add(Heading("Effect stack"));
            for(int i=0;i<f.Effects.Count;i++){
                int n=i;
                Add(Dock(T(f.Effects[i],12),right:Row(Btn("↑",()=>{if(n>0)Change(()=>{P.Validate();(f.Effects[n-1],f.Effects[n])=(f.Effects[n],f.Effects[n-1]);(f.EffectIds[n-1],f.EffectIds[n])=(f.EffectIds[n],f.EffectIds[n-1]);});}),Btn("×",()=>Change(()=>{P.Validate();f.Effects.RemoveAt(n);f.EffectIds.RemoveAt(n);})))));
            }
            Add(Btn("+  Browse effects",()=>{libraryTab=2;Library();}),Even(Btn("Save style",()=>{var d=new SaveFileDialog{Filter="SwissCut style|*.scstyle"};if(d.ShowDialog(this)==true&&d.FileName.EndsWith(".scstyle"))Disk.Write(d.FileName,f,replace:false);}),
                Btn("Load style",()=>{var d=new OpenFileDialog{Filter="SwissCut style|*.scstyle"};if(d.ShowDialog(this)==true)Change(()=>{c.Fx=Disk.Read<Style>(d.FileName);P.Validate();});})),Btn("Reset attributes",()=>Change(()=>c.Fx=new())));
        }else if(inspectorTab==1){
            if(a?.Video==false||S.Tracks[c.Lane].Audio){Add(Note("Choose a visual clip."));return;}
            Add(Heading("Light"));Num("Exposure",f.Exposure,-3,3,x=>f.Exposure=x);Num("Brightness",f.Brightness,-1,1,x=>f.Brightness=x);Num("Contrast",f.Contrast,0,3,x=>f.Contrast=x);Num("Gamma",f.Gamma,.1,4,x=>f.Gamma=x);
            Add(Heading("Color"));Num("Saturation",f.Saturation,0,3,x=>f.Saturation=x);Num("Kelvin",f.Temperature,1000,12000,x=>f.Temperature=x,50);
            Num("Tint",f.Tint,-1,1,x=>f.Tint=x);Num("Shadows",f.Shadows,-.24,.24,x=>f.Shadows=x);Num("Highlights",f.Highlights,-.24,.24,x=>f.Highlights=x);
            Add(Heading("RGB curve midpoints"));
            Num("Red",f.Red,-.49,.49,x=>f.Red=x);Num("Green",f.Green,-.49,.49,x=>f.Green=x);Num("Blue",f.Blue,-.49,.49,x=>f.Blue=x);
            Add(Heading("3D LUT"),T(f.LutName==""?"None":f.LutName,12,"Muted"),Even(Btn("Import .cube",()=>{
                var d=new OpenFileDialog{Filter="3D color lookup|*.cube"};
                if(d.ShowDialog(this)!=true)return;
                var data=File.ReadAllText(d.FileName);
                if(!data.Contains("LUT_3D_SIZE"))throw new InvalidDataException("Expected a 3D .cube file.");
                Change(()=>{f.Lut=data;f.LutName=Path.GetFileName(d.FileName);});
            }),Btn("Remove",()=>Change(()=>f.Lut=f.LutName=""))),Btn("Color scopes…",Scopes),
            Btn("Reset grade",()=>Change(()=>{f.Shadows=f.Highlights=f.Red=f.Green=f.Blue=f.Tint=f.Brightness=f.Exposure=0;f.Contrast=f.Gamma=f.Saturation=1;f.Temperature=6500;f.Lut=f.LutName="";})));
        }else if(inspectorTab==2){
            if(a?.Audio!=true||c.Freeze){Add(Note("This clip has no active audio stream."));return;}
            Add(Heading("Mix"));if(f.Keys.Count==0)Num("Gain ×",f.Volume,0,4,x=>f.Volume=x);else Add(Note("Use Motion to edit gain keyframes."));
            Num("Pan",f.Pan,-1,1,x=>f.Pan=x);Num("Pitch · st",f.Pitch,-12,12,x=>f.Pitch=x,.5);
            Add(Heading("Equalizer"));Num("Bass · dB",f.Bass,-20,20,x=>f.Bass=x,.5);Num("High · dB",f.Treble,-20,20,x=>f.Treble=x,.5);
            Num("Mid · dB",f.Mid,-20,20,x=>f.Mid=x,.5);
            Num("Mid · Hz",f.MidHz,20,20000,x=>f.MidHz=x,10);Num("Mid Q",f.MidQ,.1,10,x=>f.MidQ=x,.1);
            Num("HP · Hz",f.HighPass,0,1000,x=>f.HighPass=x,5);Num("LP · Hz",f.LowPass,0,20000,x=>f.LowPass=x,100);
            Num("De-ess",f.DeEss,0,1,x=>f.DeEss=x,.01);Num("Width",f.StereoWidth,0,2,x=>f.StereoWidth=x,.05);
            Add(Note("Filter cutoff 0 disables the filter. Stereo width 0 sums to mono, 1 preserves the original width."),
                Even(Btn("Voice clarity",()=>Change(()=>{f.HighPass=85;f.MidHz=2800;f.Mid=2.5;f.MidQ=1;f.DeEss=.3;f.Compress=f.Limit=true;})),
                     Btn("Reset EQ",()=>Change(()=>{f.Mid=f.Bass=f.Treble=f.HighPass=f.LowPass=f.DeEss=0;f.StereoWidth=f.MidQ=1;f.MidHz=1500;}))));
            Num("Tail fade · s",f.AudioOut,0,Math.Max(.1,(double)c.Length/S.Fps),x=>f.AudioOut=x,.05);
            Flag("Noise reduction",f.Denoise,x=>f.Denoise=x);Flag("Gate",f.Gate,x=>f.Gate=x);Flag("Compressor",f.Compress,x=>f.Compress=x);Flag("Echo",f.Echo,x=>f.Echo=x);Flag("Dynamic normalization",f.Normalize,x=>f.Normalize=x);Flag("Limiter",f.Limit,x=>f.Limit=x);
            Add(Even(Btn("Track mixer",Mixer),Btn("Inspect mix",MixView)));
        }else{
            Add(Heading("Transform and gain"),Note("Set the playhead inside the clip. Add two or more keyframes to animate."));
            var k=f.At(Math.Clamp(Head-c.Start,0,c.Length-1));
            var x=Field($"{k.X:0.###}");var y=Field($"{k.Y:0.###}");var z=Field($"{k.Scale:0.###}");var gain=Field($"{k.Volume:0.###}");
            double Read(TextBox field,double min,double max){double v=double.Parse(field.Text);return v>=min&&v<=max?v:throw new ArgumentException($"Use {min} to {max}.");}
            Add(Pair("X %",x),Pair("Y %",y),Pair("Scale %",z),Pair("Gain ×",gain),Btn("◆   Set at playhead",()=>{
                int n=Head-c.Start;if(n<0||n>=c.Length){Say("Move playhead inside this clip.");return;}
                var key=new SwissCut.Key(n,Read(x,-200,200),Read(y,-200,200),Read(z,1,400),Read(gain,0,4));
                Change(()=>{f.Keys.RemoveAll(t=>t.Frame==n);f.Keys.Add(key);f.Keys.Sort((first,last)=>first.Frame.CompareTo(last.Frame));});
            },"","Accent"));
            Flag("Smooth easing",f.Smooth,v=>f.Smooth=v);
            foreach(var key in f.Keys)Add(Dock(Btn($"{key.Frame}f     {key.X:0.#}, {key.Y:0.#}    {key.Scale:0.#}%",()=>{Seek(c.Start+key.Frame);Inspector();}),right:Btn("×",()=>Change(()=>f.Keys.Remove(key)))));
        }
    }
    public void Mixer(){
        var panel=Col(Heading("Track levels"));var win=Dialog(this,"Audio mixer",Scroll(panel),440,460);
        var values=new List<(TextBox,CheckBox)>();
        foreach(var t in S.Tracks){
            var level=Field($"{t.Gain:0.###}");var mute=Check("Mute",t.Muted);values.Add((level,mute));panel.Children.Add(Pair(t.Name,Dock(level,right:mute)));
        }
        panel.Children.Add(Note("1.0 is unity gain. Mixing includes audio from video tracks."));
        panel.Children.Add(Btn("Apply mix",()=>{
            Change(()=>{for(int i=0;i<values.Count;i++){
                var (level,mute)=values[i];double v=double.Parse(level.Text);if(!double.IsFinite(v)||v<0||v>8)throw new ArgumentException("Use a gain from 0 to 8.");
                S.Tracks[i].Gain=v;S.Tracks[i].Muted=mute.IsChecked==true;
            }});win.Close();
        },"","Accent"));win.ShowDialog();
    }
}
