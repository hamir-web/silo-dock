using System.Windows;

namespace HamirDock;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex=new Mutex(true,@"Local\HamirWeb.Silo",out bool isFirst);
        if(!isFirst) return; // Windows startup is silent if the dock is already running.
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        bool reporting=false;
        app.DispatcherUnhandledException += (_,e)=>
        {
            try
            {
                Directory.CreateDirectory(ConfigStore.DirectoryPath);
                File.AppendAllText(Path.Combine(ConfigStore.DirectoryPath,"errors.log"),
                    DateTime.Now.ToString("O")+"  "+e.Exception+Environment.NewLine+Environment.NewLine);
            }
            catch {}
            e.Handled=true;
            if(reporting)return;
            reporting=true;
            MessageBox.Show("HamirDock encountered an error. Details saved to errors.log.\n"+e.Exception.Message,
                "Silo",MessageBoxButton.OK,MessageBoxImage.Error);
            reporting=false;
        };
        IdleManager.Load();
        var dock=new DockWindow(ConfigStore.Load());
        app.MainWindow=dock;
        dock.Show();
        if(args.Length>0&&args[0]=="--settings")dock.Dispatcher.BeginInvoke(new Action(dock.OpenSettings),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        app.Run();
    }
}
