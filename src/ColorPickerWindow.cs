using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WpfColor=System.Windows.Media.Color;

namespace HamirDock;

internal sealed class ColorPickerWindow:DialogGlass
{
    private const double PaletteW=290,PaletteH=160,BarH=14;
    private readonly DockConfig _cfg;
    private readonly Canvas _palette=new(){Width=PaletteW,Height=PaletteH};
    private readonly Canvas _hueBar=new(){Width=PaletteW,Height=BarH};
    private readonly Canvas _alphaBar=new(){Width=PaletteW,Height=BarH};
    private readonly Rectangle _paletteBase=new(){Width=PaletteW,Height=PaletteH};
    private readonly Rectangle _paletteShade=new(){Width=PaletteW,Height=PaletteH};
    private readonly Ellipse _paletteMarker=new(){Width=12,Height=12,Stroke=Brushes.White,StrokeThickness=2,IsHitTestVisible=false};
    private readonly Rectangle _hueMarker=new(){Width=4,Height=BarH,Fill=Brushes.White,IsHitTestVisible=false};
    private readonly Rectangle _alphaMarker=new(){Width=4,Height=BarH,Fill=Brushes.White,IsHitTestVisible=false};
    private readonly Rectangle _alphaFill=new(){Width=PaletteW,Height=BarH};
    private readonly Border[] _swatches=new Border[10];
    private readonly Border _preview;
    private readonly TextBox _hex;
    private double _hue,_sat,_val,_alpha;
    private bool _updating;
    internal WpfColor Result;

    internal ColorPickerWindow(DockConfig cfg,string initial,string title):base(cfg)
    {
        _cfg=cfg;
        Title=title;Width=452;SizeToContent=SizeToContent.Height;
        var color=Ui.TryColor(initial,out var parsed)?parsed:Ui.Accent(cfg);
        ToHsv(color,out _hue,out _sat,out _val);
        _alpha=color.A/255.0;
        var panel=Ui.Panel(cfg,11,true);panel.Padding=new Thickness(18,14,18,14);
        var root=new StackPanel();panel.Child=root;Content=panel;
        root.Children.Add(Ui.Text(title,18,true));
        root.Children.Add(new Border{Height=10});

        var top=new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(PaletteW)});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});

        var paletteHost=new Border{Width=PaletteW,Height=PaletteH,CornerRadius=new CornerRadius(5),Background=Brushes.Transparent,ClipToBounds=true,
            HorizontalAlignment=HorizontalAlignment.Left};
        _palette.ClipToBounds=true;
        _palette.Children.Add(_paletteBase);
        _palette.Children.Add(_paletteShade);
        _palette.Children.Add(_paletteMarker);
        paletteHost.Child=_palette;
        Grid.SetColumn(paletteHost,0);top.Children.Add(paletteHost);
        _palette.MouseLeftButtonDown+=(_,e)=>{_palette.CaptureMouse();PickPalette(e.GetPosition(_palette));};
        _palette.MouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed)PickPalette(e.GetPosition(_palette));};
        _palette.MouseLeftButtonUp+=(_,_)=>_palette.ReleaseMouseCapture();

        var swatchHost=new UniformGrid{Rows=5,Columns=2,Height=PaletteH,VerticalAlignment=VerticalAlignment.Top};
        for(int i=0;i<10;i++)
        {
            int slot=i;
            var swatch=new Border{CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),Margin=new Thickness(3),
                Cursor=Cursors.Hand,ToolTip="Left-click: use color · Right-click: save current color"};
            swatch.MouseLeftButtonUp+=(_,e)=>
            {
                e.Handled=true;
                if(IsEmptyUserSlot(slot))SaveSwatch(slot);
                else if(SwatchColor(slot) is WpfColor saved)ApplyColor(saved);
            };
            swatch.MouseRightButtonUp+=(_,e)=>
            {
                e.Handled=true;
                if(IsUserSlot(slot))SaveSwatch(slot);
            };
            _swatches[i]=swatch;
            swatchHost.Children.Add(swatch);
        }
        Grid.SetColumn(swatchHost,2);top.Children.Add(swatchHost);
        root.Children.Add(top);

        root.Children.Add(new Border{Height=12});
        var hueHost=new Border{Height=BarH,Width=PaletteW,CornerRadius=new CornerRadius(5),ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left};
        _hueBar.Children.Add(new Rectangle{Width=PaletteW,Height=BarH,Fill=HueBrush()});
        _hueBar.Children.Add(_hueMarker);
        hueHost.Child=_hueBar;
        root.Children.Add(hueHost);
        _hueBar.MouseLeftButtonDown+=(_,e)=>{_hueBar.CaptureMouse();PickHue(e.GetPosition(_hueBar));};
        _hueBar.MouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed)PickHue(e.GetPosition(_hueBar));};
        _hueBar.MouseLeftButtonUp+=(_,_)=>_hueBar.ReleaseMouseCapture();

        root.Children.Add(new Border{Height=8});
        var alphaHost=new Border{Height=BarH,Width=PaletteW,CornerRadius=new CornerRadius(5),ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left,
            Background=CheckerBrush()};
        _alphaBar.Children.Add(_alphaFill);
        _alphaBar.Children.Add(_alphaMarker);
        alphaHost.Child=_alphaBar;
        root.Children.Add(alphaHost);
        _alphaBar.MouseLeftButtonDown+=(_,e)=>{_alphaBar.CaptureMouse();PickAlpha(e.GetPosition(_alphaBar));};
        _alphaBar.MouseMove+=(_,e)=>{if(e.LeftButton==MouseButtonState.Pressed)PickAlpha(e.GetPosition(_alphaBar));};
        _alphaBar.MouseLeftButtonUp+=(_,_)=>_alphaBar.ReleaseMouseCapture();

        root.Children.Add(new Border{Height=12});
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var previewHost=new Border{Width=52,Height=30,CornerRadius=new CornerRadius(5),ClipToBounds=true,Background=CheckerBrush(),
            BorderBrush=Ui.WithAlpha(150,Ui.Muted),BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center};
        _preview=new Border{CornerRadius=new CornerRadius(4)};
        previewHost.Child=_preview;
        row.Children.Add(previewHost);
        var hexHost=new Border{CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),BorderBrush=Ui.Brush(Ui.AccentColor),
            Background=Ui.FieldBg(),Height=30,Width=132,Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        _hex=new TextBox{BorderThickness=new Thickness(0),Background=Brushes.Transparent,Foreground=Ui.Brush(Ui.White),FontSize=13,
            VerticalContentAlignment=VerticalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(7,0,7,0),MaxLength=9,CaretBrush=Ui.Brush(Ui.White)};
        _hex.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)ApplyHex();};
        _hex.LostFocus+=(_,_)=>ApplyHex();
        hexHost.Child=_hex;
        row.Children.Add(hexHost);
        root.Children.Add(row);

        root.Children.Add(new Border{Height=12});
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        buttons.Children.Add(Ui.Button("Cancel",()=>{DialogResult=false;},cfg,12));
        buttons.Children.Add(Ui.Button("✓  Apply",()=>{Result=CurrentColor();DialogResult=true;},cfg,12,true));
        root.Children.Add(buttons);

        Loaded+=(_,_)=>{_updating=true;Refresh();_updating=false;};
        Refresh();
    }
    internal static string? Pick(Window owner,DockConfig cfg,string initial,string title)
    {
        var dialog=new ColorPickerWindow(cfg,initial,title){Owner=owner};
        return dialog.ShowDialog()==true?Ui.HexColor(dialog.Result):null;
    }
    // Even indexes are the built-in palette column; odd indexes are the
    // user's saved colours, which start white and are filled on save.
    private static bool IsUserSlot(int slot)=>slot%2==1;
    private WpfColor? SwatchColor(int slot)
    {
        if(slot<0||slot>=_cfg.Swatches.Count)return null;
        return Ui.TryColor(_cfg.Swatches[slot],out var color)?color:null;
    }
    private bool IsEmptyUserSlot(int slot)
        =>IsUserSlot(slot)&&(SwatchColor(slot) is not WpfColor color||(color.R==255&&color.G==255&&color.B==255&&color.A==255));
    private void SaveSwatch(int slot)
    {
        while(_cfg.Swatches.Count<10)_cfg.Swatches.Add("#FFFFFF");
        _cfg.Swatches[slot]=Ui.HexColor(CurrentColor());
        RefreshSwatches();
    }
    private void ApplyColor(WpfColor color)
    {
        ToHsv(color,out _hue,out _sat,out _val);
        _alpha=color.A/255.0;
        Refresh();
    }
    private void PickPalette(Point p)
    {
        _sat=Math.Clamp(p.X/_palette.Width,0,1);
        _val=Math.Clamp(1-p.Y/_palette.Height,0,1);
        Refresh();
    }
    private void PickHue(Point p)
    {
        _hue=Math.Clamp(p.X/_hueBar.Width,0,1)*360;
        Refresh();
    }
    private void PickAlpha(Point p)
    {
        _alpha=Math.Clamp(p.X/_alphaBar.Width,0,1);
        Refresh();
    }
    private void ApplyHex()
    {
        if(_updating)return;
        if(Ui.TryColor(_hex.Text.Trim(),out var color))ApplyColor(color);
        else Refresh();
    }
    private WpfColor CurrentColor()
    {
        HsvToRgb(_hue,_sat,_val,out byte r,out byte g,out byte b);
        return WpfColor.FromArgb((byte)Math.Round(_alpha*255),r,g,b);
    }
    private void Refresh()
    {
        var pure=HueColor(_hue);
        _paletteBase.Fill=new LinearGradientBrush(Colors.White,pure,0);
        _paletteShade.Fill=new LinearGradientBrush(WpfColor.FromArgb(0,0,0,0),Colors.Black,90);
        Canvas.SetLeft(_paletteMarker,_sat*_palette.Width-6);
        Canvas.SetTop(_paletteMarker,(1-_val)*_palette.Height-6);
        Canvas.SetLeft(_hueMarker,_hue/360*_hueBar.Width-2);
        _alphaFill.Fill=new LinearGradientBrush(WpfColor.FromArgb(0,pure.R,pure.G,pure.B),WpfColor.FromArgb(255,pure.R,pure.G,pure.B),0);
        Canvas.SetLeft(_alphaMarker,_alpha*_alphaBar.Width-2);
        var color=CurrentColor();
        _preview.Background=new SolidColorBrush(color);
        _hex.Text=Ui.HexColor(color);
        RefreshSwatches();
    }
    private void RefreshSwatches()
    {
        var current=CurrentColor();
        for(int i=0;i<_swatches.Length;i++)
        {
            var slot=_swatches[i];
            if(SwatchColor(i) is WpfColor saved)
            {
                slot.Background=new SolidColorBrush(saved);
                var active=saved.R==current.R&&saved.G==current.G&&saved.B==current.B&&saved.A==current.A;
                slot.BorderBrush=active?new SolidColorBrush(Ui.AccentColor):new SolidColorBrush(WpfColor.FromArgb(150,255,255,255));
                slot.BorderThickness=new Thickness(active?2:1);
                slot.Child=null;
                slot.ToolTip=IsUserSlot(i)
                    ?"Left-click: use color · Right-click: store current color here"
                    :"Preset color — click to use";
            }
            else
            {
                slot.Background=Brushes.White;
                slot.BorderBrush=Ui.WithAlpha(120,Ui.Muted);
                slot.BorderThickness=new Thickness(1);
                slot.Child=null;
                slot.ToolTip="Click to store the current color here";
            }
        }
    }
    private static WpfColor HueColor(double hue)
    {
        HsvToRgb(hue,1,1,out byte r,out byte g,out byte b);
        return WpfColor.FromRgb(r,g,b);
    }
    private static LinearGradientBrush HueBrush()
    {
        var brush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        foreach(var hue in new double[]{0,60,120,180,240,300,360})
            brush.GradientStops.Add(new GradientStop(HueColor(hue),hue/360.0));
        return brush;
    }
    private static Brush CheckerBrush()
    {
        var group=new DrawingGroup();
        var dark=new SolidColorBrush(WpfColor.FromRgb(126,133,145));
        var light=new SolidColorBrush(WpfColor.FromRgb(184,190,200));
        group.Children.Add(new GeometryDrawing(light,null,new RectangleGeometry(new Rect(0,0,24,18))));
        group.Children.Add(new GeometryDrawing(dark,null,new RectangleGeometry(new Rect(0,0,6,6))));
        group.Children.Add(new GeometryDrawing(dark,null,new RectangleGeometry(new Rect(12,6,6,6))));
        group.Children.Add(new GeometryDrawing(dark,null,new RectangleGeometry(new Rect(6,12,6,6))));
        return new DrawingBrush(group){TileMode=TileMode.Tile,Viewport=new Rect(0,0,12,12),ViewportUnits=BrushMappingMode.Absolute};
    }
    private static void ToHsv(WpfColor color,out double hue,out double sat,out double val)
    {
        double r=color.R/255.0,g=color.G/255.0,b=color.B/255.0;
        double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b));
        val=max;
        sat=max<=0?0:(max-min)/max;
        if(max==min)hue=0;
        else if(max==r)hue=60*((g-b)/(max-min)%6);
        else if(max==g)hue=60*((b-r)/(max-min)+2);
        else hue=60*((r-g)/(max-min)+4);
        if(hue<0)hue+=360;
    }
    private static void HsvToRgb(double hue,double sat,double val,out byte r,out byte g,out byte b)
    {
        hue=((hue%360)+360)%360;
        double c=val*sat;
        double x=c*(1-Math.Abs((hue/60)%2-1));
        double m=val-c;
        double r1=0,g1=0,b1=0;
        if(hue<60){r1=c;g1=x;}
        else if(hue<120){r1=x;g1=c;}
        else if(hue<180){g1=c;b1=x;}
        else if(hue<240){g1=x;b1=c;}
        else if(hue<300){r1=x;b1=c;}
        else{r1=c;b1=x;}
        r=(byte)Math.Round((r1+m)*255);
        g=(byte)Math.Round((g1+m)*255);
        b=(byte)Math.Round((b1+m)*255);
    }
}
