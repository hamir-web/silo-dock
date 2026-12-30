using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using WpfColor=System.Windows.Media.Color;
using WpfImage=System.Windows.Controls.Image;

namespace HamirDock;

internal static class Ui
{
    internal static readonly WpfColor Gold=WpfColor.FromRgb(243,184,23);
    internal static bool IsLightMode;
    internal static WpfColor AccentColor=Gold;
    internal static double DividerThickness=1;
    internal static WpfColor SoftGold=>Tint(AccentColor,IsLightMode?-.5:.34);
    internal static WpfColor White=>IsLightMode?WpfColor.FromRgb(24,28,38):WpfColor.FromRgb(247,248,251);
    internal static WpfColor Muted=>IsLightMode?WpfColor.FromRgb(58,70,88):WpfColor.FromRgb(171,183,199);
    internal static SolidColorBrush Brush(WpfColor c)=>new(c);
    internal static SolidColorBrush B(byte a,byte r,byte g,byte b)=>new(WpfColor.FromArgb(a,r,g,b));
    internal static SolidColorBrush WithAlpha(byte a,WpfColor c)=>B(a,c.R,c.G,c.B);
    internal static WpfColor Tint(WpfColor c,double amount)
        =>amount>=0?Blend(c,WpfColor.FromRgb(255,255,255),amount):Blend(c,WpfColor.FromRgb(0,0,0),-amount);
    internal static void ApplyTheme(DockConfig cfg){IsLightMode=IsLight(cfg);AccentColor=Accent(cfg);DividerThickness=Math.Clamp(cfg.DividerThickness,0.5,5);}
    internal static SolidColorBrush CardBg(bool preview=false)=>IsLightMode?B(176,255,255,255):(preview?B(28,12,22,36):B(25,11,19,32));
    internal static SolidColorBrush CardBorder()=>IsLightMode?B(120,120,132,152):B(105,225,199,139);
    internal static SolidColorBrush FieldBg()=>IsLightMode?B(232,255,255,255):B(90,19,26,38);
    internal static SolidColorBrush FieldBorder()=>IsLightMode?B(150,128,138,158):B(101,206,214,224);
    internal static SolidColorBrush TrackBg()=>IsLightMode?B(110,118,132,156):B(95,180,191,211);
    internal static SolidColorBrush Hairline()=>IsLightMode?B(64,60,70,92):B(38,208,215,228);
    internal static bool IsLight(DockConfig cfg)
    {
        if(cfg.Mode=="Light")return true;
        if(cfg.Mode=="Dark")return false;
        try
        {
            using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value&&value!=0;
        }
        catch{return false;}
    }
    // The user's Windows accent colour (DWM AccentColor is stored as 0xAABBGGRR).
    internal static WpfColor WindowsAccent()
    {
        try
        {
            using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if(key?.GetValue("AccentColor") is int raw)
            {
                byte r=(byte)(raw&0xFF),g=(byte)((raw>>8)&0xFF),b=(byte)((raw>>16)&0xFF);
                return WpfColor.FromRgb(r,g,b);
            }
        }
        catch{}
        return Gold;
    }
    internal static WpfColor Accent(DockConfig cfg)
    {
        if(cfg.Theme=="Windows")return WindowsAccent();
        if(TryColor(cfg.BorderColor,out var custom))return custom;
        return cfg.Theme=="Midnight"? WpfColor.FromRgb(126,199,255):cfg.Theme=="Light"?WpfColor.FromRgb(187,121,12):Gold;
    }
    internal static WpfColor BackgroundColor(DockConfig cfg)=>TryColor(cfg.BackgroundColor,out var custom)?custom:WpfColor.FromRgb(11,20,33);
    private static WpfColor Blend(WpfColor from,WpfColor to,double amount)
    {
        return WpfColor.FromRgb(
            (byte)Math.Round(from.R+(to.R-from.R)*amount),
            (byte)Math.Round(from.G+(to.G-from.G)*amount),
            (byte)Math.Round(from.B+(to.B-from.B)*amount));
    }
    internal static WpfColor GlassTint(DockConfig cfg)
    {
        var background=BackgroundColor(cfg);
        if(IsLight(cfg))return Blend(background,WpfColor.FromRgb(244,247,251),.8);
        return background;
    }
    internal static bool TryColor(string? value,out WpfColor color)
    {
        color=Gold;
        if(string.IsNullOrWhiteSpace(value))return false;
        try
        {
            if(ColorConverter.ConvertFromString(value.Trim()) is WpfColor parsed){color=parsed;return true;}
        }
        catch{}
        return false;
    }
    internal static WpfColor BorderColor(DockConfig cfg)=>TryColor(cfg.BorderColor,out var color)?color:Accent(cfg);
    internal static string HexColor(WpfColor color)=>color.A<255?$"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}":$"#{color.R:X2}{color.G:X2}{color.B:X2}";
    internal static int TintAlpha(DockConfig cfg)
    {
        var background=BackgroundColor(cfg);
        if(background.A<255)return background.A;
        return Math.Clamp((int)Math.Round((100-cfg.GlassOpacity)*2.55),0,255);
    }
    // A genuinely translucent WPF foreground. The separate native HWND behind this
    // layer owns the OS Acrylic material; gradients and opaque WPF pixels must not
    // obscure that backdrop. Transparency means percent of glass visibility.
    internal static Brush Glass(DockConfig cfg)
    {
        int alpha=Math.Clamp((100-cfg.GlassOpacity)*2+9+(40-cfg.BlurStrength)/3,13,104);
        var tint=GlassTint(cfg);
        return B((byte)alpha,tint.R,tint.G,tint.B);
    }
    internal static Brush Surface()=>B(38,13,22,36);
    internal static Border Panel(DockConfig cfg,double radius=12,bool glow=false)
    {
        var accent=BorderColor(cfg);
        return new Border
        {
            CornerRadius=new CornerRadius(Math.Clamp(cfg.CornerRadius,5,10)),
            BorderThickness=new Thickness(Math.Max(1,cfg.BorderThickness)),
            BorderBrush=new LinearGradientBrush(new GradientStopCollection{
                new(WpfColor.FromArgb(glow?(byte)204:(byte)86,accent.R,accent.G,accent.B),0),
                new(WpfColor.FromArgb(108,235,239,247),.43),
                new(WpfColor.FromArgb(95,accent.R,accent.G,accent.B),1)
            },new Point(0,0),new Point(1,1)),
            // The DWM window already provides a compositor-backed Acrylic surface.
            // Avoid an off-screen WPF DropShadowEffect on the entire panel: it forces
            // a full-panel intermediate surface which may hide the native material.
            Background=Glass(cfg)
        };
    }
    internal static TextBlock Text(string text,double size=13,bool bold=false,Brush? color=null)
        =>new(){Text=text,FontSize=size+2,FontFamily=new FontFamily("Roboto, Segoe UI"),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            Foreground=color??Brush(White),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    internal static Button Button(string text,Action click,DockConfig cfg,double font=13,bool emph=false,string? icon=null)
    {
        var family=new FontFamily("Roboto, Segoe UI");
        var weight=emph?FontWeights.SemiBold:FontWeights.Normal;
        var colour=emph?Brush(SoftGold):Brush(White);
        var b=new Button{Content=text,Cursor=Cursors.Hand,FontSize=font,FontFamily=family,
            FontWeight=weight,Foreground=colour,
            Background=WithAlpha(emph?(byte)(IsLightMode?120:96):(byte)(IsLightMode?54:42),AccentColor),
            BorderBrush=WithAlpha(emph?(byte)235:(byte)110,AccentColor),BorderThickness=new Thickness(1),
            Padding=new Thickness(12,6,12,6),Margin=new Thickness(3),HorizontalContentAlignment=HorizontalAlignment.Center};
        var label=new TextBlock{Text=text,FontFamily=family,FontSize=font+1.5,FontWeight=weight,Foreground=colour,VerticalAlignment=VerticalAlignment.Center};
        if(icon!=null)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var glyph=SvgIcons.Make(icon,font+3.5,colour);
            if(glyph!=null){glyph.Margin=new Thickness(0,0,6,0);row.Children.Add(glyph);}
            row.Children.Add(label);
            b.Content=row;
        }
        else b.Content=label;
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));
        border.Name="bg";
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        presenter.SetBinding(ContentPresenter.MarginProperty,new System.Windows.Data.Binding("Padding") {RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.AppendChild(presenter);
        template.VisualTree=border;
        var hover=new Trigger{Property=System.Windows.Controls.Button.IsMouseOverProperty,Value=true};
        hover.Setters.Add(new Setter(Border.BackgroundProperty,WithAlpha(IsLightMode?(byte)150:(byte)128,AccentColor),"bg"));
        template.Triggers.Add(hover);
        b.Template=template;
        b.Click+=(_,_)=>click();
        return b;
    }
    internal static WpfImage Logo(double width=42,double height=42)
    {
        var image=new BitmapImage();image.BeginInit();image.UriSource=new Uri("pack://application:,,,/Assets/silo.png",UriKind.Absolute);
        image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();image.Freeze();
        return new WpfImage{Source=image,Width=width,Height=height,Stretch=Stretch.Uniform};
    }
    internal static ImageSource? CustomIcon(DockItem item)
    {
        if(string.IsNullOrWhiteSpace(item.IconPath))return null;
        try
        {
            if(!File.Exists(item.IconPath))return null;
            var image=new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();image.UriSource=new Uri(item.IconPath);image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.DecodePixelWidth=128;image.EndInit();image.Freeze();
            return image;
        }
        catch{return null;}
    }
    // Silo-style icon: keeps the artwork's alpha silhouette and paints it with the theme accent.
    internal static ImageSource? Tinted(ImageSource source,WpfColor tint)
    {
        try
        {
            const int pixelSize=64;
            var visual=new System.Windows.Media.DrawingVisual();
            using(var dc=visual.RenderOpen())dc.DrawImage(source,new Rect(0,0,pixelSize,pixelSize));
            var rendered=new System.Windows.Media.Imaging.RenderTargetBitmap(pixelSize,pixelSize,96,96,PixelFormats.Pbgra32);
            rendered.Render(visual);
            var pixels=new byte[pixelSize*pixelSize*4];
            rendered.CopyPixels(pixels,pixelSize*4,0);
            for(int i=0;i<pixels.Length;i+=4)
            {
                byte b=pixels[i],gr=pixels[i+1],r=pixels[i+2],a=pixels[i+3];
                int lum=(r*299+gr*587+b*114)/1000;
                int alpha=a*lum/255;
                pixels[i]=(byte)(tint.B*alpha/255);
                pixels[i+1]=(byte)(tint.G*alpha/255);
                pixels[i+2]=(byte)(tint.R*alpha/255);
                pixels[i+3]=(byte)alpha;
            }
            var result=System.Windows.Media.Imaging.BitmapSource.Create(pixelSize,pixelSize,96,96,PixelFormats.Pbgra32,null,pixels,pixelSize*4);
            result.Freeze();
            return result;
        }
        catch{return null;}
    }
    internal static ImageSource? PathIcon(string path)
    {
        return IconCache.Get(path);
    }
    internal static Border Divider()=>new(){Height=DividerThickness,Background=WithAlpha(IsLightMode?(byte)90:(byte)110,AccentColor),Margin=new Thickness(7,9,7,9)};
    internal static void Message(Window owner,string message,string title="Silo")
        =>System.Windows.MessageBox.Show(owner,message,title,MessageBoxButton.OK,MessageBoxImage.Information);
}

/// <summary>
/// A transparent layered WPF CONTENT plane over a separate, non-layered native
/// acrylic host. On Windows 11 the DWM draws the backdrop on the native HWND;
/// WPF draws only actual controls at per-pixel alpha above it.
/// </summary>
internal abstract class GlassWindow : Window
{
    internal DockConfig Config;
    protected bool NeutralGlass;
    private IntPtr _hwnd;
    private System.Windows.Media.Imaging.BitmapSource? _glassRaw;
    private bool _glassPending;

    protected GlassWindow(DockConfig cfg)
    {
        Config = cfg;
        Ui.ApplyTheme(cfg);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Roboto, Segoe UI");
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(_hwnd)?.AddHook(GlassWndProc);
        };
        Loaded += (_, _) => { if(Content is Border) RequestGlassCapture(); };
        Closed += (_, _) => _glassRaw = null;
    }

    // Dialogs use the same custom glass as the dock: a blurred snapshot of what
    // is behind the window + the user's tint, instead of the fixed OS acrylic.
    private void RequestGlassCapture()
    {
        if(_glassRaw!=null||_glassPending||!IsLoaded)return;
        _glassPending=true;
        Opacity=0;
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
        timer.Tick+=(_,_)=>
        {
            timer.Stop();
            try
            {
                if(_hwnd!=IntPtr.Zero&&Native.GetWindowRect(_hwnd,out var rect))
                    _glassRaw=GlassImage.Capture(rect.Left,rect.Top,Math.Max(1,rect.Right-rect.Left),Math.Max(1,rect.Bottom-rect.Top));
            }
            finally{Opacity=1;_glassPending=false;}
            RefreshGlass();
        };
        timer.Start();
    }
    protected void RefreshGlass()
    {
        if(Content is not Border border||_glassRaw==null)return;
        // Settings keeps a fixed neutral glass so appearance sliders never repaint its own chrome.
        var tint=NeutralGlass?WpfColor.FromRgb(26,30,38):Ui.GlassTint(Config);
        var alpha=NeutralGlass?236:Ui.TintAlpha(Config);
        var blur=NeutralGlass?26:Config.BlurStrength;
        var image=GlassImage.Render(_glassRaw,blur,tint,alpha);
        if(image!=null)border.Background=new ImageBrush(image){Stretch=Stretch.Fill};
    }
    private IntPtr GlassWndProc(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        // WM_DWMCOLORIZATIONCOLORCHANGED — the user picked a new Windows accent colour.
        if(msg==0x0320)Dispatcher.BeginInvoke(new Action(OnSystemAccentChanged),System.Windows.Threading.DispatcherPriority.Background);
        return IntPtr.Zero;
    }
    protected virtual void OnSystemAccentChanged() { }
    protected void SyncGlass() { }
    protected virtual void ClipWindow() { }
    protected void OpenPopupMenu(IEnumerable<MenuEntry> entries,Action? onClosed=null)
    {
        var dpi=VisualTreeHelper.GetDpi(this);
        var cursor=System.Windows.Forms.Cursor.Position;
        var area=System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        var menu=new PopupMenuWindow(Config,entries,cursor.X/dpi.DpiScaleX+2,cursor.Y/dpi.DpiScaleY+2,
            area.Left/dpi.DpiScaleX,area.Top/dpi.DpiScaleY,area.Right/dpi.DpiScaleX,area.Bottom/dpi.DpiScaleY);
        menu.Owner=this;
        if(onClosed!=null)menu.Closed+=(_,_)=>onClosed();
        menu.Show();
        menu.Activate();
    }
}
internal static class Native
{
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRoundRectRgn(int x1,int y1,int x2,int y2,int w,int h);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int x1,int y1,int x2,int y2);
    [DllImport("gdi32.dll")] private static extern int CombineRgn(IntPtr dest,IntPtr src1,IntPtr src2,int mode);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hwnd,IntPtr region,bool redraw);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd,out RectNative rect);
    [StructLayout(LayoutKind.Sequential)] internal struct RectNative {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd,IntPtr insertAfter,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern int GetDpiForWindow(IntPtr hwnd);
    internal static void ClearWindowRegion(IntPtr hwnd)
    {
        // A null HRGN clears a custom region, allowing DWM full-client backdrop.
        SetWindowRgn(hwnd,IntPtr.Zero,true);
    }
    internal static void ClipOuterCorners(IntPtr hwnd,int w,int h,int radius,bool right,bool roundAll)
    {
        if(w<20||h<20)return;
        int r=Math.Max(2,radius*2);
        var region=CreateRoundRectRgn(0,0,w+1,h+1,r,r);
        if(region==IntPtr.Zero)return;
        if(!roundAll)
        {
            var square=right?CreateRectRgn(w-r,0,w+1,h+1):CreateRectRgn(0,0,r,h+1);
            if(square!=IntPtr.Zero){CombineRgn(region,region,square,2);DeleteObject(square);}
        }
        if(SetWindowRgn(hwnd,region,true)==0)DeleteObject(region); // HWND owns region on success.
    }
    internal static void Move(IntPtr hwnd,int x,int y)=>SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,0x0001|0x0004|0x0010);
}

