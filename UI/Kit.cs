using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
namespace SwissCut;

public static class UI
{
    public static SolidColorBrush Hex(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));b.Freeze();return b;}
    public static Brush B(string key)=>(Brush)Application.Current.Resources[key];
    public static void Theme(bool light){
        string[] names=["Base","Panel","Field","Hover","Ink","Muted","Stroke","Accent","Canvas"];
        string[] colors=light?["#D8DADF","#FAFAFC","#E9EAF0","#D2D7E2","#22242A","#626976","#CED1DD","#D81F39","#F1F2F6"]:
            ["#101115","#1B1D23","#292C34","#41454F","#F2F3F7","#A2A8B6","#363943","#F3364F","#15171C"];
        for(int i=0;i<names.Length;i++)Application.Current.Resources[names[i]]=Hex(colors[i]);
    }
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int val,int size);
    public static void Decorate(Window w,bool light=false){
        w.Icon=new BitmapImage(new Uri("pack://application:,,,/Assets/SwissCut.ico"));
        w.SourceInitialized+=(_,_)=>{int dark=light?0:1;DwmSetWindowAttribute(new WindowInteropHelper(w).Handle,20,ref dark,4);};
        w.UseLayoutRounding=true;
        w.SetResourceReference(Control.BackgroundProperty,"Base");w.SetResourceReference(Control.ForegroundProperty,"Ink");
    }
    public static TextBlock T(string label,double size=13,string color="Ink",bool bold=false){
        var t=new TextBlock{Text=label,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new(6,3,6,3)};
        t.SetResourceReference(TextBlock.ForegroundProperty,color);return t;
    }
    public static Button Btn(string title,Action action,string hint="",string fill="Field"){
        var b=new Button{Content=title,Focusable=false,HorizontalContentAlignment=HorizontalAlignment.Center};
        b.SetResourceReference(Control.BackgroundProperty,fill);
        if(fill=="Accent"){b.Foreground=Brushes.White;b.FontWeight=FontWeights.SemiBold;}
        if(hint!="")b.ToolTip=hint;
        b.Click+=(_,_)=>action();return b;
    }
    public static Button Glyph(string code,Action action,string hint,string fill="Panel"){
        var b=Btn(code,action,hint,fill);b.FontFamily=new FontFamily("Segoe MDL2 Assets");b.FontSize=15;b.Padding=new(8,6,8,6);return b;
    }
    public static StackPanel Row(params UIElement[] items){var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};foreach(var i in items)row.Children.Add(i);return row;}
    public static StackPanel Col(params UIElement[] items){var c=new StackPanel();foreach(var i in items)c.Children.Add(i);return c;}
    public static Border Box(UIElement item,string key="Panel",double pad=0){
        var box=new Border{Child=item,Padding=new(pad)};box.SetResourceReference(Border.BackgroundProperty,key);return box;
    }
    public static DockPanel Dock(UIElement center,UIElement? left=null,UIElement? right=null,UIElement? top=null,UIElement? bottom=null){
        var d=new DockPanel();
        void Add(UIElement? el,Dock side){if(el==null)return;DockPanel.SetDock(el,side);d.Children.Add(el);}
        Add(top,System.Windows.Controls.Dock.Top);Add(bottom,System.Windows.Controls.Dock.Bottom);Add(left,System.Windows.Controls.Dock.Left);Add(right,System.Windows.Controls.Dock.Right);d.Children.Add(center);return d;
    }
    public static UniformGrid Even(params UIElement[] items){var u=new UniformGrid{Rows=1};foreach(var el in items)u.Children.Add(el);return u;}
    public static ScrollViewer Scroll(UIElement e)=>new(){Content=e,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    public static TextBox Field(string value)=>new(){Text=value};
    public static ComboBox Pick<T>(IEnumerable<T> options,T selected,Action<T>? onChange=null){
        var combo=new ComboBox{ItemsSource=options.ToArray(),SelectedItem=selected};
        if(combo.SelectedIndex<0)combo.SelectedIndex=0;
        combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is T t)onChange?.Invoke(t);};return combo;
    }
    public static CheckBox Check(string label,bool value,Action<bool>? changed=null){
        var c=new CheckBox{Content=label,IsChecked=value};c.Click+=(_,_)=>changed?.Invoke(c.IsChecked==true);return c;
    }
    public static FrameworkElement Pair(string name,FrameworkElement field,double width=110){
        var t=T(name,12,"Muted");t.Width=width;return Dock(field,t);
    }
    public static TextBlock Heading(string title){var t=T(title,13,"Ink",true);t.Margin=new(6,14,4,6);return t;}
    public static TextBlock Note(string title){var t=T(title,12,"Muted");t.TextWrapping=TextWrapping.Wrap;return t;}
    public static void Menu(Button button,IEnumerable<(string,Action)> items){
        var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom};
        foreach(var (label,action) in items){var entry=new MenuItem{Header=label};entry.Click+=(_,_)=>action();menu.Items.Add(entry);}
        menu.IsOpen=true;
    }
    public static string TC(int frame,int fps){var t=TimeSpan.FromSeconds(frame/fps);return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}:{frame%fps:00}";}
    public static int Int(TextBox box,int min=1,int max=int.MaxValue){
        if(!int.TryParse(box.Text,out int v)||v<min||v>max)throw new ArgumentException($"Enter a whole number between {min} and {max}.");return v;
    }
    public static Window Dialog(Window owner,string title,UIElement body,double width=440,double height=540){
        var win=new Window{Title="SwissCut   /   "+title,Owner=owner,Width=width,Height=Math.Min(height,SystemParameters.WorkArea.Height*.94),WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=Box(body,"Panel",16)};
        Decorate(win);return win;
    }
}
