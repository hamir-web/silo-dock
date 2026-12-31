using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
using WpfImage=System.Windows.Controls.Image;

namespace HamirDock;

internal sealed class DockWindow:GlassWindow
{
    private const int HandlePx=12;
    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMilliseconds(110)};
    private readonly Border _outer;
    private readonly Border _shadow;
    private readonly Grid _root;
    private readonly Grid _dockGrid=new();
    private Border? _outerIndicator, _edgeHandle;
    private bool _shadowVisible=true;
    private int _padLeftPx,_padRightPx;
    private System.Windows.Media.Imaging.BitmapSource? _glassRaw;
    private bool _glassPending;
    private long _glassAt;
    private readonly List<(Border Tile,ScaleTransform Scale,TranslateTransform Shift,int Index,int Section,int Local)> _tiles=new();
    private readonly List<(DockItem Item,Border Tile)> _tileLookup=new();
    private int _hoverIndex=-1;
    private int _hoverApplied=-1;
    private long _lastFileDrag;
    private long _fileDragSince;
    private long _lastInvite;
    private readonly TranslateTransform _nudge=new();
    private readonly List<Border> _edgePings=new();
    private bool _edgePulsing;
    private readonly Forms.NotifyIcon _tray;
    private Forms.Screen _screen;
    private bool _expanded;
    private bool _allowClose;
    private bool _holding;
    private double _progress;
    private double _linear;
    private long _lastTouch=Environment.TickCount64;
    private long _lastScreenProbe;
    private GlassWindow? _menu;
    private GroupWindow? _group;
    private Point _dragStart;
    private bool _dragArmed;
    private long _lastDragEnd;
    private bool _dragOutside;
    private DragGhostWindow? _floatGhost;
    private double _extBaseHeight;
    private readonly HashSet<DockItem> _freshGroups=new();
    private bool _idleNoticeShown;
    private long _lastUpdateProbe;
    private long _lastPositionCheck;
    private bool _holdPing;
    private long _holdStart;
    private System.Windows.Threading.DispatcherTimer? _holdTimer;
    private IntPtr _mouseHook;
    private MouseHookProc? _mouseProc;
    private delegate IntPtr MouseHookProc(int nCode,IntPtr wParam,IntPtr lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int idHook,MouseHookProc callback,IntPtr module,uint threadId);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook,int nCode,IntPtr wParam,IntPtr lParam);
    private readonly Grid _host;
    private FrameworkElement? _winterDecor;
    private FrameworkElement? _winterHat;
    private bool _updatePromptOpen;
    private bool _dragMode;
    private DockItem? _dragItem;
    private DockItem? _groupHoldTarget;
    private long _groupHoldStart;
    private DockItem? _dragTargetItem;
    private Border? _dragGhost;
    private Border? _extGhost;
    private int _extDropIndex=-1;
    private int _dragFromIndex=-1;

    internal DockWindow(DockConfig cfg):base(cfg)
    {
        Title="Silo";
        Topmost=true;
        ShowActivated=false;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Left=-4000;Top=-4000;Opacity=0;
        _screen=ResolveScreen();
        _shadow=new Border{Background=System.Windows.Media.Brushes.Black,IsHitTestVisible=false};
        _outer=Ui.Panel(Config,8,true);
        _outer.CornerRadius=EdgeRadius();
        _outer.Margin=new Thickness(0);
        _host=new Grid();
        _host.Children.Add(_dockGrid);
        _outer.Child=_host;
        _root=new Grid();
        _root.Children.Add(_shadow);
        _root.Children.Add(_outer);
        _root.RenderTransform=_nudge;
        Content=_root;
        _outer.MouseEnter+=(_,_)=>Touch();
        _root.PreviewMouseMove+=OnDockDragMove;
        _root.PreviewMouseLeftButtonUp+=OnDockDragEnd;
        _outer.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenMenu();};
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(RefreshScreen));
        Microsoft.Win32.SystemEvents.PowerModeChanged+=(_,e)=>{if(e.Mode==Microsoft.Win32.PowerModes.Resume)Dispatcher.BeginInvoke(new Action(RefreshScreen));};
        AllowDrop=true;
        DragOver+=OnRootDragOver;
        DragLeave+=(_,_)=>ClearExternalDrag();
        Drop+=OnRootDrop;
        var trayMenu=BuildTrayMenu();
        _tray=new Forms.NotifyIcon
        {
            Icon=LoadTrayIcon(),
            Visible=true,Text="Silo",ContextMenuStrip=trayMenu
        };
        _tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(Expand);
        _timer.Tick+=(_,_)=>Tick();
        Loaded+=(_,_)=>
        {
            _expanded=Config.AlwaysVisible;
            _progress=0;
            Rebuild();
            Dispatcher.BeginInvoke(new Action(()=>
            {
                Place();
                BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220))
                    {EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
                if(_expanded)RequestGlassCapture();
            }),DispatcherPriority.Loaded);
            _timer.Start();
            InstallHoldWatch();
        };
        Closing+=(_,e)=>
        {
            if(!_allowClose){e.Cancel=true;_expanded=false;_linear=0;_progress=0;Place();}
        };
        Closed+=(_,_)=>
        {
            _holdTimer?.Stop();
            if(_mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(_mouseHook);_mouseHook=IntPtr.Zero;}
        };
    }

    private Forms.ContextMenuStrip? _trayMenu;
    private Forms.ToolStripMenuItem? _trayUpdate;
    private Forms.ContextMenuStrip BuildTrayMenu()
    {
        var menu=new Forms.ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false};
        menu.Items.Add(TrayItem("Show Dock",()=>Expand()));
        menu.Items.Add(TrayItem("Add programs...",OpenPicker));
        menu.Items.Add(TrayItem("Settings...",OpenSettings));
        menu.Items.Add(TrayItem("Next monitor",NextMonitor));
        menu.Items.Add(new Forms.ToolStripSeparator());
        _trayUpdate=TrayItem("Update available",OpenUpdatePrompt);
        _trayUpdate.Visible=false;
        menu.Items.Add(_trayUpdate);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(TrayItem("Exit",Exit));
        _trayMenu=menu;
        ApplyTrayTheme();
        return menu;
    }
    private Forms.ToolStripMenuItem TrayItem(string text,Action action)
    {
        var item=new Forms.ToolStripMenuItem(text);
        item.Click+=(_,_)=>action();
        item.Padding=new Forms.Padding(6,3,10,3);
        return item;
    }
    // The tray menu is a WinForms control, so its colours are set explicitly
    // from the active dock theme.
    private void ApplyTrayTheme()
    {
        if(_trayMenu==null)return;
        var accent=Ui.AccentColor;
        var back=Ui.IsLightMode?System.Drawing.Color.FromArgb(248,249,252):System.Drawing.Color.FromArgb(24,28,38);
        var text=Ui.IsLightMode?System.Drawing.Color.FromArgb(24,28,38):System.Drawing.Color.FromArgb(247,248,251);
        var accentColor=System.Drawing.Color.FromArgb(accent.R,accent.G,accent.B);
        var hover=BlendColor(back,accentColor,0.24);
        _trayMenu.BackColor=back;
        _trayMenu.ForeColor=text;
        _trayMenu.Renderer=new TrayMenuRenderer(back,text,accentColor,hover);
        foreach(Forms.ToolStripItem item in _trayMenu.Items)
        {
            item.ForeColor=item==_trayUpdate?accentColor:text;
        }
    }
    private static System.Drawing.Color BlendColor(System.Drawing.Color a,System.Drawing.Color b,double t)=>System.Drawing.Color.FromArgb((int)(a.A+(b.A-a.A)*t),(int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    private void OpenUpdatePrompt()
    {
        var info=Updates.Latest;
        if(info==null||!Updates.IsNewer(info)||_updatePromptOpen)return;
        _updatePromptOpen=true;
        try
        {
            var window=new UpdatePromptWindow(Config,info);
            window.Closed+=(_,_)=>_updatePromptOpen=false;
            window.Show();
        }
        catch{_updatePromptOpen=false;}
    }
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var stream=System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/silo.ico"))?.Stream;
            if(stream!=null){using(stream)return new System.Drawing.Icon(stream,new System.Drawing.Size(32,32));}
        }
        catch{}
        return System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)??System.Drawing.SystemIcons.Application;
    }
    private CornerRadius EdgeRadius()=>Config.Edge=="Right"?new CornerRadius(Config.CornerRadius,0,0,Config.CornerRadius):new CornerRadius(0,Config.CornerRadius,Config.CornerRadius,0);
    private CornerRadius EdgeRadius(int extra)=>Config.Edge=="Right"?new CornerRadius(Config.CornerRadius+extra,0,0,Config.CornerRadius+extra):new CornerRadius(0,Config.CornerRadius+extra,Config.CornerRadius+extra,0);
    private void ShadowPadding(out int left,out int top,out int right,out int bottom)
    {
        left=top=right=bottom=0;
        if(Config.ShadowIntensity<=0)return;
        int extent=Config.ShadowBlur+Config.ShadowSpread;
        left=Math.Max(0,extent-Config.ShadowX);
        right=Math.Max(0,extent+Config.ShadowX);
        top=Math.Max(0,extent-Config.ShadowY);
        bottom=Math.Max(0,extent+Config.ShadowY);
    }
    private void RefreshScreen()
    {
        _screen=ResolveScreen();
        Rebuild();
        Place();
    }
    private Forms.Screen ResolveScreen()
    {
        return Forms.Screen.AllScreens.FirstOrDefault(x=>x.DeviceName.Equals(Config.MonitorDevice,StringComparison.OrdinalIgnoreCase))
            ??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
    }
    private double TileSize=>Math.Min(Config.IconSize+16,Config.DockWidth-16);
    private double SectionHeight=>35;
    private double LayoutHeight(Forms.Screen screen)
    {
        var scale=IsLoaded?VisualTreeHelper.GetDpi(this).DpiScaleY:1.0;
        return Math.Max(185,(screen.WorkingArea.Height-170)/scale);
    }
    private double HeightOf(DockItem item)=>item.Kind=="Section"?SectionHeight:TileSize+12;
    private List<List<DockItem>> Partition()
    {
        var result=new List<List<DockItem>>{new()};
        var y=0.0;
        var limit=LayoutHeight(_screen);
        foreach(var item in Config.Items)
        {
            double needed=HeightOf(item);
            if(y+needed>limit && result[^1].Count>0){result.Add(new());y=0;}
            result[^1].Add(item);y+=needed;
        }
        return result;
    }
    internal void Rebuild()
    {
        _screen=ResolveScreen();
        Ui.ApplyTheme(Config);
        // Glass panel = blurred snapshot of what is behind the dock + user tint.
        ApplyGlass();
        _outer.CornerRadius=EdgeRadius();
        _outer.BorderBrush=Ui.Brush(Ui.BorderColor(Config));
        _outer.BorderThickness=new Thickness(Config.BorderThickness);
        var dpi=IsLoaded?VisualTreeHelper.GetDpi(this):new DpiScale(1,1);
        ShadowPadding(out int padLeft,out int padTop,out int padRight,out int padBottom);
        if(Config.Theme=="Winter")padTop+=26;
        _outer.Margin=new Thickness(padLeft,padTop,padRight,padBottom);
        _padLeftPx=(int)Math.Round(padLeft*dpi.DpiScaleX);
        _padRightPx=(int)Math.Round(padRight*dpi.DpiScaleX);
        _shadow.CornerRadius=EdgeRadius(Config.ShadowSpread);
        _shadow.Opacity=Config.ShadowIntensity/100.0;
        _shadow.Effect=Config.ShadowBlur>0?new System.Windows.Media.Effects.BlurEffect{Radius=Config.ShadowBlur}:null;
        _shadowVisible=Config.ShadowIntensity>0;
        _shadow.Margin=new Thickness(
            padLeft-Config.ShadowSpread+Config.ShadowX,padTop-Config.ShadowSpread+Config.ShadowY,
            padRight-Config.ShadowSpread-Config.ShadowX,padBottom-Config.ShadowSpread-Config.ShadowY);
        var cols=Partition();
        // Avoid windows wider than the screen; the extra columns remain scrollable.
        var maxCols=Math.Max(1,(int)Math.Floor(_screen.WorkingArea.Width*.72/(Config.DockWidth*dpi.DpiScaleX)));
        var effective=Math.Min(cols.Count,maxCols);
        var previousHeight=Height;
        Width=effective*Config.DockWidth+padLeft+padRight;
        var largest=cols.Count==0?0:cols.Max(c=>c.Sum(i=>i.Kind=="Section"?SectionHeight:TileSize));
        // Height follows the tallest column but never drops below three cells.
        var chromeHeight=65.0+76+14;
        var wantedHeight=chromeHeight+Math.Max(3*TileSize,largest);
        var newHeight=Math.Min((_screen.WorkingArea.Height-18)/dpi.DpiScaleY-padTop-padBottom,wantedHeight)+padTop+padBottom;
        Height=newHeight;
        BeginAnimation(HeightProperty,IsLoaded&&previousHeight>40&&Math.Abs(previousHeight-newHeight)>0.5
            ?new DoubleAnimation(previousHeight,newHeight,TimeSpan.FromMilliseconds(220)){FillBehavior=FillBehavior.Stop,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}}
            :null);
        _dockGrid.Children.Clear();
        if(_group!=null&&!Config.Items.Any(i=>ReferenceEquals(i,_group.Group)||i.Children.Any(c=>ReferenceEquals(c,_group.Group))))_group.Close();
        _tiles.Clear();
        _tileLookup.Clear();
        _dockGrid.RowDefinitions.Clear();
        _dockGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(68)});
        _dockGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        _dockGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(76)});

        var logoWidth=Math.Min(42,Config.DockWidth-12);
        var logoRow=new Grid{Margin=new Thickness(0,10,0,0),Height=42,VerticalAlignment=VerticalAlignment.Top,Background=System.Windows.Media.Brushes.Transparent,Cursor=Cursors.Hand};
        // The product mark is its own fixed section; the divider sits 5px below it and 5px above the items.
        var logoDivider=new Border{Height=Ui.DividerThickness,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(10,0,10,5),
            Background=Ui.Brush(Ui.Accent(Config)),IsHitTestVisible=false};
        Grid.SetRow(logoDivider,0);_dockGrid.Children.Add(logoDivider);
        var logo=Ui.Logo(logoWidth,logoWidth);
        logo.HorizontalAlignment=HorizontalAlignment.Center;logo.VerticalAlignment=VerticalAlignment.Center;
        logo.IsHitTestVisible=false;
        logoRow.Children.Add(logo);
        // The product mark is a fixed shortcut into settings: it is never draggable or removable.
        logoRow.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;Touch();OpenSettings();};
        logoRow.MouseEnter+=(_,_)=>{Touch();logo.Opacity=.82;};
        logoRow.MouseLeave+=(_,_)=>logo.Opacity=1;
        Grid.SetRow(logoRow,0);_dockGrid.Children.Add(logoRow);
        var content=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Stretch ,VerticalAlignment=VerticalAlignment.Top};
        var ordered=Config.Edge=="Right"?cols.AsEnumerable().Reverse().ToArray():cols.ToArray();
        int runId=0;
        foreach(var list in ordered)
        {
            var stack=new StackPanel{Orientation=Orientation.Vertical,Width=Config.DockWidth,HorizontalAlignment=HorizontalAlignment.Center};
            var runs=SplitRuns(list);
            for(int r=0;r<runs.Count;r++)
            {
                if(r>0)stack.Children.Add(new Border{Height=5,IsHitTestVisible=false});
                var run=runs[r];
                var titled=run.Header!=null&&!string.IsNullOrWhiteSpace(run.Header.Name);
                // Titled sections underline their title; untitled ones get a boundary
                // line, and the first/last section in a column stays open.
                if(titled)stack.Children.Add(MakeSection(run.Header!));
                else if(r>0)stack.Children.Add(MakeSeparator());
                int local=0;
                foreach(var item in run.Items)
                {
                    stack.Children.Add(MakeTile(item,runId,local));
                    local++;
                }
                if(!titled&&run.Header!=null&&r<runs.Count-1)stack.Children.Add(MakeSeparator());
                runId++;
            }
            content.Children.Add(stack);
        }
        var clip=new ScrollViewer
        {
            Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            PanningMode=PanningMode.HorizontalOnly,Background=System.Windows.Media.Brushes.Transparent
        };
        Grid.SetRow(clip,1);_dockGrid.Children.Add(clip);
        if(Config.Edge=="Right")Dispatcher.BeginInvoke(new Action(clip.ScrollToRightEnd),DispatcherPriority.Loaded);
        var footer=new Grid{Margin=new Thickness(0,7,0,8)};
        footer.Children.Add(new Border{Height=Ui.DividerThickness,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(11,0,11,0),
            Background=Ui.Brush(Ui.Accent(Config)),IsHitTestVisible=false});
        var addGlyph=IconShapes.Plus(22,Ui.Brush(Ui.BorderColor(Config)));
        var add=new Border{Width=Math.Min(62,Config.DockWidth-20),Height=50,Background=System.Windows.Media.Brushes.Transparent,
            Cursor=Cursors.Hand,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Child=addGlyph};
        add.MouseEnter+=(_,_)=>addGlyph.Opacity=.72;
        add.MouseLeave+=(_,_)=>addGlyph.Opacity=1;
        add.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;OpenPicker();};
        footer.Children.Add(add);
        Grid.SetRow(footer,2);_dockGrid.Children.Add(footer);
        // A collapsed trigger must stay on the physical screen edge, but the
        // expanded active indicator belongs to the OUTER edge of the dock.
        // The former is right-aligned on a right dock; the latter is left-aligned.
        if(_edgeHandle!=null)_root.Children.Remove(_edgeHandle);
        foreach(var oldPing in _edgePings)_root.Children.Remove(oldPing);
        _edgePings.Clear();_edgePulsing=false;
        for(int i=0;i<3;i++)
        {
            var ping=new Border{Width=5,Height=64,Background=Ui.Brush(Ui.BorderColor(Config)),
                CornerRadius=new CornerRadius(2.5),Opacity=0,IsHitTestVisible=false,
                HorizontalAlignment=Config.Edge=="Right"?HorizontalAlignment.Left:HorizontalAlignment.Right,
                Margin=Config.Edge=="Right"?new Thickness(4,0,0,0):new Thickness(0,0,4,0),
                VerticalAlignment=VerticalAlignment.Center};
            _root.Children.Add(ping);
            _edgePings.Add(ping);
        }
        _edgeHandle=new Border{Width=5,Height=64,Background=Ui.Brush(Ui.BorderColor(Config)),
            CornerRadius=new CornerRadius(2.5),
            HorizontalAlignment=Config.Edge=="Right"?HorizontalAlignment.Left:HorizontalAlignment.Right,
            Margin=Config.Edge=="Right"?new Thickness(4,0,0,0):new Thickness(0,0,4,0),
            VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        _root.Children.Add(_edgeHandle);
        _outerIndicator=new Border{Width=4,Height=55,Background=Ui.Brush(Ui.BorderColor(Config)),
            CornerRadius=new CornerRadius(2),
            HorizontalAlignment=Config.Edge=="Right"?HorizontalAlignment.Left:HorizontalAlignment.Right,
            Margin=Config.Edge=="Right"?new Thickness(-2,0,0,0):new Thickness(0,0,-2,0),
            VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        Grid.SetRowSpan(_outerIndicator,3);_dockGrid.Children.Add(_outerIndicator);
        UpdateIndicators();
        ApplyWinterDecor();
        Dispatcher.BeginInvoke(new Action(()=>{ClipWindow();Place();}),DispatcherPriority.Loaded);
    }
    private void ApplyWinterDecor()
    {
        if(_winterDecor!=null){_host.Children.Remove(_winterDecor);_winterDecor=null;}
        if(_winterHat!=null){_host.Children.Remove(_winterHat);_winterHat=null;}
        if(Config.Theme!="Winter")return;
        bool mirror=Config.Edge!="Right";
        _winterDecor=BuildWinterDecor();
        _host.Children.Insert(0,_winterDecor);
        _winterHat=BuildWinterHat(mirror);
        _host.Children.Add(_winterHat);
    }
    private FrameworkElement BuildWinterHat(bool mirror)
    {
        var hat=BuildSantaHat(mirror);
        hat.HorizontalAlignment=HorizontalAlignment.Center;
        hat.VerticalAlignment=VerticalAlignment.Top;
        hat.Margin=mirror?new Thickness(4,-27,0,0):new Thickness(0,-27,4,0);
        return hat;
    }
    private FrameworkElement BuildWinterDecor()
    {
        var layer=new Grid{IsHitTestVisible=false};
        // Snow flakes drifting down behind the icons.
        var flakes=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
        var random=new Random(20261225);
        for(int i=0;i<42;i++)
        {
            double size=1.4+random.NextDouble()*2.4;
            double x=random.NextDouble()*Math.Max(60,Config.DockWidth-8);
            double duration=9.0+random.NextDouble()*9.0;
            double begin=random.NextDouble()*9.0;
            double sway=3+random.NextDouble()*6;
            var flake=new System.Windows.Shapes.Ellipse{Width=size,Height=size,Fill=Ui.B(215,255,255,255)};
            Canvas.SetLeft(flake,x);
            var group=new TransformGroup();
            var moveX=new TranslateTransform();
            var moveY=new TranslateTransform();
            group.Children.Add(moveX);group.Children.Add(moveY);
            flake.RenderTransform=group;
            var fall=new System.Windows.Media.Animation.DoubleAnimation(-14,720,TimeSpan.FromSeconds(duration))
            {
                RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(begin)
            };
            System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(fall,30);
            moveY.BeginAnimation(TranslateTransform.YProperty,fall);
            moveX.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(-sway,sway,TimeSpan.FromSeconds(1.3+random.NextDouble()))
            {
                AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(begin)
            });
            flakes.Children.Add(flake);
        }
        layer.Children.Add(flakes);
        // Snow resting on the bottom edge and around the + button.
        var snow=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M0,28 L0,13 C9,5 17,18 27,12 C37,6 47,19 58,12 C69,5 79,17 90,11 C95,8 97,8 100,6 L100,28 Z"),
            Fill=Ui.B(238,255,255,255),Stretch=Stretch.Fill,VerticalAlignment=VerticalAlignment.Bottom,Height=24
        };
        layer.Children.Add(snow);
        var mound=new System.Windows.Shapes.Ellipse{Width=52,Height=16,Fill=Ui.B(240,255,255,255),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,6)};
        layer.Children.Add(mound);
        bool mirror=Config.Edge!="Right";
        var snowman=WinterArt.Snowman(62);
        snowman.HorizontalAlignment=mirror?HorizontalAlignment.Right:HorizontalAlignment.Left;
        snowman.Margin=mirror?new Thickness(0,0,-6,2):new Thickness(-6,0,0,2);
        layer.Children.Add(snowman);
        return layer;
    }
    private static FrameworkElement BuildSantaHat(bool flip)
    {
        var bitmap=new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource=new Uri("pack://application:,,,/Assets/winter-hat.png",UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        var image=new WpfImage{Source=bitmap,Width=52,Height=43,Stretch=Stretch.Uniform,IsHitTestVisible=false};
        image.RenderTransformOrigin=new Point(0.5,0.5);
        var group=new TransformGroup();
        if(flip)group.Children.Add(new ScaleTransform(-1,1));
        group.Children.Add(new ScaleTransform(1.066,1.066));
        group.Children.Add(new TranslateTransform(-2,0));
        group.Children.Add(new RotateTransform(-10));
        image.RenderTransform=group;
        return image;
    }
    private static List<(DockItem? Header,List<DockItem> Items)> SplitRuns(List<DockItem> items)
    {
        var runs=new List<(DockItem? Header,List<DockItem> Items)>{(null,new List<DockItem>())};
        foreach(var item in items)
        {
            if(item.Kind=="Section")runs.Add((item,new List<DockItem>()));
            else runs[^1].Items.Add(item);
        }
        return runs.Where(x=>x.Header!=null||x.Items.Count>0).ToList();
    }
    private FrameworkElement MakeSeparator()
    {
        var host=new Grid{Height=Math.Max(13,Ui.DividerThickness+8)};
        host.Children.Add(new Border{Height=Ui.DividerThickness,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,10,0),
            Background=Ui.Brush(Ui.Accent(Config))});
        return host;
    }
    private FrameworkElement MakeSection(DockItem item)
    {
        var stack=new StackPanel{Height=SectionHeight,Margin=new Thickness(0,2,0,0),Tag=item};
        var label=Ui.Text(item.Name,10,true,Ui.Brush(Ui.Accent(Config)));
        label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new Thickness(6,0,6,0);
        label.MaxWidth=Math.Max(24,Config.DockWidth-14);
        label.TextTrimming=TextTrimming.CharacterEllipsis;
        label.ToolTip=item.Name;
        ToolTipService.SetInitialShowDelay(label,250);
        stack.Children.Add(label);
        stack.Children.Add(new Border{Height=Ui.DividerThickness,Margin=new Thickness(10,3,10,0),Background=Ui.Brush(Ui.Accent(Config))});
        AttachDragEvents(stack,item);
        return stack;
    }
    private FrameworkElement MakeTile(DockItem item,int section,int local)
    {
        var size=TileSize;
        var idle=IdleManager.IsIdle(item);
        var framed=item.Kind=="Group";
        var cellPadding=framed?4.0:6.0;
        // No outer gap between tiles: the hit area is edge-to-edge so hovering
        // never drops between icons. Breathing room comes from inner padding.
        var frame=new Border{CornerRadius=new CornerRadius(10),Background=System.Windows.Media.Brushes.Transparent};
        if(framed)
        {
            frame.Background=Ui.B(45,99,115,139);
            frame.BorderBrush=Ui.B(60,198,209,229);
            frame.BorderThickness=new Thickness(1);
        }
        var tile=new Border
        {
            Width=size,Height=size,Padding=new Thickness(cellPadding),
            HorizontalAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand,Tag=item,
            Background=System.Windows.Media.Brushes.Transparent
        };
        var inner=new Grid();
        if(item.Kind=="Group")
        {
            // Folder-style preview: the first four members sit in a 2x2 grid.
            double cell=(size-2*cellPadding-2)/2;
            var preview=new Grid{Width=size-2*cellPadding,Height=size-2*cellPadding,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            for(int i=0;i<2;i++){preview.ColumnDefinitions.Add(new ColumnDefinition());preview.RowDefinitions.Add(new RowDefinition());}
            var kids=item.Children.Take(4).ToList();
            for(int k=0;k<kids.Count;k++)
            {
                var kid=kids[k];
                var art=Ui.CustomIcon(kid)??Ui.PathIcon(kid.Path);
                FrameworkElement el;
                if(art!=null)
                {
                    var picture=new WpfImage{Source=art,Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
                    RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                    el=picture;
                }
                else el=IconShapes.Folder(cell-2,Ui.Brush(Ui.SoftGold));
                el.Width=cell;el.Height=cell;el.Margin=new Thickness(1);
                if(kids.Count==1){Grid.SetRow(el,0);Grid.SetColumn(el,0);Grid.SetRowSpan(el,2);Grid.SetColumnSpan(el,2);el.HorizontalAlignment=HorizontalAlignment.Center;el.VerticalAlignment=VerticalAlignment.Center;}
                else{Grid.SetRow(el,k/2);Grid.SetColumn(el,k%2);}
                preview.Children.Add(el);
            }
            inner.Children.Add(preview);
        }
        else
        {
            var iconSize=size-2*cellPadding-1;
            var custom=Ui.CustomIcon(item);
            bool folder=Directory.Exists(item.Path);
            ImageSource? artwork=custom??(folder?null:Ui.PathIcon(item.Path));
            if(artwork!=null)
            {
                var image=new WpfImage{Source=artwork,Width=iconSize,Height=iconSize,Stretch=Stretch.Uniform,SnapsToDevicePixels=true,
                    Opacity=idle?.42:1,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                image.Effect=IconGlow();
                inner.Children.Add(image);
            }
            else if(folder)
            {
                var folderIcon=IconShapes.Folder(iconSize-2,Ui.Brush(Ui.SoftGold));
                folderIcon.Opacity=idle?.42:1;
                folderIcon.Effect=IconGlow();
                inner.Children.Add(folderIcon);
            }
            else
            {
                var glyph=new TextBlock{Text="◈",FontSize=size/2,Foreground=Ui.Brush(Ui.SoftGold),Opacity=idle?.42:1,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                glyph.Effect=IconGlow();
                inner.Children.Add(glyph);
            }
            if(idle)
            {
                var badge=new Border{Background=Ui.B(235,38,92,160),CornerRadius=new CornerRadius(8),IsHitTestVisible=false,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,
                    Margin=new Thickness(0,0,0,1),Padding=new Thickness(5,1,5,1),Child=Ui.Text("Idle",8.5,true)};
                inner.Children.Add(badge);
            }
        }
        if(item.Locked)
        {
            var lockBadge=new TextBlock{Text="\uE72E",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=Math.Max(9,size*.22),
                Foreground=Ui.Brush(Ui.SoftGold),Opacity=.9,IsHitTestVisible=false,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,2,3,0)};
            inner.Children.Add(lockBadge);
        }
        frame.Child=inner;
        tile.Child=frame;
        _tileLookup.Add((item,tile));
        tile.MouseEnter+=(_,_)=>{Touch();if(framed){frame.BorderBrush=Ui.Brush(Ui.Accent(Config));frame.Background=Ui.B(94,149,119,56);}};
        tile.MouseLeave+=(_,_)=>{if(framed){frame.BorderBrush=Ui.B(60,198,209,229);frame.Background=Ui.B(45,99,115,139);}};
        tile.MouseLeftButtonUp+=(_,e)=>
        {
            if(_dragArmed||Environment.TickCount64-_lastDragEnd<350){_dragArmed=false;return;}
            if(item.Kind=="Group")OpenGroup(item);
            else{Bounce(item);ActivateOrLaunch(item);}
        };
        if(!framed)
        {
            var scale=new ScaleTransform(1,1);
            var shift=new TranslateTransform(0,0);
            tile.RenderTransformOrigin=new Point(.5,.5);
            tile.RenderTransform=new TransformGroup{Children={scale,shift}};
            int index=_tiles.Count;
            _tiles.Add((tile,scale,shift,index,section,local));
            tile.MouseEnter+=(_,_)=>{Touch();if(_dragMode)return;_hoverIndex=index;if(_progress>=.995){_hoverApplied=index;HoverTile(index);}};
            tile.MouseLeave+=(_,_)=>{if(_dragMode)return;if(_hoverIndex==index){_hoverIndex=-1;_hoverApplied=-1;}UnhoverTiles();};
        }
        AttachDragEvents(tile,item);
        return tile;
    }
    private const int ScaleDurationMs=240;
    // Thin accent-coloured halo that reads like a soft border under the icon.
    private System.Windows.Media.Effects.DropShadowEffect IconGlow()
        =>new(){Color=Ui.BorderColor(Config),ShadowDepth=0,BlurRadius=5,Opacity=1};
    private void HoverTile(int index)
    {
        // Hover motion only once the dock is fully open, and never under a file drag.
        if(_progress<.995||Environment.TickCount64-_lastFileDrag<450)return;
        var hovered=_tiles.FirstOrDefault(t=>t.Index==index);
        foreach(var entry in _tiles)
        {
            // Hover is scoped to the tile's own section; every other section rests.
            if(entry.Section!=hovered.Section)
            {
                RestTile(entry);
                continue;
            }
            if(entry.Index==index)
            {
                Animate(entry.Shift,TranslateTransform.YProperty,0,ScaleDurationMs,EasingMode.EaseOut);
                Animate(entry.Scale,ScaleTransform.ScaleXProperty,1.04,ScaleDurationMs,EasingMode.EaseOut);
                Animate(entry.Scale,ScaleTransform.ScaleYProperty,1.04,ScaleDurationMs,EasingMode.EaseOut);
            }
            else
            {
                int distance=Math.Abs(entry.Local-hovered.Local);
                double shrink=Math.Min(.9,distance*0.06);
                // Shrinking happens around each tile's centre, which widens the visual gap;
                // compensate that plus the 4px-per-step approach toward the hovered icon.
                double approach=distance*4+shrink*entry.Tile.Width*0.5;
                double pull=Math.Min(40,approach)*Math.Sign(hovered.Local-entry.Local);
                Animate(entry.Scale,ScaleTransform.ScaleXProperty,1-shrink,ScaleDurationMs,EasingMode.EaseOut);
                Animate(entry.Scale,ScaleTransform.ScaleYProperty,1-shrink,ScaleDurationMs,EasingMode.EaseOut);
                Animate(entry.Shift,TranslateTransform.YProperty,pull,ScaleDurationMs,EasingMode.EaseOut);
            }
        }
    }
    private void RestTile((Border Tile,ScaleTransform Scale,TranslateTransform Shift,int Index,int Section,int Local) entry)
    {
        if(Math.Abs(entry.Scale.ScaleX-1)>0.001)Animate(entry.Scale,ScaleTransform.ScaleXProperty,1,ScaleDurationMs,EasingMode.EaseOut);
        if(Math.Abs(entry.Scale.ScaleY-1)>0.001)Animate(entry.Scale,ScaleTransform.ScaleYProperty,1,ScaleDurationMs,EasingMode.EaseOut);
        if(Math.Abs(entry.Shift.Y)>0.05)Animate(entry.Shift,TranslateTransform.YProperty,0,ScaleDurationMs,EasingMode.EaseOut);
    }
    private void UnhoverTiles()
    {
        foreach(var entry in _tiles)RestTile(entry);
    }
    // Live reorder: the icon follows the cursor, other icons open a gap, drop bounces home.
    private bool StartDockDrag(DockItem item,FrameworkElement tile)
    {
        if(tile is not Border border)return false;
        var entry=_tiles.FirstOrDefault(t=>ReferenceEquals(t.Tile,border));
        if(entry.Tile==null)return false;
        _dragMode=true;_dragItem=item;_dragFromIndex=entry.Index;_dragTargetItem=null;_holding=true;_dragOutside=false;_groupHoldTarget=null;_groupHoldStart=0;
        foreach(var e in _tiles){e.Scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);e.Scale.ScaleX=1;e.Scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);e.Scale.ScaleY=1;e.Shift.BeginAnimation(TranslateTransform.YProperty,null);e.Shift.Y=0;}
        var dpi=VisualTreeHelper.GetDpi(border);
        var snapshot=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(border.ActualWidth*dpi.DpiScaleX)),Math.Max(1,(int)Math.Ceiling(border.ActualHeight*dpi.DpiScaleY)),
            dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
        var canvas=new DrawingVisual();
        using(var dc=canvas.RenderOpen())
            dc.DrawRectangle(new VisualBrush(border){Stretch=Stretch.Fill},null,new Rect(0,0,border.ActualWidth,border.ActualHeight));
        snapshot.Render(canvas);
        _dragGhost=new Border{Width=border.ActualWidth,Height=border.ActualHeight,CornerRadius=new CornerRadius(10),
            Background=new ImageBrush(snapshot),Opacity=.9,IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            RenderTransform=new TranslateTransform()};
        _root.Children.Add(_dragGhost);
        border.Opacity=0;
        var start=border.TransformToAncestor(_root).TransformBounds(new Rect(0,0,border.ActualWidth,border.ActualHeight));
        if(_dragGhost.RenderTransform is TranslateTransform init){init.X=start.X;init.Y=start.Y;}
        Mouse.Capture(_root,CaptureMode.SubTree);
        return true;
    }
    private void OnDockDragMove(object sender,MouseEventArgs e)
    {
        if(!_dragMode||_dragGhost==null)return;
        var point=e.GetPosition(_root);
        bool outside=point.X<0||point.Y<0||point.X>_root.ActualWidth||point.Y>_root.ActualHeight;
        if(_dragGhost.RenderTransform is TranslateTransform tr){tr.X=point.X-_dragGhost.Width/2;tr.Y=point.Y-_dragGhost.Height/2;}
        if(outside)
        {
            if(_floatGhost==null)_floatGhost=new DragGhostWindow();
            _floatGhost.ShowGhost(_dragGhost.Background,_dragGhost.Width,_dragGhost.Height,true);
            var dpi=VisualTreeHelper.GetDpi(this);
            var screen=PointToScreen(point);
            _floatGhost.MoveToScreen(screen.X,screen.Y,_dragGhost.Width*dpi.DpiScaleX,_dragGhost.Height*dpi.DpiScaleY);
        }
        else if(_floatGhost!=null&&_floatGhost.IsVisible)_floatGhost.Hide();
        if(outside!=_dragOutside)
        {
            _dragOutside=outside;
            _dragGhost.Opacity=outside?0:.95;
            if(outside)foreach(var e2 in _tiles)Animate(e2.Shift,TranslateTransform.YProperty,0,140,EasingMode.EaseOut);
        }
        if(outside){_groupHoldTarget=null;_groupHoldStart=0;return;}
        var hit=FindEntryAt(point,_dragItem);
        // While the gap preview moves the tile out from under the cursor nothing is
        // hit here; the pending group hold must survive that, so it is kept.
        if(hit.Tile==null)return;
        var target=hit.Tile.Tag as DockItem;
        if(target==null)return;
        var now=Environment.TickCount64;
        if(!ReferenceEquals(target,_dragTargetItem))
        {
            _dragTargetItem=target;
            PreviewReorderGap(hit.Index);
            _groupHoldTarget=target;_groupHoldStart=now;
            return;
        }
        if(_groupHoldTarget==null||!ReferenceEquals(_groupHoldTarget,target)||_groupHoldStart==0)
        {
            _groupHoldTarget=target;_groupHoldStart=now;
        }
    }
    // Keeping an icon over another one for a second groups them; keeping it over a
    // group folder for a second drops the icon into that group.
    private void CompleteHold(DockItem target)
    {
        var source=_dragItem;
        if(source==null||ReferenceEquals(source,target))return;
        var ghost=_dragGhost;_dragGhost=null;_dragMode=false;
        if(ghost!=null)_root.Children.Remove(ghost);
        if(_floatGhost!=null&&_floatGhost.IsVisible)_floatGhost.Hide();
        if(Mouse.Captured!=null)Mouse.Capture(null);
        foreach(var entry in _tiles)Animate(entry.Shift,TranslateTransform.YProperty,0,140,EasingMode.EaseOut);
        foreach(var pair in _tileLookup)pair.Tile.Opacity=1;
        _dragItem=null;_dragTargetItem=null;_holding=false;_groupHoldTarget=null;_groupHoldStart=0;
        _lastDragEnd=Environment.TickCount64;
        if(target.Kind=="Group")
        {
            Locate(source.Id,out var parent);
            if(parent==null||parent.Contains(target))return;
            parent.Remove(source);
            target.Children.Add(source);
            CleanupGroups();SaveAndRefresh();Touch();
            return;
        }
        if(source.Kind!="App"||target.Kind!="App")return;
        var name=PromptWindow.Ask(this,"Name your new group","New group");
        if(name==null)return;
        Locate(source.Id,out var sourceParent);
        if(sourceParent==null||!Config.Items.Contains(target))return;
        sourceParent.Remove(source);
        int targetIndex=Config.Items.IndexOf(target);
        if(targetIndex<0)return;
        Config.Items.RemoveAt(targetIndex);
        Config.Items.Insert(targetIndex,new DockItem{Kind="Group",Name=name,Children=new(){target,source}});
        CleanupGroups();SaveAndRefresh();Touch();
    }
    private void PreviewReorderGap(int to)
    {
        int from=_dragFromIndex;
        foreach(var entry in _tiles)
        {
            if(entry.Index==from)continue;
            double shift=0;
            if(from<to&&entry.Index>from&&entry.Index<=to)shift=-TileSize;
            else if(from>to&&entry.Index>=to&&entry.Index<from)shift=TileSize;
            Animate(entry.Shift,TranslateTransform.YProperty,shift,140,EasingMode.EaseOut);
        }
    }
    private (Border Tile,ScaleTransform Scale,TranslateTransform Shift,int Index,int Section,int Local) FindEntryAt(Point point,DockItem? exclude=null)
    {
        foreach(var entry in _tiles)
        {
            if(exclude!=null&&ReferenceEquals(entry.Tile.Tag,exclude))continue;
            try
            {
                var bounds=entry.Tile.TransformToAncestor(_root).TransformBounds(new Rect(0,0,entry.Tile.ActualWidth,entry.Tile.ActualHeight));
                if(bounds.Contains(point))return entry;
            }
            catch{}
        }
        return default;
    }
    // Escape aborts an icon drag and puts the icon back where it was.
    private void CancelDockDrag()
    {
        var ghost=_dragGhost;_dragGhost=null;_dragMode=false;
        if(ghost!=null)_root.Children.Remove(ghost);
        if(_floatGhost!=null&&_floatGhost.IsVisible)_floatGhost.Hide();
        if(Mouse.Captured!=null)Mouse.Capture(null);
        foreach(var entry in _tiles)Animate(entry.Shift,TranslateTransform.YProperty,0,140,EasingMode.EaseOut);
        foreach(var pair in _tileLookup)pair.Tile.Opacity=1;
        _dragItem=null;_dragTargetItem=null;_holding=false;_dragOutside=false;_groupHoldTarget=null;_groupHoldStart=0;Touch();
        if(Environment.TickCount64-_lastFileDrag>=450)StopHeartbeat();
    }
    private void OnDockDragEnd(object sender,MouseButtonEventArgs e)
    {
        if(!_dragMode)return;
        _lastDragEnd=Environment.TickCount64;
        var point=e.GetPosition(_root);
        var ghost=_dragGhost;_dragGhost=null;_dragMode=false;
        if(ghost!=null)_root.Children.Remove(ghost);
        if(_floatGhost!=null&&_floatGhost.IsVisible)_floatGhost.Hide();
        if(Mouse.Captured!=null)Mouse.Capture(null);
        if(Environment.TickCount64-_lastFileDrag>=450)StopHeartbeat();
        foreach(var entry in _tiles)if(entry.Index!=_dragFromIndex)Animate(entry.Shift,TranslateTransform.YProperty,0,140,EasingMode.EaseOut);
        foreach(var pair in _tileLookup)pair.Tile.Opacity=1;
        var source=_dragItem;_dragItem=null;_dragTargetItem=null;_holding=false;_dragOutside=false;_groupHoldTarget=null;_groupHoldStart=0;Touch();
        if(source==null)return;
        if(point.X<-2||point.Y<-2||point.X>_root.ActualWidth+2||point.Y>_root.ActualHeight+2)
        {
            foreach(var pair in _tileLookup)pair.Tile.Opacity=1;
            var dropped=Locate(source.Id,out var droppedParent);
            if(dropped!=null&&droppedParent!=null)
            {
                droppedParent.Remove(dropped);
                CleanupGroups();SaveAndRefresh();Touch();
                Dispatcher.BeginInvoke(new Action(()=>DesktopLinks.OfferShortcuts(this,Config,dropped)),System.Windows.Threading.DispatcherPriority.Background);
            }
            return;
        }
        var targetHit=FindEntryAt(point,source);
        var target=targetHit.Tile!=null?targetHit.Tile.Tag as DockItem:_dragTargetItem;
        if(target==null||ReferenceEquals(target,source))return;
        if(!Config.Items.Contains(source)||!Config.Items.Contains(target))return;
        // The pointer often ends over the gap rather than a tile, so fall back to the
        // remembered target and read the bounds from its own tile.
        var boundsTile=targetHit.Tile??_tileLookup.FirstOrDefault(t=>ReferenceEquals(t.Item,target)).Tile;
        if(boundsTile==null)return;
        var tb=boundsTile.TransformToAncestor(_root).TransformBounds(new Rect(0,0,boundsTile.ActualWidth,boundsTile.ActualHeight));
        bool after=point.Y>tb.Top+tb.Height/2;
        Config.Items.Remove(source);
        int index=Config.Items.IndexOf(target);
        if(index>=0)Config.Items.Insert(after?Math.Min(index+1,Config.Items.Count):index,source);
        SaveAndRefresh();
        Dispatcher.BeginInvoke(new Action(()=>Bounce(source)),System.Windows.Threading.DispatcherPriority.Loaded);
    }
    private void Bounce(DockItem item)
    {
        var entry=_tiles.FirstOrDefault(t=>ReferenceEquals(t.Tile.Tag,item));
        if(entry.Scale==null)return;
        var frames=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(340)};
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(0.9,KeyTime.FromPercent(0.3)));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(1.06,KeyTime.FromPercent(0.65)));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromPercent(1)));
        entry.Scale.BeginAnimation(ScaleTransform.ScaleXProperty,frames);
        entry.Scale.BeginAnimation(ScaleTransform.ScaleYProperty,frames);
    }
    private static void Animate(IAnimatable target,DependencyProperty property,double to,int milliseconds,EasingMode mode=EasingMode.EaseOut)
        =>target.BeginAnimation(property,new DoubleAnimation(to,TimeSpan.FromMilliseconds(milliseconds))
            {EasingFunction=new QuadraticEase{EasingMode=mode}});
    private void AttachDragEvents(FrameworkElement tile,DockItem item)
    {
        tile.PreviewMouseLeftButtonDown+=(_,e)=>{_dragStart=e.GetPosition(tile);_dragArmed=false;};
        tile.PreviewMouseMove+=(_,e)=>
        {
            if(item.Locked||_dragMode)return;
            if(e.LeftButton!=MouseButtonState.Pressed)return;
            if((e.GetPosition(tile)-_dragStart).Length<Math.Max(SystemParameters.MinimumHorizontalDragDistance,SystemParameters.MinimumVerticalDragDistance))return;
            if(StartDockDrag(item,tile))return;
            if(item.Kind=="Group")return;
            _dragArmed=true;_holding=true;
            try
            {
                var data=new System.Windows.DataObject("HamirDock.Internal",item.Id);
                System.Windows.DragDrop.DoDragDrop(tile,data,DragDropEffects.Move);
            }
            finally{_holding=false;_dragArmed=false;_lastDragEnd=Environment.TickCount64;Touch();}
        };
        tile.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenItemMenu(item,tile);};
        tile.AllowDrop=true;
        tile.DragOver+=(_,e)=>
        {
            e.Effects=e.Data.GetDataPresent("HamirDock.Internal")?DragDropEffects.Move:
                e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
            e.Handled=true;
            if(e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)){InviteDrop();ExternalDragOver(e);}
            else if(e.Data.GetDataPresent("HamirDock.Internal"))InternalDragOver(e);
            Touch();
        };
        tile.Drop+=(_,e)=>{e.Handled=true;TileDrop(item,e,tile);};
    }
    // A file drag from the desktop gets a soft 10px "drop here" bounce instead of the
    // busy per-icon hover motion, repeated while the drag hovers the dock.
    // A file drag from the desktop: while the dock is closed it only peeks 10px in
    // and out to call the user over; once the dock is open the yellow edge indicator
    // breathes in place instead of bouncing the whole dock.
    private void InviteDrop()
    {
        var now=Environment.TickCount64;
        if(_fileDragSince==0)_fileDragSince=now;
        _lastFileDrag=now;
        StartHeartbeat();
    }
    // While an icon is held for moving (or a file is dragged to the dock) the edge
    // handle itself pulses softly so the eye is drawn to the dock's place at the edge.
    private void StartHeartbeat(){}
    private void StopHeartbeat(){}
    // Press-and-hold anywhere (e.g. starting a drag on an icon) brings the ping up;
    // a plain click, double-click or right-click never does.
    private void InstallHoldWatch()
    {
        if(_mouseHook!=IntPtr.Zero)return;
        _mouseProc=OnGlobalMouse;
        _mouseHook=SetWindowsHookEx(14,_mouseProc,IntPtr.Zero,0);
    }
    private IntPtr OnGlobalMouse(int nCode,IntPtr wParam,IntPtr lParam)
    {
        if(nCode>=0)
        {
            var message=wParam.ToInt32();
            if(message==0x0201)StartHoldWatch();
            else if(message==0x0202)StopHoldWatch();
        }
        return CallNextHookEx(_mouseHook,nCode,wParam,lParam);
    }
    private void StartHoldWatch()
    {
        _holdStart=Environment.TickCount64;
        if(_holdTimer==null)
        {
            _holdTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
            _holdTimer.Tick+=(_,_)=>CheckHold();
        }
        _holdTimer.Start();
    }
    private void CheckHold()
    {
        var down=(Forms.Control.MouseButtons&Forms.MouseButtons.Left)!=0;
        if(!down){StopHoldWatch();return;}
        if(_holdPing||Environment.TickCount64-_holdStart<450)return;
        _holdPing=true;
        if(_progress<.02)StartEdgePulse();
    }
    private void StopHoldWatch()
    {
        _holdTimer?.Stop();
        if(!_holdPing)return;
        _holdPing=false;
        StopEdgePulse();
    }
    // Ping effect behind the yellow edge handle: echoes stretch out from the handle
    // one after another and fade away, while the handle itself stays the same width.
    private void StartEdgePulse()
    {
        if(_edgePulsing||_edgePings.Count==0)return;
        _edgePulsing=true;
        var duration=TimeSpan.FromMilliseconds(2200);
        for(int i=0;i<_edgePings.Count;i++)
        {
            var ping=_edgePings[i];
            var delay=TimeSpan.FromMilliseconds(i*500);
            var grow=new DoubleAnimation(64,170,duration){BeginTime=delay,RepeatBehavior=RepeatBehavior.Forever,
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
            var fade=new DoubleAnimation(0.7,0,duration){BeginTime=delay,RepeatBehavior=RepeatBehavior.Forever,
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}};
            ping.BeginAnimation(FrameworkElement.HeightProperty,grow);
            ping.BeginAnimation(UIElement.OpacityProperty,fade);
        }
    }
    private void StopEdgePulse()
    {
        if(!_edgePulsing)return;
        _edgePulsing=false;
        foreach(var ping in _edgePings)
        {
            ping.BeginAnimation(FrameworkElement.HeightProperty,null);
            ping.BeginAnimation(UIElement.OpacityProperty,null);
            ping.Opacity=0;
            ping.Height=64;
        }
    }
    // Dragging a file from the desktop over the dock shows the file icon under the
    // cursor and opens a gap at the spot where it would land.
    private void ExternalDragOver(DragEventArgs e)
    {
        if(e.Data.GetData(System.Windows.DataFormats.FileDrop) is not string[] files||files.Length==0)return;
        ShowDragGhost(Ui.PathIcon(files[0]),e.GetPosition(_root));
    }
    // An icon dragged out of a group window gets the same ghost + gap feedback as a file drag.
    private void InternalDragOver(DragEventArgs e)
    {
        if(e.Data.GetData("HamirDock.Internal") is not string id)return;
        var item=Locate(id,out _);
        if(item==null)return;
        ShowDragGhost(Ui.CustomIcon(item)??Ui.PathIcon(item.Path),e.GetPosition(_root));
    }
    private void ShowDragGhost(ImageSource? icon,Point point)
    {
        if(_extGhost==null)
        {
            var image=new WpfImage{Source=icon,Width=42,Height=42,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            _extGhost=new Border{Width=48,Height=48,CornerRadius=new CornerRadius(10),Background=Ui.B(60,0,0,0),
                Child=image,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                RenderTransform=new TranslateTransform()};
            _root.Children.Add(_extGhost);
        }
        else if(_extGhost.Child is WpfImage picture&&icon!=null)picture.Source=icon;
        if(_extGhost.RenderTransform is TranslateTransform tr){tr.X=point.X-_extGhost.Width/2;tr.Y=point.Y-_extGhost.Height/2;}
        PreviewExternalGap(point);
    }
    private void PreviewExternalGap(Point point)
    {
        int index=_tiles.Count;
        for(int i=0;i<_tiles.Count;i++)
        {
            var t=_tiles[i].Tile;
            try
            {
                var b=t.TransformToAncestor(_root).TransformBounds(new Rect(0,0,t.ActualWidth,t.ActualHeight));
                if(point.Y<b.Top+b.Height/2){index=i;break;}
            }
            catch{}
        }
        if(index==_extDropIndex)return;
        if(_extDropIndex<0){_extBaseHeight=Height;Height=_extBaseHeight+TileSize;}
        _extDropIndex=index;
        foreach(var entry in _tiles)Animate(entry.Shift,TranslateTransform.YProperty,entry.Index>=index?TileSize:0,120,EasingMode.EaseOut);
    }
    private void ClearExternalDrag()
    {
        if(_extGhost==null&&_extDropIndex<0)return;
        if(_extGhost!=null){_root.Children.Remove(_extGhost);_extGhost=null;}
        if(_extBaseHeight>0){Height=_extBaseHeight;_extBaseHeight=0;}
        _extDropIndex=-1;
        foreach(var entry in _tiles)Animate(entry.Shift,TranslateTransform.YProperty,0,120,EasingMode.EaseOut);
    }
    private void OnRootDragOver(object sender,DragEventArgs e)
    {
        e.Effects=e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)?DragDropEffects.Copy:
            e.Data.GetDataPresent("HamirDock.Internal")?DragDropEffects.Move:DragDropEffects.None;
        e.Handled=true;
        if(e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)){InviteDrop();ExternalDragOver(e);}
        else if(e.Data.GetDataPresent("HamirDock.Internal"))InternalDragOver(e);
        Touch();
    }
    private void OnRootDrop(object sender,DragEventArgs e)
    {
        ClearExternalDrag();
        if(e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) && e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
            AddPaths(files);
        else if(e.Data.GetDataPresent("HamirDock.Internal") && e.Data.GetData("HamirDock.Internal") is string id)
        {
            var source=Locate(id,out var parent);
            if(source!=null && parent!=null){parent.Remove(source);Config.Items.Add(source);ClearExternalDrag();SaveAndRefresh();}
        }
        e.Handled=true;
    }
    private void TileDrop(DockItem target,DragEventArgs e,FrameworkElement visual)
    {
        if(e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            if(e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files)
                AddPaths(files,target.Kind=="Group"?target:null);
            ClearExternalDrag();
            return;
        }
        if(!e.Data.GetDataPresent("HamirDock.Internal") || e.Data.GetData("HamirDock.Internal") is not string id)return;
        var source=Locate(id,out var parent);
        if(source==null||parent==null||source==target)return;
        var p=e.GetPosition(visual);
        if(target.Kind=="Group"&&source.Kind=="App")
        {
            parent.Remove(source);target.Children.Add(source);ClearExternalDrag();CleanupGroups();SaveAndRefresh();return;
        }
        // An icon dragged out of a group joins the dock at the gap shown under the cursor.
        parent.Remove(source);
        int index=Config.Items.IndexOf(target);
        if(index<0)Config.Items.Add(source);
        else
        {
            int gap=_extDropIndex>=0?_extDropIndex:_tiles.Count;
            bool after=target.Kind!="App" || (p.Y>visual.ActualHeight/2);
            Config.Items.Insert(index+(after&&gap>index?1:0),source);
        }
        ClearExternalDrag();CleanupGroups();SaveAndRefresh();
    }
    internal DockItem? Locate(string id,out List<DockItem>? parent)
    {
        var found=Config.Items.FirstOrDefault(i=>i.Id==id);
        if(found!=null){parent=Config.Items;return found;}
        foreach(var group in Config.Items.Where(i=>i.Kind=="Group"))
        {
            found=group.Children.FirstOrDefault(i=>i.Id==id);
            if(found!=null){parent=group.Children;return found;}
        }
        parent=null;return null;
    }
    private void CleanupGroups()
    {
        static void Prune(List<DockItem> list,HashSet<DockItem> fresh)
        {
            for(int i=list.Count-1;i>=0;i--)
            {
                var item=list[i];
                if(item.Kind!="Group")continue;
                Prune(item.Children,fresh);
                if(item.Children.Count==0)
                {
                    // A group with no members left is removed instead of staying as an empty folder.
                    if(!fresh.Contains(item))list.RemoveAt(i);
                }
                else fresh.Remove(item);
            }
        }
        Prune(Config.Items,_freshGroups);
    }
    internal void SaveAndRefresh()
    {
        CleanupGroups();
        try{ConfigStore.Save(Config);}catch(Exception ex){Ui.Message(this,"Could not save settings:\n"+ex.Message);}
        Rebuild();Touch();
    }
    internal void AddPaths(IEnumerable<string> paths,DockItem? group=null)
    {
        bool changed=false;
        var added=new List<DockItem>();
        foreach(var value in paths)
        {
            string path;
            try{path=Path.GetFullPath(value);}catch{continue;}
            if(!File.Exists(path)&&!Directory.Exists(path))continue;
            var label=System.IO.Path.GetFileNameWithoutExtension(path.TrimEnd('\\','/'));
            // Keep the shortcut itself: web-app shortcuts (Chrome/Edge --app-id) and
            // store links only launch correctly through the .lnk, and it carries the
            // icon location the target exe does not have. Store our own copy so the
            // dock keeps working after the desktop shortcut is removed.
            if(string.Equals(System.IO.Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase))path=DesktopLinks.ImportShortcut(path);
            if(Exists(path))continue;
            var entry=new DockItem{Kind="App",Name=label,Path=path};
            if(group!=null)group.Children.Add(entry);else Config.Items.Add(entry);
            added.Add(entry);changed=true;
        }
        if(changed)SaveAndRefresh();
        Expand();
        QueueDesktopCheck(added.ToArray());
    }
    internal void AddCatalogApps(IEnumerable<CatalogApp> apps,DockItem? group=null)
    {
        var changed=false;
        var added=new List<DockItem>();
        foreach(var app in apps)
        {
            if(string.IsNullOrWhiteSpace(app.Path))continue;
            var path=app.Path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)?DesktopLinks.ImportShortcut(app.Path):app.Path;
            if(Exists(path))continue;
            var item=new DockItem{Kind="App",Name=app.Name,Path=path};
            if(group!=null)group.Children.Add(item);else Config.Items.Add(item);
            added.Add(item);changed=true;
        }
        if(changed)SaveAndRefresh();
        Expand();
        QueueDesktopCheck(added.ToArray());
    }
    // Deferred so the drag source (Explorer, a picker dialog) has already returned.
    private void QueueDesktopCheck(DockItem[] added)
    {
        if(added.Length==0)return;
        Dispatcher.BeginInvoke(new Action(()=>DesktopLinks.HandleAdded(this,Config,added)),System.Windows.Threading.DispatcherPriority.Background);
    }
    private bool Exists(string path)=>Config.Items.Any(i=>i.Kind=="App"&&string.Equals(i.Path,path,StringComparison.OrdinalIgnoreCase) || i.Kind=="Group"&&i.Children.Any(c=>string.Equals(c.Path,path,StringComparison.OrdinalIgnoreCase)));
    private void Launch(DockItem item)
    {
        try
        {
            if(item.Path.StartsWith("shell:AppsFolder\\",StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo("explorer.exe",item.Path){UseShellExecute=true});
            }
            else
            {
                if(!File.Exists(item.Path)&&!Directory.Exists(item.Path))throw new FileNotFoundException("File or shortcut no longer exists.",item.Path);
                Process.Start(new ProcessStartInfo(item.Path){UseShellExecute=true,WorkingDirectory=Directory.Exists(item.Path)?item.Path:Path.GetDirectoryName(item.Path)??""});
            }
            Touch();
        }
        catch(Exception ex){Ui.Message(this,ex.Message,"Cannot launch application");}
    }
    internal void SendToIdle(DockItem item)
    {
        if(!IdleManager.IsRunning(item)){Ui.Message(this,"The application is not running.","Send to Idle");return;}
        if(!_idleNoticeShown)
        {
            _idleNoticeShown=true;
            var answer=System.Windows.MessageBox.Show(this,
                "While an application is Idle, its unsaved work stays only in memory. Save first — a crash or restart loses it.\n\nSend the running application to Idle?",
                "Send to Idle",MessageBoxButton.OKCancel,MessageBoxImage.Warning);
            if(answer!=MessageBoxResult.OK)return;
        }
        if(!IdleManager.TrySendToIdle(item,out var error))Ui.Message(this,error,"Send to Idle");
        Rebuild();Touch();
    }
    internal void ActivateItem(DockItem item)
    {
        if(!IdleManager.TryActivate(item,out var error) && error.Length>0)Ui.Message(this,error,"Activate");
        Rebuild();Touch();
    }
    internal void ActivateOrLaunch(DockItem item)
    {
        if(IdleManager.IsIdle(item))ActivateItem(item);
        else Launch(item);
    }
    private void OpenGroup(DockItem item)
    {
        if(_group!=null)
        {
            var same=ReferenceEquals(_group.Group,item);
            _group.Close();
            if(same)return;
        }
        var flyout=new GroupWindow(Config,item,ActivateOrLaunch,()=>SaveAndRefresh());
        _group=flyout;
        flyout.Owner=this;flyout.Closed+=(_,_)=>{_group=null;_holding=false;Touch();};
        flyout.Show();
        PlaceGroup(flyout,item);
        _holding=true;
    }
    private void PlaceGroup(GroupWindow flyout,DockItem item)
    {
        var dpi=VisualTreeHelper.GetDpi(this);
        flyout.Left=Config.Edge=="Right"?Left-flyout.Width-14:Left+Width+14;
        double top=Top+76;
        var tile=_tileLookup.FirstOrDefault(t=>ReferenceEquals(t.Item,item));
        if(tile.Tile!=null)
            top=tile.Tile.PointToScreen(new Point(0,0)).Y/dpi.DpiScaleY-18;
        var area=_screen.WorkingArea;
        flyout.Top=Math.Max(area.Top+8,Math.Min(top,area.Bottom-flyout.Height-8));
    }
    private void OpenItemMenu(DockItem item,FrameworkElement source)
    {
        var entries=new List<MenuEntry>();
        entries.Add(new MenuEntry{Label=item.Locked?"Unlock icon":"Lock icon",Glyph=item.Locked?"\uE785":"\uE72E",Action=()=>
        {
            item.Locked=!item.Locked;SaveAndRefresh();Touch();
        }});
        if(item.Kind=="Group")
        {
            entries.Add(new MenuEntry{Label="Open group",Glyph="\uE838",Action=()=>OpenGroup(item)});
            entries.Add(new MenuEntry{Label="Rename group...",Glyph="\uE70F",Action=()=>Rename(item)});
        }
        else if(item.Kind=="Section")entries.Add(new MenuEntry{Label="Rename section...",Glyph="\uE70F",Action=()=>Rename(item)});
        else
        {
            if(IdleManager.IsIdle(item))entries.Add(new MenuEntry{Label="Activate (resume)",Glyph="\uE768",Action=()=>ActivateItem(item)});
            else if(IdleManager.IsRunning(item))entries.Add(new MenuEntry{Label="Send to Idle",Glyph="\uE769",Action=()=>SendToIdle(item)});
            entries.Add(new MenuEntry{Label="Launch",Glyph="\uE768",Action=()=>Launch(item)});
            entries.Add(new MenuEntry{Label="Rename shortcut...",Glyph="\uE70F",Action=()=>Rename(item)});
        }
        entries.Add(new MenuEntry{Label="Move up",Glyph="\uE74A",Action=()=>MoveBy(item,-1)});
        entries.Add(new MenuEntry{Label="Move down",Glyph="\uE74B",Action=()=>MoveBy(item,1)});
        if(item.Kind=="Group")entries.Add(new MenuEntry{Label="Ungroup (keep applications)",Glyph="\uE8B7",Action=()=>Ungroup(item)});
        if(!item.Locked)entries.Add(new MenuEntry{Label="Remove from dock",Glyph="\uE74D",Danger=true,Action=()=>
        {
            Config.Items.Remove(item);SaveAndRefresh();
            Dispatcher.BeginInvoke(new Action(()=>DesktopLinks.OfferShortcuts(this,Config,item)),System.Windows.Threading.DispatcherPriority.Background);
        }});
        _holding=true;Expand();
        OpenPopupMenu(entries,()=>{_holding=false;Touch();});
    }
    private void Ungroup(DockItem group)
    {
        int n=Config.Items.IndexOf(group);if(n<0)return;
        Config.Items.RemoveAt(n);Config.Items.InsertRange(n,group.Children);SaveAndRefresh();
    }
    private void MoveBy(DockItem item,int delta)
    {
        int n=Config.Items.IndexOf(item);int next=n+delta;
        if(n<0||next<0||next>=Config.Items.Count)return;
        Config.Items.RemoveAt(n);Config.Items.Insert(next,item);SaveAndRefresh();
    }
    private void Rename(DockItem item)
    {
        var name=PromptWindow.Ask(this,"Rename "+item.Kind.ToLowerInvariant(),item.Name);
        if(name!=null){item.Name=name;SaveAndRefresh();}
    }
    internal void CreateGroup()
    {
        var name=PromptWindow.Ask(this,"New group name","My tools");
        if(name!=null){var created=new DockItem{Kind="Group",Name=name};_freshGroups.Add(created);Config.Items.Add(created);SaveAndRefresh();}
    }
    internal void CreateSection()
    {
        var name=PromptWindow.Ask(this,"Section title","Development");
        if(name!=null){Config.Items.Add(new DockItem{Kind="Section",Name=name});SaveAndRefresh();}
    }
    internal void OpenPicker()
    {
        _holding=true;Expand();
        try
        {
            var dialog=new PickerWindow(Config);
            dialog.Owner=this;
            if(dialog.ShowDialog()==true)AddCatalogApps(dialog.SelectedApps);
        }
        finally{_holding=false;Touch();}
    }
    internal void OpenFolder()
    {
        using var dlg=new Forms.FolderBrowserDialog{Description="Select a folder to pin to Silo"};
        _holding=true;
        try{if(dlg.ShowDialog()==Forms.DialogResult.OK)AddPaths(new[]{dlg.SelectedPath});}
        finally{_holding=false;Touch();}
    }
    internal void OpenSettings()
    {
        _holding=true;Expand();
        var backup=Config.Clone();
        try
        {
            var dialog=new SettingsWindow(Config,()=>Rebuild(),()=>_screen);
            dialog.Owner=this;
            if(dialog.ShowDialog()==true)SaveAndRefresh();
            else{Config.ApplyFrom(backup);Rebuild();}
        }
        finally{_holding=false;Touch();}
    }
    internal void OpenMenu()
    {
        if(_menu!=null){_menu.Close();return;}
        _holding=true;Expand();
        var menu=new DockMenuWindow(this,Config);
        _menu=menu;menu.Owner=this;
        menu.Closed+=(_,_)=>{_menu=null;_holding=false;Touch();};
        menu.Show();
        // Keep menu on screen, left of a right-edge dock.
        var left=Config.Edge=="Right"?Left-menu.Width-12:Left+Width+12;
        var area=_screen.WorkingArea;
        menu.Left=Math.Clamp(left,area.Left+3,Math.Max(area.Left+3,area.Right-menu.Width-3));
        menu.Top=Math.Clamp(Top+40,area.Top+4,Math.Max(area.Top+4,area.Bottom-menu.Height-4));
        menu.Activate();
    }
    internal void SetEdge(string edge){Config.Edge=edge;SaveAndRefresh();}
    internal void ToggleVisible(){Config.AlwaysVisible=!Config.AlwaysVisible;SaveAndRefresh();}
    internal void ToggleStartup()
    {
        try{Startup.Set(!Startup.Enabled());}
        catch(Exception ex){Ui.Message(this,ex.Message,"Startup");}
    }
    internal void SetScreen(Forms.Screen target)
    {
        Config.MonitorDevice=target.DeviceName;Config.FollowActiveMonitor=false;
        _screen=target;SaveAndRefresh();Expand();
    }
    internal void NextMonitor()
    {
        var all=Forms.Screen.AllScreens;
        var current=Array.FindIndex(all,s=>s.DeviceName==_screen.DeviceName);
        if(all.Length>1)SetScreen(all[(current+1+all.Length)%all.Length]);
    }
    internal void ToggleFollow()
    {
        Config.FollowActiveMonitor=!Config.FollowActiveMonitor;
        if(!Config.FollowActiveMonitor)Config.MonitorDevice=_screen.DeviceName;
        SaveAndRefresh();
    }
    protected override void OnSystemAccentChanged()
    {
        if(Config.Theme!="Windows")return;
        Config.BorderColor=Ui.HexColor(Ui.WindowsAccent());
        Ui.ApplyTheme(Config);
        Rebuild();
    }
    internal void Expand(){_expanded=true;_lastTouch=Environment.TickCount64;RequestGlassCapture();Place();}
    private void Touch(){_expanded=true;_lastTouch=Environment.TickCount64;}
    private void Tick()
    {
        if(!IsLoaded)return;
        var rect=_screen.Bounds;
        var point=Forms.Cursor.Position;
        var hwnd=new WindowInteropHelper(this).Handle;
        Native.GetWindowRect(hwnd,out var window);
        // Self-heal: if the shell (display change, DPI change, sleep) moved the window,
        // snap it back so the dock can never end up off screen or stuck behind.
        if(Environment.TickCount64-_lastPositionCheck>1000)
        {
            _lastPositionCheck=Environment.TickCount64;
            int pw=Math.Max(1,window.Right-window.Left),ph=Math.Max(1,window.Bottom-window.Top);
            int collapsedX,expandedX;
            if(Config.Edge=="Right"){collapsedX=_screen.Bounds.Right-HandlePx;expandedX=_screen.Bounds.Right-pw+_padRightPx;}
            else{collapsedX=_screen.Bounds.Left-pw+HandlePx;expandedX=_screen.Bounds.Left-_padLeftPx;}
            bool sliding=Config.AnimationStyle is "Slide" or "Both";
            int expectedX=sliding?collapsedX+(int)Math.Round((expandedX-collapsedX)*_progress):(_progress<=0.001?collapsedX:expandedX);
            int slot=_extDropIndex>=0?(int)TileSize:0;
            int expectedY=_screen.WorkingArea.Top+Math.Max(0,(_screen.WorkingArea.Height-(ph-slot))/2);
            if(Math.Abs(window.Left-expectedX)>2||Math.Abs(window.Top-expectedY)>2)Place();
            // Self-heal: a glass capture that never finished must not leave the
            // whole window invisible, and the dock must stay above other windows.
            if(_glassPending&&Environment.TickCount64-_glassAt>600){_glassPending=false;_root.Opacity=1;}
            if(!_glassPending&&_root.Opacity<1)_root.Opacity=1;
            Native.SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010);
        }
        bool inside=point.X>=window.Left&&point.X<window.Right&&point.Y>=window.Top&&point.Y<window.Bottom;
        bool near=Config.Edge=="Right"?point.X>=rect.Right-HandlePx-5&&point.X<=rect.Right:point.X>=rect.Left&&point.X<=rect.Left+HandlePx+5;
        near &= point.Y>=window.Top && point.Y<=window.Bottom;
        var now=Environment.TickCount64;
        bool wasExpanded=_expanded;
        bool fileDrag=now-_lastFileDrag<450;
        if(!fileDrag){_fileDragSince=0;if(!_dragMode)StopHeartbeat();}
        if(inside||near){_expanded=true;_lastTouch=now;}
        else if(!Config.AlwaysVisible&&!_holding&&now-_lastTouch>Config.HideDelayMs)_expanded=false;
        else if(Config.AlwaysVisible)_expanded=true;
        if(!_expanded&&_group!=null)_group.Close();
        if(_dragMode&&Keyboard.IsKeyDown(Key.Escape))CancelDockDrag();
        if(_dragMode&&_groupHoldTarget!=null&&_groupHoldStart>0&&now-_groupHoldStart>=1000){var held=_groupHoldTarget;_groupHoldStart=0;CompleteHold(held);}
        if(_expanded&&!wasExpanded)RequestGlassCapture();
        if(!_dragMode&&_progress>=.995&&_hoverIndex>=0&&_hoverApplied!=_hoverIndex){_hoverApplied=_hoverIndex;HoverTile(_hoverIndex);}
        var target=_expanded?1.0:0.0;
        if(Math.Abs(_linear-target)>.002)
        {
            // Time-based linear travel + smoothstep, so the first frame never jumps.
            var duration=Math.Max(110,460-Config.AnimationSpeed*4);
            _linear=Math.Clamp(_linear+Math.Sign(target-_linear)*(16.0/duration),0,1);
            if(Math.Abs(_linear-target)<.01)_linear=target;
            _progress=_linear*_linear*(3-2*_linear);
            _timer.Interval=TimeSpan.FromMilliseconds(16);
            Place();
        }
        else { _linear=target;_progress=_linear*_linear*(3-2*_linear);_timer.Interval=TimeSpan.FromMilliseconds(125); }
        // Probe foreground monitor no more than once a second (no polling hooks).
        if(Config.AutoUpdate)
        {
            if(_lastUpdateProbe==0)_lastUpdateProbe=now-6*60*60*1000+8000;
            else if(now-_lastUpdateProbe>6*60*60*1000){_lastUpdateProbe=now;_=CheckUpdatesAsync();}
        }
        if(Config.FollowActiveMonitor&&now-_lastScreenProbe>1000&&!_holding)
        {
            _lastScreenProbe=now;
            var foreground=Native.GetForegroundWindow();
            if(foreground!=IntPtr.Zero && foreground!=hwnd)
            {
                var s=Forms.Screen.FromHandle(foreground);
                if(s.DeviceName!=_screen.DeviceName){_screen=s;Rebuild();}
            }
        }
    }
    private async Task CheckUpdatesAsync()
    {
        var info=await Updates.CheckAsync();
        if(info==null||!Updates.IsNewer(info))return;
        Dispatcher.BeginInvoke(new Action(()=>
        {
            if(_trayUpdate!=null)
            {
                _trayUpdate.Text="Update available — v"+info.Version;
                _trayUpdate.Visible=true;
            }
            if(_updatePromptOpen||!Config.AutoUpdate)return;
            OpenUpdatePrompt();
        }));
    }
    private void Place()
    {
        if(!IsLoaded)return;
        var h=new WindowInteropHelper(this).Handle;
        if(h==IntPtr.Zero)return;
        Native.GetWindowRect(h,out var window);
        int pw=Math.Max(1,window.Right-window.Left),ph=Math.Max(1,window.Bottom-window.Top);
        var bounds=_screen.Bounds;
        var working=_screen.WorkingArea;
        int collapsedX,expandedX;
        if(Config.Edge=="Right")
        {
            collapsedX=bounds.Right-HandlePx;
            expandedX=bounds.Right-pw+_padRightPx;
        }
        else
        {
            collapsedX=bounds.Left-pw+HandlePx;
            expandedX=bounds.Left-_padLeftPx;
        }
        if(_winterDecor!=null)_winterDecor.Visibility=_progress>0.02?Visibility.Visible:Visibility.Collapsed;
        if(_winterHat!=null)_winterHat.Visibility=_progress>0.02?Visibility.Visible:Visibility.Collapsed;
        bool slide=Config.AnimationStyle is "Slide" or "Both";
        bool fade=Config.AnimationStyle is "Fade" or "Both";
        int x=slide?collapsedX+(int)Math.Round((expandedX-collapsedX)*_progress)
                   :(_progress<=0.001?collapsedX:expandedX);
        _outer.Opacity=fade?Math.Clamp(_progress,0,1):1.0;
        int slot=_extDropIndex>=0?(int)TileSize:0;
        int y=working.Top+Math.Max(0,(working.Height-(ph-slot))/2);
        Native.Move(h,x,y);
        SyncGlass();
        UpdateIndicators();
    }
    private int GlassTintAlpha()=>Ui.TintAlpha(Config);
    private void ApplyGlass()
    {
        if(_glassRaw==null){_outer.Background=Ui.Glass(Config);return;}
        var tint=Ui.GlassTint(Config);
        var image=GlassImage.Render(_glassRaw,Config.BlurStrength,tint,GlassTintAlpha());
        if(image==null){_outer.Background=Ui.Glass(Config);return;}
        _outer.Background=new ImageBrush(image){Stretch=Stretch.Fill};
    }
    private void RequestGlassCapture()
    {
        if(_glassRaw!=null||_glassPending)return;
        _glassPending=true;
        _glassAt=Environment.TickCount64;
        _root.Opacity=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
        timer.Tick+=(_,_)=>
        {
            timer.Stop();
            try
            {
                var dpi=VisualTreeHelper.GetDpi(this);
                int pw=(int)Math.Round(Width*dpi.DpiScaleX),ph=(int)Math.Round(Height*dpi.DpiScaleY);
                int left=Config.Edge=="Right"?_screen.Bounds.Right-pw+_padRightPx:_screen.Bounds.Left-_padLeftPx;
                int top=_screen.WorkingArea.Top+Math.Max(0,(_screen.WorkingArea.Height-ph)/2);
                int insetLeft=(int)Math.Round(_outer.Margin.Left*dpi.DpiScaleX),insetTop=(int)Math.Round(_outer.Margin.Top*dpi.DpiScaleY);
                int insetRight=(int)Math.Round(_outer.Margin.Right*dpi.DpiScaleX),insetBottom=(int)Math.Round(_outer.Margin.Bottom*dpi.DpiScaleY);
                _glassRaw=GlassImage.Capture(left+insetLeft,top+insetTop,Math.Max(1,pw-insetLeft-insetRight),Math.Max(1,ph-insetTop-insetBottom));
                ApplyGlass();
            }
            catch{}
            finally{_root.Opacity=1;_glassPending=false;}
        };
        timer.Start();
    }
    private void UpdateIndicators()
    {
        if(_edgeHandle!=null)_edgeHandle.Opacity=Math.Clamp(1-_progress*3,0,1);
        if(_progress<.02&&_holdPing)StartEdgePulse();else StopEdgePulse();
        if(_outerIndicator!=null)_outerIndicator.Opacity=Math.Clamp((_progress-.7)*3.34,0,1);
        _outer.Opacity=Math.Clamp(_linear*2.4,0,1);
        var collapsed=_progress<0.02;
        _outer.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
        _shadow.Visibility=collapsed||!_shadowVisible?Visibility.Collapsed:Visibility.Visible;
        if(collapsed)_glassRaw=null;
    }
    internal void Exit()
    {
        IdleManager.ResumeAll();
        _allowClose=true;_timer.Stop();_tray.Visible=false;_tray.Dispose();
        _menu?.Close();_group?.Close();Close();System.Windows.Application.Current.Shutdown();
    }
}
