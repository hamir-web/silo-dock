using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Composition;
using Windows.Graphics;
using Windows.UI;
using WinRT;
using Microsoft.UI.Windowing;
using WinRT.Interop;

namespace HamirDock.GlassHost;
public sealed partial class MainWindow : Window
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _configuration;
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    private readonly IntPtr _hwnd;
    public MainWindow()
    {
        InitializeComponent();
        _hwnd=WindowNative.GetWindowHandle(this);
        if(AppWindow.Presenter is OverlappedPresenter presenter) {
            presenter.SetBorderAndTitleBar(false,false);
            presenter.IsResizable=false; presenter.IsMaximizable=false; presenter.IsMinimizable=false;
        }
        var corner=2;DwmSetWindowAttribute(_hwnd,33,ref corner,sizeof(int));
        // Exact calibrated values: no native tint, luminosity 54%, charcoal overlay 48%.
        _configuration=new SystemBackdropConfiguration{IsInputActive=true,Theme=SystemBackdropTheme.Dark};
        if(DesktopAcrylicController.IsSupported()) {
            _controller=new DesktopAcrylicController{
                TintColor=Color.FromArgb(255,0x17,0x20,0x2C),
                TintOpacity=0.00f, LuminosityOpacity=0.54f};
            _controller.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>());
            _controller.SetSystemBackdropConfiguration(_configuration);
        }
        AppWindow.MoveAndResize(new RectInt32(-32000,-32000,100,100));
        Console.Out.WriteLine("READY|"+_hwnd.ToInt64());Console.Out.Flush();
        _=Task.Run(ReadCommands);
        Closed+=(_,_)=>_controller?.Dispose();
    }
    private async Task ReadCommands()
    {
        try {
            string? line;
            while((line=await Console.In.ReadLineAsync())!=null) {
                string command=line;
                DispatcherQueue.TryEnqueue(()=>ApplyCommand(command));
            }
        }catch(Exception ex){Console.Error.WriteLine(ex);}
        DispatcherQueue.TryEnqueue(()=>Close());
    }
    private void ApplyCommand(string command)
    {
        var p=command.Split('|');
        if(p[0]=="QUIT"){Close();return;}
        if(p[0]=="HIDE"){ShowWindow(_hwnd,0);return;}
        if(p.Length==6 && p[0]=="SHOW" && int.TryParse(p[1],out int x) &&
           int.TryParse(p[2],out int y) && int.TryParse(p[3],out int w) && int.TryParse(p[4],out int h)) {
            AppWindow.MoveAndResize(new RectInt32(x,y,Math.Max(1,w),Math.Max(1,h)));
            ShowWindow(_hwnd,8); // SW_SHOWNA: never steal focus from the dock
            if(long.TryParse(p[5],out long foreground))
                SetWindowPos(_hwnd,new IntPtr(foreground),0,0,0,0,0x0001|0x0002|0x0010); // immediately below WPF
        }
    }
}