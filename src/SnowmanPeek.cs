using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace HamirDock;

// Winter theme easter egg: while the dock is collapsed the snowman plays
// hide & seek — his head leans out from behind the screen edge, looks in,
// blinks, and ducks back.
internal sealed class SnowmanPeekWindow : Window
{
    private const double HeadWidth=78;
    private const double HeadHeight=64;
    private const double FullHeight=150;
    private const double CropLeft=-18;
    private const double CropTop=-2;
    private const int InMs=380;
    private const int OutAtMs=1880;
    private const int OutMs=420;
    private const int TotalMs=2310;
    private readonly TranslateTransform _slide=new();
    private readonly RotateTransform _tilt=new(0);
    private readonly ScaleTransform _blink=new(1,1);
    private readonly DispatcherTimer _timer=new() {Interval=TimeSpan.FromMilliseconds(16)};
    private bool _playing;
    private bool _fromLeft;
    private long _start;

    internal SnowmanPeekWindow()
    {
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        ShowInTaskbar=false;
        ShowActivated=false;
        ResizeMode=ResizeMode.NoResize;
        Focusable=false;
        IsHitTestVisible=false;
        Topmost=true;
        Width=HeadWidth;
        Height=HeadHeight;
        var snowman=WinterArt.Snowman(FullHeight);
        var stage=new Canvas{Width=HeadWidth,Height=HeadHeight,ClipToBounds=true};
        Canvas.SetLeft(snowman,CropLeft);
        Canvas.SetTop(snowman,CropTop);
        stage.Children.Add(snowman);
        var group=new TransformGroup();
        group.Children.Add(_blink);
        group.Children.Add(_tilt);
        stage.RenderTransformOrigin=new Point(0.5,1);
        stage.RenderTransform=group;
        var host=new Grid{RenderTransform=_slide};
        host.Children.Add(stage);
        Content=host;
        Visibility=Visibility.Hidden;
        _timer.Tick+=(_,_)=>Step();
    }

    internal void Peek(System.Drawing.Rectangle area,bool fromLeft)
    {
        if(_playing)return;
        _playing=true;
        _fromLeft=fromLeft;
        Left=fromLeft?area.Left:area.Right-HeadWidth;
        Top=area.Top+area.Height*0.62-HeadHeight*0.7;
        _start=Environment.TickCount64;
        Apply(0);
        Visibility=Visibility.Visible;
        _timer.Start();
    }

    internal void Cancel()
    {
        if(!_playing)return;
        _timer.Stop();
        _playing=false;
        Visibility=Visibility.Hidden;
    }

    private void Step()
    {
        double t=Environment.TickCount64-_start;
        if(t>=TotalMs){Cancel();return;}
        Apply(t);
    }

    private void Apply(double t)
    {
        double hidden=_fromLeft?-HeadWidth:HeadWidth;
        double sign=_fromLeft?1:-1;
        double out01=Appear(t);
        _slide.X=hidden*(1-out01);
        _tilt.Angle=sign*14*(1-out01)+sign*7*Pulse(t,880,520);
        _blink.ScaleY=1-Blink(t,620,240)-Blink(t,1120,240);
    }

    private static double Appear(double t)
    {
        if(t<=0)return 0;
        if(t<InMs){double u=t/InMs;return 1-(1-u)*(1-u)*(1-u);}
        if(t<OutAtMs)return 1;
        if(t<OutAtMs+OutMs){double u=(t-OutAtMs)/OutMs;return 1-u*u;}
        return 0;
    }

    private static double Pulse(double t,double start,double length)
    {
        if(t<start||t>start+length)return 0;
        return Math.Sin(Math.PI*(t-start)/length);
    }

    private static double Blink(double t,double start,double length)
    {
        if(t<start||t>start+length)return 0;
        return 0.2*Math.Sin(Math.PI*(t-start)/length);
    }
}
