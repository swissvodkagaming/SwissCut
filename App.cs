namespace SwissCut;
public sealed class App:Application
{
    [STAThread] public static void Main(string[] args){
        CultureInfo.DefaultThreadCurrentCulture=CultureInfo.InvariantCulture;
        var app=new App();
        app.DispatcherUnhandledException+=(_,e)=>{MessageBox.Show(e.Exception.Message,"SwissCut",MessageBoxButton.OK,MessageBoxImage.Warning);e.Handled=true;};
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/UI/Theme.xaml")});
        app.Run(new Editor(args.FirstOrDefault(a=>a.EndsWith(".swisscut",StringComparison.OrdinalIgnoreCase))));
    }
}
