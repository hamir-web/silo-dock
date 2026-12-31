using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace HamirDock;

// The dock window is clipped to its own bounds, so a ghost that follows the cursor
// past the dock edge has to live in its own little click-through window.
internal sealed class DragGhostWindow:Window
{
    private readonly Border _box=new Border{CornerRadius=new CornerRadius(10),IsHitTestVisible=false};

    internal DragGhostWindow()
    {
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        ShowInTaskbar=false;
        Topmost=true;
        Focusable=false;
        IsHitTestVisible=false;
        ShowActivated=false;
        ResizeMode=ResizeMode.NoResize;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Content=_box;
    }

    internal void ShowGhost(Brush background,double width,double height,bool removing)
    {
        Width=width;Height=height;
        _box.Background=background;
        _box.BorderThickness=removing?new Thickness(2):new Thickness(0);
        _box.BorderBrush=removing?Ui.Brush(Color.FromRgb(226,84,84)):null;
        if(!IsVisible)Show();
    }

    internal void MoveToScreen(double centerX,double centerY,double widthPx,double heightPx)
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==IntPtr.Zero)return;
        Native.Move(handle,(int)Math.Round(centerX-widthPx/2),(int)Math.Round(centerY-heightPx/2));
    }
}
