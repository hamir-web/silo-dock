using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HamirDock;

// Small prompt shown automatically when a newer release is published.
internal sealed class UpdatePromptWindow:DialogGlass
{
    private readonly UpdateInfo _info;
    private readonly Button _action;
    private readonly TextBlock _status;
    private bool _busy;

    internal UpdatePromptWindow(DockConfig cfg,UpdateInfo info):base(cfg)
    {
        _info=info;
        Title="Silo update";
        Width=440;
        Height=246;
        Topmost=true;
        var shell=Ui.Panel(cfg,12,true);
        shell.Padding=new Thickness(22);
        var stack=new StackPanel();
        shell.Child=stack;
        Content=shell;
        stack.Children.Add(Ui.Text("Update available",20,true));
        stack.Children.Add(new Border{Height=6});
        stack.Children.Add(Ui.Text($"Silo {info.Version} is available — you have {Updates.CurrentVersion}.",12.5,false,Ui.Brush(Ui.Muted)));
        stack.Children.Add(new Border{Height=14});
        _status=Ui.Text("Download starts when you confirm.",11.5,false,Ui.Brush(Ui.SoftGold));
        stack.Children.Add(_status);
        stack.Children.Add(new Border{Height=18});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        buttons.Children.Add(Ui.Button("Later",Close,cfg));
        _action=Ui.Button("Update now",()=>{_=RunAsync();},cfg,13,true);
        buttons.Children.Add(_action);
        stack.Children.Add(buttons);
    }

    private async Task RunAsync()
    {
        if(_busy)return;
        _busy=true;
        _action.IsEnabled=false;
        try
        {
            if(string.IsNullOrWhiteSpace(_info.AssetUrl))
            {
                _status.Text="No installer attached to this release.";
                _busy=false;
                _action.IsEnabled=true;
                return;
            }
            var progress=new Progress<double>(value=>_action.Content=$"Downloading {value*100:0}%");
            var path=await Updates.DownloadAsync(_info,progress);
            _status.Text="Download complete — starting the installer.";
            Updates.Install(path);
            Close();
        }
        catch(Exception ex)
        {
            _status.Text="Update failed: "+ex.Message;
            _action.Content="Retry";
            _action.IsEnabled=true;
            _busy=false;
        }
    }
}
