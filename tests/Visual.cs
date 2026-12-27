using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SwissCut;
public static class Visual
{
    public static void Test(string folder,Project p){
        Exception error=null;
        Thread t=new(()=>{
            try{
                SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
                var app=new App();app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/SwissCut;component/UI/Theme.xaml")});
                var win=new Editor(test:true){WindowState=WindowState.Normal,Width=1440,Height=900};
                win.P=p;win.Selected=p.Seq.Clips[0];win.Head=15;
                var prefs=new Preferences{Cache=folder};
                var a=p.Media.First();
                win.Thumbs[a.Id]=Task.Run(()=>Media.Thumb(a,prefs,false,default)).GetAwaiter().GetResult();
                win.Waves[a.Id]=Task.Run(()=>Media.Thumb(a,prefs,true,default)).GetAwaiter().GetResult();
                win.Commit(new());
                var content=(FrameworkElement)win.Content;
                content.Measure(new(1440,900));content.Arrange(new(0,0,1440,900));content.UpdateLayout();
                var frame=new System.Windows.Threading.DispatcherFrame();
                var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
                timer.Tick+=(_,_)=>{frame.Continue=false;timer.Stop();};
                timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
                content.UpdateLayout();
                var bmp=new RenderTargetBitmap(1440,900,96,96,PixelFormats.Pbgra32);bmp.Render(content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Create(Path.Combine(folder,"layout.png"));png.Save(fs);
                win.Close();
            }catch(Exception ex){error=ex;}
        });
        t.SetApartmentState(ApartmentState.STA);t.Start();t.Join();if(error!=null)throw error;
    }
}
