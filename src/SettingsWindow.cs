using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;
using WpfImage=System.Windows.Controls.Image;
using WpfColorShim=System.Windows.Media.Color;

namespace HamirDock;

internal sealed class SettingsWindow:DialogGlass
{
    private readonly Action _previewCallback;
    private readonly Func<Forms.Screen> _getScreen;
    private readonly StackPanel _content=new();
    private readonly StackPanel _preview=new();
    private readonly StackPanel _tabs=new(){Orientation=Orientation.Horizontal};
    private readonly bool _startupBefore;
    private bool _startupDesired;
    private bool _saved;
    private string _currentTab="Appearance";
    private string _previewBackdrop="Silo";
    internal SettingsWindow(DockConfig cfg,Action livePreview,Func<Forms.Screen> getScreen):base(cfg)
    {
        _previewCallback=livePreview;_getScreen=getScreen;
        NeutralGlass=true;
        ShowInTaskbar=true;
        Title="Silo Settings";Width=1080;Height=735;Topmost=true;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Loaded+=(_,_)=>CenterToDisplay();
        _startupBefore=Startup.Enabled();_startupDesired=_startupBefore;
        Closing+=(_,_)=>{if(!_saved && Startup.Enabled()!=_startupBefore)try{Startup.Set(_startupBefore);}catch{};};
        BuildShell();
    }
    private static void Detach(FrameworkElement element)
    {
        switch(element.Parent)
        {
            case ScrollViewer scroll:scroll.Content=null;break;
            case Decorator decorator:decorator.Child=null;break;
            case Panel panel:panel.Children.Remove(element);break;
        }
    }
    private void RebuildShell()
    {
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(new Action(BuildShell),System.Windows.Threading.DispatcherPriority.Background);
    }
    // Rebuilt whenever the colour mode or accent changes so every surface picks up the new theme.
    private void BuildShell()
    {
        Detach(_content);Detach(_tabs);Detach(_preview);
        var shell=Ui.Panel(Config,11,true);shell.Padding=new Thickness(24,18,24,17);Content=shell;
        var layout=new Grid();shell.Child=layout;
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(104)});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(63)});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(70)});
        var top=new Grid{Margin=new Thickness(2,7,0,10)};
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        top.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        top.MouseLeftButtonDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Left)try{DragMove();}catch{}};
        Grid.SetRow(top,0);layout.Children.Add(top);
        var logo=Ui.Logo(58,42);logo.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(logo,0);top.Children.Add(logo);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(buttons,2);top.Children.Add(buttons);
        var minimize=Ui.Button("",()=>WindowState=WindowState.Minimized,Config,13,false,"minus");
        minimize.Width=36;minimize.Height=32;minimize.Padding=new Thickness(0);minimize.Margin=new Thickness(6,0,0,0);
        buttons.Children.Add(minimize);
        var close=Ui.Button("",()=>Close(),Config,13,false,"close");
        close.Width=36;close.Height=32;close.Padding=new Thickness(0);close.Margin=new Thickness(6,0,0,0);
        buttons.Children.Add(close);
        var heading=new StackPanel{Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        heading.Children.Add(Ui.Text("Silo Settings",25,true));
        heading.Children.Add(Ui.Text("Customize your dock. Changes preview live.",12.5,false,Ui.Brush(Ui.Muted)));
        Grid.SetColumn(heading,1);top.Children.Add(heading);
        Grid.SetRow(_tabs,1);layout.Children.Add(_tabs);
        var middle=new Grid();middle.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2.65,GridUnitType.Star)});
        middle.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        Grid.SetRow(middle,2);layout.Children.Add(middle);
        var controlCard=Ui.Panel(Config,10);controlCard.Effect=null;
        controlCard.Background=Ui.CardBg();controlCard.BorderBrush=Ui.CardBorder();
        controlCard.Padding=new Thickness(16);controlCard.Margin=new Thickness(0,0,15,0);
        var contentScroll=new ScrollViewer{Content=_content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        contentScroll.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar),ThinScrollBarStyle(Ui.AccentColor));
        controlCard.Child=contentScroll;Grid.SetColumn(controlCard,0);middle.Children.Add(controlCard);
        var previewCard=Ui.Panel(Config,10);previewCard.Effect=null;
        previewCard.Background=Ui.CardBg(true);previewCard.BorderBrush=Ui.CardBorder();
        previewCard.Padding=new Thickness(17);
        previewCard.Child=_preview;Grid.SetColumn(previewCard,1);middle.Children.Add(previewCard);
        var footer=new DockPanel{Margin=new Thickness(0,14,0,0)};
        Grid.SetRow(footer,3);layout.Children.Add(footer);
        var reset=Ui.Button("Reset appearance",()=>
        {
            var defaults=new DockConfig();
            Config.Theme=defaults.Theme;Config.GlassOpacity=defaults.GlassOpacity;
            Config.DockWidth=defaults.DockWidth;Config.IconSize=defaults.IconSize;
            Config.CornerRadius=defaults.CornerRadius;Config.BlurStrength=defaults.BlurStrength;
            Config.BorderColor=defaults.BorderColor;Config.BorderThickness=defaults.BorderThickness;
            Config.BackgroundColor=defaults.BackgroundColor;Config.Mode=defaults.Mode;Ui.ApplyTheme(Config);
            Config.ShadowX=defaults.ShadowX;Config.ShadowY=defaults.ShadowY;Config.ShadowIntensity=defaults.ShadowIntensity;
            Config.ShadowBlur=defaults.ShadowBlur;Config.ShadowSpread=defaults.ShadowSpread;
            Update();RenderTab();
        },Config,12,false,"backup-restore");
        DockPanel.SetDock(reset,Dock.Left);footer.Children.Add(reset);
        var right=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        DockPanel.SetDock(right,Dock.Right);footer.Children.Add(right);
        right.Children.Add(Ui.Button("Cancel",()=>{DialogResult=false;},Config));
        right.Children.Add(Ui.Button("Save changes",Save,Config,13,true,"content-save"));
        RenderTab();
        RefreshGlass();
    }
    private void Save()
    {
        try{Startup.Set(_startupDesired);_saved=true;DialogResult=true;}
        catch(Exception ex){Ui.Message(this,"Startup configuration failed:\n"+ex.Message);}
    }
    private void Update()
    {
        Ui.ApplyTheme(Config);
        _previewCallback();RefreshGlass();RenderPreview();
    }
    private static Style ThinScrollBarStyle(WpfColorShim accent)
    {
        var hexaccent=$"#{accent.R:X2}{accent.G:X2}{accent.B:X2}";
        var xaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='9'/>
  <Setter Property='MinWidth' Value='0'/>
  <Setter Property='MaxWidth' Value='9'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Grid Background='Transparent'>
          <Grid.RowDefinitions>
            <RowDefinition Height='10'/>
            <RowDefinition Height='*'/>
            <RowDefinition Height='10'/>
          </Grid.RowDefinitions>
          <RepeatButton Grid.Row='0' Command='ScrollBar.LineUpCommand' Focusable='False' Cursor='Hand'>
            <RepeatButton.Template>
              <ControlTemplate TargetType='RepeatButton'>
                <Border Background='Transparent'>
                  <Path Data='M 0 4 L 3.5 0 L 7 4 Z' Fill='#ACCENT' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </ControlTemplate>
            </RepeatButton.Template>
          </RepeatButton>
          <Track Grid.Row='1' x:Name='PART_Track' IsDirectionReversed='True'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
            </Track.DecreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Border Background='#ACCENT' CornerRadius='2' Margin='2,0'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
            </Track.IncreaseRepeatButton>
          </Track>
          <RepeatButton Grid.Row='2' Command='ScrollBar.LineDownCommand' Focusable='False' Cursor='Hand'>
            <RepeatButton.Template>
              <ControlTemplate TargetType='RepeatButton'>
                <Border Background='Transparent'>
                  <Path Data='M 0 0 L 3.5 4 L 7 0 Z' Fill='#ACCENT' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                </Border>
              </ControlTemplate>
            </RepeatButton.Template>
          </RepeatButton>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(xaml.Replace("#ACCENT",hexaccent));
    }
    private void RenderTab()
    {
        _tabs.Children.Clear();
        foreach(var name in new[]{"Appearance","Behavior","Applications","About"})
        {
            var tabIcon=name switch{"Appearance"=>"palette","Behavior"=>"cog","Applications"=>"view-grid",_=>"information"};
            var selected=name==_currentTab;
            var btn=Ui.Button(name,()=>{_currentTab=name;RenderTab();},Config,12,selected,tabIcon);
            btn.MinWidth=name is "Appearance" or "Behavior" or "Applications"?168:130;btn.Height=45;
            _tabs.Children.Add(btn);
        }
        _content.Children.Clear();
        if(_currentTab!="Appearance")
        {
            _content.Children.Add(Ui.Text(_currentTab,17,true));
            _content.Children.Add(new Border{Height=12,Background=Brushes.Transparent});
        }
        switch(_currentTab)
        {
            case "Appearance":Appearance();break;
            case "Behavior":Behavior();break;
            case "Applications":ApplicationsTab();break;
            case "About":InfoTab();break;
        }
        RenderPreview();
    }
    private Button DropDown(string text,Action click)
    {
        var button=Ui.Button(text+"  ⌄",click,Config,12,false);
        button.Height=32;button.MinWidth=168;button.Padding=new Thickness(10,0,10,0);
        button.VerticalAlignment=VerticalAlignment.Center;button.HorizontalAlignment=HorizontalAlignment.Right;
        return button;
    }
    private void Appearance()
    {
        var theme=AppearanceRow("\uE790","Color theme","");
        var choose=DropDown(Config.Theme,()=>{});
        choose.Click += (_,_)=>
        {
            var entries=new List<MenuEntry>();
            foreach(var preset in DockConfig.Presets)
                entries.Add(new MenuEntry{Label=preset.Name,Checked=Config.Theme==preset.Name,Action=()=>
                {
                    Config.Theme=preset.Name;Config.BorderColor=preset.Accent;
                    Config.BackgroundColor=preset.Background;Config.Mode=preset.Mode;
                    if(preset.GlassOpacity.HasValue)Config.GlassOpacity=preset.GlassOpacity.Value;
                    if(preset.BlurStrength.HasValue)Config.BlurStrength=preset.BlurStrength.Value;
                    Ui.ApplyTheme(Config);Update();RebuildShell();
                }});
            entries.Add(new MenuEntry{Label="Windows",Checked=Config.Theme=="Windows",Action=()=>
            {
                Config.Theme="Windows";Config.BorderColor=Ui.HexColor(Ui.WindowsAccent());
                Config.BackgroundColor=DockConfig.Preset("HamirWeb Gold")!.Background;Config.Mode="Dark";
                Ui.ApplyTheme(Config);Update();RebuildShell();
            }});
            entries.Add(new MenuEntry{Label="Custom",Checked=Config.Theme=="Custom",Action=()=>
            {
                Config.Theme="Custom";Ui.ApplyTheme(Config);Update();RebuildShell();
            }});
            OpenPopupMenu(entries);
        };
        Grid.SetColumn(choose,1);Grid.SetColumnSpan(choose,2);theme.Children.Add(choose);
        AppearanceRange("\uE80F","Icon size",28,96,()=>Config.IconSize,v=>Config.IconSize=v,"px");
        AppearanceRange("\uE8B7","Dock width",72,180,()=>Config.DockWidth,v=>Config.DockWidth=v,"px");
        AppearanceRange("\uE890","Glass transparency",0,100,()=>Config.GlassOpacity,v=>Config.GlassOpacity=v,"%");
        AppearanceRange("\uE71E","Blur strength",0,40,()=>Config.BlurStrength,v=>Config.BlurStrength=v,"");
        AppearanceRangeStep("\uE8B7","Divider thickness",0.5,5,0.1,()=>Config.DividerThickness,v=>Config.DividerThickness=v,"px");
        AppearanceRange("\uE81C","Outer corner radius",5,10,()=>Config.CornerRadius,v=>Config.CornerRadius=v,"px");
        ModeRow();
        ColorRow("\uE790","Accent color","Borders, indicator and highlights",()=>Config.BorderColor,v=>Config.BorderColor=v);
        ColorRow("\uE790","Background color","Glass tint color with opacity",()=>Config.BackgroundColor,v=>Config.BackgroundColor=v);
        AppearanceRange("\uE8B7","Border thickness",0,8,()=>Config.BorderThickness,v=>Config.BorderThickness=v,"px");
        AppearanceRange("\uE71E","Shadow X offset",-40,40,()=>Config.ShadowX,v=>Config.ShadowX=v,"px");
        AppearanceRange("\uE71E","Shadow Y offset",-40,40,()=>Config.ShadowY,v=>Config.ShadowY=v,"px");
        AppearanceRange("\uE71E","Shadow intensity",0,100,()=>Config.ShadowIntensity,v=>Config.ShadowIntensity=v,"%");
        AppearanceRange("\uE71E","Shadow blur",0,80,()=>Config.ShadowBlur,v=>Config.ShadowBlur=v,"px");
        AppearanceRange("\uE71E","Shadow spread",0,40,()=>Config.ShadowSpread,v=>Config.ShadowSpread=v,"px");
        var note=new Border
        {
            Margin=new Thickness(4,12,4,0),Padding=new Thickness(13,10,13,10),
            Background=Ui.WithAlpha(50,Ui.AccentColor),BorderBrush=Ui.WithAlpha(63,Ui.AccentColor),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),
            Child=Ui.Text("ⓘ  Inner edge stays straight when docked to the screen edge.",11,false,Ui.Brush(Ui.Muted))
        };
        _content.Children.Add(note);
    }
    private sealed class WindowHandleOwner:Forms.IWin32Window
    {
        private readonly IntPtr _handle;
        internal WindowHandleOwner(IntPtr handle){_handle=handle;}
        public IntPtr Handle=>_handle;
    }
    private void IconStyleRow()
    {
        var row=AppearanceRow("\uE71D","Icon style","Silo vector icons or the original app icons");
        var labels=new (string Label,string Value)[]{("Silo icons","Silo"),("Native","Native")};
        var current=labels.FirstOrDefault(x=>x.Value==Config.IconStyle).Label??"Silo icons";
        var choose=DropDown(current,()=>{});
        choose.Click+=(_,_)=>
        {
            var entries=new List<MenuEntry>();
            foreach(var option in labels)
                entries.Add(new MenuEntry{Label=option.Label,Checked=option.Value==Config.IconStyle,Action=()=>
                {
                    Config.IconStyle=option.Value;Update();RebuildShell();
                }});
            OpenPopupMenu(entries);
        };
        Grid.SetColumn(choose,1);Grid.SetColumnSpan(choose,2);row.Children.Add(choose);
    }
    private void ModeRow()
    {
        var row=AppearanceRow("\uE790","Color mode","Dark, Light or follow Windows");
        var choose=DropDown(Config.Mode,()=>{});
        choose.Click+=(_,_)=>
        {
            var entries=new List<MenuEntry>();
            foreach(var mode in new[]{"Dark","Light","System"})
                entries.Add(new MenuEntry{Label=mode,Checked=mode==Config.Mode,Action=()=>
                {
                    Config.Mode=mode;Ui.ApplyTheme(Config);Update();RebuildShell();
                }});
            OpenPopupMenu(entries);
        };
        Grid.SetColumn(choose,1);Grid.SetColumnSpan(choose,2);row.Children.Add(choose);
    }
    private void ColorRow(string icon,string title,string hint,Func<string> read,Action<string> write)
    {
        var row=AppearanceRow(icon,title,hint);
        var value=read();
        var color=Ui.TryColor(value,out var parsed)?parsed:Ui.AccentColor;
        var button=new Border{Cursor=Cursors.Hand,CornerRadius=new CornerRadius(7),BorderThickness=new Thickness(1),
            BorderBrush=Ui.FieldBorder(),Background=Ui.FieldBg(),Padding=new Thickness(9,4,11,4),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        var content=new StackPanel{Orientation=Orientation.Horizontal};
        content.Children.Add(new Border{Width=20,Height=20,CornerRadius=new CornerRadius(5),Background=Ui.Brush(color),
            BorderBrush=Ui.Brush(Ui.White),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,9,0)});
        content.Children.Add(Ui.Text(Ui.HexColor(color),12,true));
        button.Child=content;
        button.MouseEnter+=(_,_)=>button.Background=Ui.WithAlpha(124,Ui.AccentColor);
        button.MouseLeave+=(_,_)=>button.Background=Ui.FieldBg();
        button.MouseLeftButtonUp+=(_,e)=>
        {
            e.Handled=true;
            var picked=ColorPickerWindow.Pick(this,Config,value,title);
            if(picked!=null){write(picked);Config.Theme="Custom";Ui.ApplyTheme(Config);Update();RebuildShell();}
        };
        Grid.SetColumn(button,1);Grid.SetColumnSpan(button,2);row.Children.Add(button);
    }
    private Grid AppearanceRow(string icon,string title,string hint)
    {
        var row=new Grid{Height=70,Margin=new Thickness(3,0,3,0)};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(211)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(100)});
        var header=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
        var glyph=Ui.Text(icon,21,false,Ui.Brush(Ui.SoftGold));glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
        glyph.Width=38;DockPanel.SetDock(glyph,Dock.Left);header.Children.Add(glyph);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        labels.Children.Add(Ui.Text(title,13,true));
        if(hint.Length>0)labels.Children.Add(Ui.Text(hint,10,false,Ui.Brush(Ui.Muted)));
        header.Children.Add(labels);Grid.SetColumn(header,0);row.Children.Add(header);
        _content.Children.Add(row);
        _content.Children.Add(new Border{Height=1,Background=Ui.Hairline(),Margin=new Thickness(3,0,3,0)});
        return row;
    }
    private void AppearanceRange(string icon,string label,int min,int max,Func<int> read,Action<int> write,string unit)
    {
        var row=AppearanceRow(icon,label,$"{min}–{max} {(unit=="%"?"%":unit)}");
        var track=new Grid{Height=32,Margin=new Thickness(8,0,16,0),VerticalAlignment=VerticalAlignment.Center};
        var baseTrack=new Border{Height=5,Background=Ui.TrackBg(),CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(baseTrack);
        var fill=new Border{Height=5,HorizontalAlignment=HorizontalAlignment.Left,Background=Ui.Brush(Ui.Accent(Config)),CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(fill);
        var knob=new Ellipse{Width=17,Height=17,Fill=Ui.Brush(Ui.SoftGold),Stroke=Ui.B(220,255,255,255),StrokeThickness=1,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(knob);
        var slider=new Slider{Minimum=min,Maximum=max,Value=Math.Clamp(read(),min,max),Opacity=.01,
            VerticalAlignment=VerticalAlignment.Stretch,Cursor=Cursors.Hand};track.Children.Add(slider);
        Grid.SetColumn(track,1);row.Children.Add(track);
        var pill=new Border{Background=Ui.FieldBg(),BorderBrush=Ui.FieldBorder(),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(7),Margin=new Thickness(4,13,3,13)};
        var text=Ui.Text("",13,true);text.HorizontalAlignment=HorizontalAlignment.Center;pill.Child=text;
        Grid.SetColumn(pill,2);row.Children.Add(pill);
        void Paint()
        {
            var width=Math.Max(1,track.ActualWidth);
            var fraction=(slider.Value-min)/Math.Max(1,max-min);
            var travel=Math.Max(0,width-knob.Width);
            knob.Margin=new Thickness(travel*fraction,0,0,0);
            fill.Width=Math.Max(0,travel*fraction+knob.Width/2);
            text.Text=((int)Math.Round(slider.Value)).ToString()+(unit.Length>0?" "+unit:"");
        }
        slider.ValueChanged+=(_,_)=>{write((int)Math.Round(slider.Value));Paint();Update();};
        track.SizeChanged+=(_,_)=>Paint();
        Paint();
    }
    private void AppearanceRangeStep(string icon,string label,double min,double max,double step,Func<double> read,Action<double> write,string unit)
    {
        var row=AppearanceRow(icon,label,$"{min:0.#}–{max:0.#} {unit} · step {step:0.#}");
        var track=new Grid{Height=32,Margin=new Thickness(8,0,16,0),VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(new Border{Height=5,Background=Ui.TrackBg(),CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center});
        var fill=new Border{Height=5,HorizontalAlignment=HorizontalAlignment.Left,Background=Ui.Brush(Ui.Accent(Config)),CornerRadius=new CornerRadius(4),VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(fill);
        var knob=new Ellipse{Width=17,Height=17,Fill=Ui.Brush(Ui.SoftGold),Stroke=Ui.B(220,255,255,255),StrokeThickness=1,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(knob);
        var slider=new Slider{Minimum=min,Maximum=max,Value=Math.Clamp(read(),min,max),TickFrequency=step,IsSnapToTickEnabled=true,Opacity=.01,
            VerticalAlignment=VerticalAlignment.Stretch,Cursor=Cursors.Hand};track.Children.Add(slider);
        Grid.SetColumn(track,1);row.Children.Add(track);
        var pill=new Border{Background=Ui.FieldBg(),BorderBrush=Ui.FieldBorder(),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(7),Margin=new Thickness(4,13,3,13)};
        var text=Ui.Text("",13,true);text.HorizontalAlignment=HorizontalAlignment.Center;pill.Child=text;
        Grid.SetColumn(pill,2);row.Children.Add(pill);
        void Paint()
        {
            var width=Math.Max(1,track.ActualWidth);
            var fraction=(slider.Value-min)/Math.Max(0.0001,max-min);
            var travel=Math.Max(0,width-knob.Width);
            knob.Margin=new Thickness(travel*fraction,0,0,0);
            fill.Width=Math.Max(0,travel*fraction+knob.Width/2);
            text.Text=Math.Round(slider.Value,1).ToString("0.0")+" "+unit;
        }
        slider.ValueChanged+=(_,_)=>{write(Math.Round(slider.Value,1));Paint();Update();};
        track.SizeChanged+=(_,_)=>Paint();
        Paint();
    }
    private void Behavior()
    {
        var position=new StackPanel{Orientation=Orientation.Horizontal};
        position.Children.Add(Ui.Button("Left",()=>{Config.Edge="Left";Update();RenderTab();},Config,13,Config.Edge=="Left","dock-left"));
        position.Children.Add(Ui.Button("Right",()=>{Config.Edge="Right";Update();RenderTab();},Config,13,Config.Edge=="Right","dock-right"));
        RowSplit("Dock position","Choose which screen edge the dock attaches to.",position);
        Toggle("Always visible",()=>Config.AlwaysVisible,v=>Config.AlwaysVisible=v);
        Range("Hide delay",200,2500,()=>Config.HideDelayMs,v=>Config.HideDelayMs=v,"ms",50);
        AnimationStyleRow();
        Range("Animation speed",15,75,()=>Config.AnimationSpeed,v=>Config.AnimationSpeed=v,"%");
        DesktopIconsRow();
        _content.Children.Add(Ui.Text("Drag icons to reorder; drop one onto the center of another to create a named group.",11,false,Ui.Brush(Ui.Muted)));
        SectionHeader("Screen","Which monitor hosts the dock.");
        DisplaysTab();
        SectionHeader("Startup","Run Silo automatically with Windows.");
        StartupTab();
    }
    private void SectionHeader(string title,string hint)
    {
        _content.Children.Add(new Border{Height=1,Background=Ui.Hairline(),Margin=new Thickness(9,16,9,0)});
        var box=new StackPanel{Margin=new Thickness(9,12,9,0)};
        box.Children.Add(Ui.Text(title,14.5,true));
        box.Children.Add(Ui.Text(hint,11,false,Ui.Brush(Ui.Muted)));
        _content.Children.Add(box);
    }
    private void AnimationStyleRow()
    {
        var labels=new (string Label,string Value)[]{("Slide","Slide"),("Fade","Fade"),("Slide + Fade","Both")};
        var current=labels.FirstOrDefault(x=>x.Value==Config.AnimationStyle).Label??"Slide";
        var button=Ui.Button(current+"  ⌄",()=>{},Config,12,false);
        button.Padding=new Thickness(14,5,14,5);
        button.Click+=(_,_)=>
        {
            var entries=new List<MenuEntry>();
            foreach(var option in labels)
                entries.Add(new MenuEntry{Label=option.Label,Checked=option.Value==Config.AnimationStyle,Action=()=>
                {
                    Config.AnimationStyle=option.Value;Update();RenderTab();
                }});
            OpenPopupMenu(entries);
        };
        RowSplit("Show / hide effect","How the dock slides or fades when it opens and closes",button);
    }
    private void DesktopIconsRow()
    {
        var labels=new (string Label,string Value)[]{("Ask always","Ask"),("Add to all","Always"),("Never ask","Never")};
        var current=labels.FirstOrDefault(x=>x.Value==Config.DesktopRemove).Label??"Ask always";
        var choose=DropDown(current,()=>{});
        choose.Click+=(_,_)=>
        {
            var entries=new List<MenuEntry>();
            foreach(var option in labels)
                entries.Add(new MenuEntry{Label=option.Label,Checked=option.Value==Config.DesktopRemove,Action=()=>
                {
                    Config.DesktopRemove=option.Value;Update();RebuildShell();
                }});
            OpenPopupMenu(entries);
        };
        RowSplit("Desktop icons","What happens to a desktop icon when its app joins the dock",choose);
    }
    private void StartupTab()
    {
        Toggle("Auto load with Windows",()=>_startupDesired,v=>_startupDesired=v);
        _content.Children.Add(Ui.Text("Per-user startup uses HKCU Run. No Administrator permission required.",12,false,Ui.Brush(Ui.Muted)));
        _content.Children.Add(new Border{Height=23});
        _content.Children.Add(Ui.Text("Light startup mode",18,true));
        _content.Children.Add(Ui.Text("• No application scan until you open Add programs.\n• No network calls.\n• Start minimized to an edge handle.\n• Low-frequency timer while idle.",13,false,Ui.Brush(Ui.Muted)));
    }
    private void ApplicationsTab()
    {
        var tools=new StackPanel{Orientation=Orientation.Horizontal};
        tools.Children.Add(Ui.Button("Add apps",()=>
        {
            var p=new PickerWindow(Config){Owner=this};
            if(p.ShowDialog()==true)
            {
                foreach(var app in p.SelectedApps)
                    if(!Config.Items.Any(i=>i.Path==app.Path||i.Children.Any(c=>c.Path==app.Path)))
                        Config.Items.Add(new DockItem{Kind="App",Name=app.Name,Path=app.Path});
                Update();RenderTab();
            }
        },Config,12,true,"plus"));
        tools.Children.Add(Ui.Button("Group",()=>
        {
            var name=PromptWindow.Ask(this,"New group name","My tools");
            if(name!=null){Config.Items.Add(new DockItem{Kind="Group",Name=name});Update();RenderTab();}
        },Config,12,false,"plus"));
        tools.Children.Add(Ui.Button("Section",()=>
        {
            var name=PromptWindow.Ask(this,"Section title","Development");
            if(name!=null){Config.Items.Add(new DockItem{Kind="Section",Name=name});Update();RenderTab();}
        },Config,12,false,"plus"));
        _content.Children.Add(tools);
        var list=new StackPanel{Margin=new Thickness(0,16,0,0)};
        foreach(var item in Config.Items.ToArray())
        {
            var row=new Grid{Height=40};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var left=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            var artwork=Ui.CustomIcon(item);
            if(artwork==null&&item.Kind=="App"&&item.Path.Length>0)artwork=Ui.PathIcon(item.Path);
            if(item.Kind=="Group")left.Children.Add(IconShapes.Groups(18,Ui.Brush(Ui.SoftGold)));
            else if(item.Kind=="Section")left.Children.Add(IconShapes.SelectAll(16,Ui.Brush(Ui.SoftGold)));
            else if(artwork!=null)
            {
                var image=new WpfImage{Source=artwork,Width=22,Height=22,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,2,0)};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                left.Children.Add(image);
            }
            else left.Children.Add(IconShapes.Plus(14,Ui.Brush(Ui.SoftGold)));
            if(item.Locked)
            {
                var lockGlyph=Ui.Text("\uE72E",12,false,Ui.Brush(Ui.Muted));
                lockGlyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
                lockGlyph.Margin=new Thickness(4,0,0,0);
                left.Children.Add(lockGlyph);
            }
            var nameText=Ui.Text(item.Name+(item.Kind=="Group"?$" ({item.Children.Count})":""),12.5);
            nameText.Margin=new Thickness(7,0,0,0);
            left.Children.Add(nameText);
            Grid.SetColumn(left,0);row.Children.Add(left);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            actions.Children.Add(ItemActionButton("image",item.IconPath.Length>0?"Change icon":"Choose an icon",()=>PickIcon(item)));
            actions.Children.Add(ItemActionButton("pencil","Rename",()=>
            {
                var name=PromptWindow.Ask(this,"Rename item",item.Name);
                if(name!=null){item.Name=name;Update();RenderTab();}
            }));
            actions.Children.Add(ItemActionButton(item.Locked?"lock":"delete",item.Locked?"Locked":"Remove",()=>
            {
                if(item.Locked){Ui.Message(this,"This icon is locked. Unlock it from the dock menu first.","Silo");return;}
                Config.Items.Remove(item);Update();RenderTab();
                DesktopLinks.OfferShortcuts(this,Config,item);
            }));
            Grid.SetColumn(actions,1);row.Children.Add(actions);
            list.Children.Add(row);
            list.Children.Add(new Border{Height=1,Background=Ui.Hairline()});
        }
        _content.Children.Add(list);
    }
    private Button ItemActionButton(string icon,string tip,Action click)
    {
        var button=Ui.Button("",click,Config,11,false,icon);
        button.Width=32;button.Height=28;button.Padding=new Thickness(0);button.Margin=new Thickness(4,0,0,0);
        button.MinWidth=0;button.ToolTip=tip;
        return button;
    }
    private void DisplaysTab()
    {
        var table=new StackPanel{Margin=new Thickness(0,6,0,4)};
        var screens=Forms.Screen.AllScreens;
        for(int i=0;i<screens.Length;i++)
        {
            var screen=screens[i];int ix=i+1;
            var selected=Config.MonitorDevice==screen.DeviceName || string.IsNullOrEmpty(Config.MonitorDevice)&&screen.Primary;
            var row=new Grid{Height=38,Margin=new Thickness(0,1,0,1)};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var info=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(Ui.Text("Monitor "+ix+(screen.Primary?" · Primary":""),12.5,true));
            info.Children.Add(Ui.Text("   "+screen.DeviceName+" · "+screen.Bounds.Width+"×"+screen.Bounds.Height,11,false,Ui.Brush(Ui.Muted)));
            Grid.SetColumn(info,0);row.Children.Add(info);
            var pick=Ui.Button(selected?"Selected":"Select",()=>
            {
                Config.MonitorDevice=screen.DeviceName;Config.FollowActiveMonitor=false;Update();RenderTab();
            },Config,11,selected,selected?"check":"monitor");
            pick.MinWidth=104;pick.Height=28;pick.Padding=new Thickness(10,3,10,3);pick.Margin=new Thickness(6,0,2,0);
            pick.HorizontalAlignment=HorizontalAlignment.Right;pick.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(pick,1);row.Children.Add(pick);
            table.Children.Add(row);
        }
        _content.Children.Add(table);
        Toggle("Follow active monitor",()=>Config.FollowActiveMonitor,v=>Config.FollowActiveMonitor=v);
        _content.Children.Add(Ui.Text("Changing the monitor never relies on the current mouse position.",12,false,Ui.Brush(Ui.Muted)));
    }
    private void InfoTab()
    {
        _content.Children.Add(Ui.Text("Silo",18,true));
        _content.Children.Add(Ui.Text("Desktop access dock for Windows — groups, idle apps and live theming.",11.5,false,Ui.Brush(Ui.Muted)));
        _content.Children.Add(new Border{Height=16});
        InfoLine("Application","Silo v"+Updates.CurrentVersion);
        InfoLine("Developer","HamirWeb");
        InfoLine("Framework",".NET 10 · WPF");
        LinkLine("Website","hamirweb.ir","https://hamirweb.ir");
        LinkLine("Instagram","@hamirweb","https://www.instagram.com/hamirweb");
        SectionHeader("Factory reset","Wipe every icon and setting and start from scratch.");
        var resetButton=Ui.Button("Factory reset",()=>
        {
            var confirm=System.Windows.MessageBox.Show(this,"Reset Silo to factory defaults?\n\nAll dock items, groups and settings will be removed. This cannot be undone.","Silo",
                MessageBoxButton.YesNo,MessageBoxImage.Warning);
            if(confirm!=MessageBoxResult.Yes)return;
            var defaults=new DockConfig();
            Config.ApplyFrom(defaults);
            Ui.ApplyTheme(Config);
            ConfigStore.Save(Config);
            Update();RebuildShell();
        },Config,12,false,"backup-restore");
        resetButton.MinWidth=150;
        RowSplit("Reset to factory defaults","Removes all dock items and restores the default appearance",resetButton);
        SectionHeader("Updates","Silo checks the release feed and tells you when a new version is out.");
        UpdatesRows();
        _content.Children.Add(new Border{Height=14});
        _content.Children.Add(Ui.Text("© 2026 HamirWeb — all rights reserved.",11,false,Ui.Brush(Ui.Muted)));
    }
    private TextBlock? _updateStatus;
    private Button? _updateButton;
    private void UpdatesRows()
    {
        var autoButton=Ui.Button(Config.AutoUpdate?"Enabled":"Disabled",()=>{Config.AutoUpdate=!Config.AutoUpdate;Update();RenderTab();},Config,12,Config.AutoUpdate,Config.AutoUpdate?"check":"close");
        autoButton.MinWidth=116;
        RowSplit("Auto update","Check for new versions automatically and notify me",autoButton);
        _updateStatus=Ui.Text("",12,false,Ui.Brush(Ui.Muted));
        _updateStatus.Margin=new Thickness(9,2,9,6);
        _updateStatus.TextWrapping=TextWrapping.Wrap;
        _content.Children.Add(_updateStatus);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(6,2,0,10)};
        buttons.Children.Add(Ui.Button("Check for updates",()=>{_=CheckUpdatesAsync();},Config,12,false,"refresh"));
        _updateButton=Ui.Button("Update now",()=>{_=InstallUpdateAsync();},Config,12,true,"download");
        buttons.Children.Add(_updateButton);
        _content.Children.Add(buttons);
        RefreshUpdateControls();
    }
    private void RefreshUpdateControls()
    {
        var latest=Updates.Latest;
        var newer=latest!=null&&Updates.IsNewer(latest);
        if(_updateStatus!=null)
            _updateStatus.Text=newer
                ?$"New version {latest!.Version} is available — you have {Updates.CurrentVersion}."
                :$"You are running Silo {Updates.CurrentVersion}.";
        if(_updateButton!=null)_updateButton.Visibility=newer?Visibility.Visible:Visibility.Collapsed;
    }
    private async Task CheckUpdatesAsync()
    {
        if(_updateStatus!=null)_updateStatus.Text="Checking for updates…";
        var info=await Updates.CheckAsync(true);
        if(info==null&&Updates.LastCheckFailed)
        {
            if(_updateStatus!=null)_updateStatus.Text="Could not check for updates. Try again later.";
            return;
        }
        RefreshUpdateControls();
    }
    private async Task InstallUpdateAsync()
    {
        var info=Updates.Latest;
        if(info==null||!Updates.IsNewer(info))return;
        if(string.IsNullOrWhiteSpace(info.AssetUrl))
        {
            if(_updateStatus!=null)_updateStatus.Text="No installer is attached to this release.";
            return;
        }
        try
        {
            var progress=new Progress<double>(value=>{if(_updateButton!=null)_updateButton.Content=$"Downloading {value*100:0}%";});
            var path=await Updates.DownloadAsync(info,progress);
            if(_updateStatus!=null)_updateStatus.Text="Starting the installer…";
            Updates.Install(path);
        }
        catch(Exception ex)
        {
            if(_updateStatus!=null)_updateStatus.Text="Update failed: "+ex.Message;
        }
    }
    private void InfoLine(string label,string value)
    {
        var row=new DockPanel{Margin=new Thickness(6,8,6,8)};
        var left=Ui.Text(label,12,false,Ui.Brush(Ui.Muted));left.Width=112;
        DockPanel.SetDock(left,Dock.Left);row.Children.Add(left);
        row.Children.Add(Ui.Text(value,13,true));
        _content.Children.Add(row);
        _content.Children.Add(new Border{Height=1,Background=Ui.Hairline(),Margin=new Thickness(6,0,6,0)});
    }
    private void LinkLine(string label,string text,string url)
    {
        var row=new DockPanel{Margin=new Thickness(6,8,6,8)};
        var left=Ui.Text(label,12,false,Ui.Brush(Ui.Muted));left.Width=112;
        DockPanel.SetDock(left,Dock.Left);row.Children.Add(left);
        var link=Ui.Button(text,()=>
        {
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});}catch{}
        },Config,12,true);
        link.HorizontalAlignment=HorizontalAlignment.Left;
        link.Padding=new Thickness(12,5,12,5);
        row.Children.Add(link);
        _content.Children.Add(row);
        _content.Children.Add(new Border{Height=1,Background=Ui.Hairline(),Margin=new Thickness(6,0,6,0)});
    }
    protected override void OnSystemAccentChanged()
    {
        if(Config.Theme!="Windows")return;
        Config.BorderColor=Ui.HexColor(Ui.WindowsAccent());
        Ui.ApplyTheme(Config);Update();RebuildShell();
    }
    private void PickIcon(DockItem item)
    {
        var dialog=new Microsoft.Win32.OpenFileDialog{
            Title="Choose an icon for "+item.Name,
            Filter="Icon files (*.png;*.ico;*.jpg;*.jpeg;*.bmp)|*.png;*.ico;*.jpg;*.jpeg;*.bmp|All files (*.*)|*.*",
            Multiselect=false};
        if(dialog.ShowDialog()!=true)return;
        try
        {
            var file=new FileInfo(dialog.FileName);
            if(file.Length>2*1024*1024){Ui.Message(this,"Icon file is larger than 2 MB.","Silo");return;}
            var directory=System.IO.Path.Combine(ConfigStore.DirectoryPath,"icons");
            Directory.CreateDirectory(directory);
            foreach(var old in Directory.GetFiles(directory,item.Id+".*"))try{File.Delete(old);}catch{}
            var destination=System.IO.Path.Combine(directory,item.Id+file.Extension.ToLowerInvariant());
            File.Copy(file.FullName,destination,true);
            item.IconPath=destination;Update();RenderTab();
        }
        catch(Exception ex){Ui.Message(this,"Could not use that icon:\n"+ex.Message,"Silo");}
    }
    private Grid RowSplit(string title,string description,FrameworkElement control)
    {
        var row=new Grid{Margin=new Thickness(9,8,7,8)};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        labels.Children.Add(Ui.Text(title,14.5,true));
        labels.Children.Add(Ui.Text(description,11,false,Ui.Brush(Ui.Muted)));
        Grid.SetColumn(labels,0);row.Children.Add(labels);
        control.VerticalAlignment=VerticalAlignment.Center;
        control.HorizontalAlignment=HorizontalAlignment.Right;
        Grid.SetColumn(control,1);row.Children.Add(control);
        _content.Children.Add(row);
        return row;
    }
    private StackPanel Row(string title,string description)
    {
        var row=new StackPanel{Margin=new Thickness(9,8,7,15)};
        row.Children.Add(Ui.Text(title,14.5,true));
        row.Children.Add(Ui.Text(description,11,false,Ui.Brush(Ui.Muted)));
        row.Children.Add(new Border{Height=8});
        _content.Children.Add(row);
        return row;
    }
    private void Toggle(string title,Func<bool> get,Action<bool> set)
    {
        var button=Ui.Button(get()?"Enabled":"Disabled",()=>{set(!get());Update();RenderTab();},Config,12,get(),get()?"check":"close");
        button.MinWidth=116;
        RowSplit(title,"Click to toggle",button);
    }
    private void Range(string title,int min,int max,Func<int> read,Action<int> write,string unit,int step=1)
    {
        var row=Row(title,$"{min} – {max} {unit}");
        var holder=new Grid{Margin=new Thickness(8,3,9,4),Height=32};
        holder.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        holder.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(94)});
        var sliderHost=new Grid{Height=31};
        var track=new Border{Height=5,CornerRadius=new CornerRadius(3),Background=Ui.TrackBg(),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,15,0)};
        sliderHost.Children.Add(track);
        var fill=new Border{Height=5,CornerRadius=new CornerRadius(3),Background=Ui.Brush(Ui.Accent(Config)),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        sliderHost.Children.Add(fill);
        var knob=new Ellipse{Width=17,Height=17,Fill=Ui.Brush(Ui.SoftGold),Stroke=Ui.B(130,255,255,255),StrokeThickness=1,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
        sliderHost.Children.Add(knob);
        var input=new Slider{Minimum=min,Maximum=max,Value=Math.Clamp(read(),min,max),TickFrequency=step,IsSnapToTickEnabled=step>1,
            Opacity=.02,Background=Brushes.Transparent,VerticalAlignment=VerticalAlignment.Stretch,Cursor=Cursors.Hand};
        sliderHost.Children.Add(input);
        Grid.SetColumn(sliderHost,0);holder.Children.Add(sliderHost);
        var value=Ui.Text(input.Value.ToString("0")+" "+unit,13,true,Ui.Brush(Ui.SoftGold));
        value.HorizontalAlignment=HorizontalAlignment.Center;Grid.SetColumn(value,1);holder.Children.Add(value);
        void Paint()
        {
            var w=Math.Max(1,sliderHost.ActualWidth);
            var fraction=(input.Value-min)/(max-min);
            var travel=Math.Max(0,w-knob.Width);
            knob.Margin=new Thickness(travel*fraction,0,0,0);
            fill.Width=Math.Max(0,travel*fraction+knob.Width/2);
            value.Text=((int)Math.Round(input.Value)).ToString()+" "+unit;
        }
        input.ValueChanged+=(_,_)=>{write((int)Math.Round(input.Value));Paint();Update();};
        sliderHost.SizeChanged+=(_,_)=>Paint();
        row.Children.Add(holder);
    }
    private Brush PreviewBackdropBrush()=>_previewBackdrop switch
    {
        "Silo"=>new LinearGradientBrush(new GradientStopCollection{
            new(WpfColorShim.FromRgb(0x12,0x15,0x1C),0),
            new(WpfColorShim.FromRgb(0xFF,0x6B,0x00),.42),
            new(WpfColorShim.FromRgb(0xFF,0x9A,0x00),.72),
            new(WpfColorShim.FromRgb(0xFF,0xE4,0xC2),1)},new Point(0,0),new Point(1,1)),
        "White"=>new SolidColorBrush(WpfColorShim.FromRgb(255,255,255)),
        "Black"=>new SolidColorBrush(WpfColorShim.FromRgb(0,0,0)),
        _=>new LinearGradientBrush(new GradientStopCollection{
            new(WpfColorShim.FromRgb(0x84,0x2D,0xDE),0),
            new(WpfColorShim.FromRgb(0x08,0xE6,0xF2),.34),
            new(WpfColorShim.FromRgb(0x1D,0x71,0xDE),.66),
            new(WpfColorShim.FromRgb(0x2E,0x3A,0x4A),1)},new Point(0,0),new Point(1,1))
    };
    private FrameworkElement PreviewBackdropRow()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,0)};
        foreach(var (label,value) in new[]{("Silo","Silo"),("White","White"),("Black","Black"),("Gradient","Gradient")})
        {
            var button=Ui.Button(label,()=>{_previewBackdrop=value;RenderPreview();},Config,10.5,_previewBackdrop==value);
            button.Padding=new Thickness(9,4,9,4);button.Margin=new Thickness(0,0,5,0);
            row.Children.Add(button);
        }
        return row;
    }
    private void RenderPreview()
    {
        _preview.Children.Clear();
        _preview.Children.Add(Ui.Text("◉  Live preview",16.5,true));
        _preview.Children.Add(Ui.Text("A real-time preview of your dock with the current settings.",11,false,Ui.Brush(Ui.Muted)));
        _preview.Children.Add(new Border{Height=20});
        var frame=new Border{Width=Math.Clamp(Config.DockWidth*.8,76,138),Height=252,HorizontalAlignment=HorizontalAlignment.Center,
            BorderThickness=new Thickness(Config.BorderThickness),BorderBrush=Ui.Brush(Ui.BorderColor(Config)),Background=Ui.Glass(Config),
            CornerRadius=Config.Edge=="Right"?new CornerRadius(Config.CornerRadius,0,0,Config.CornerRadius):new CornerRadius(0,Config.CornerRadius,Config.CornerRadius,0)};
        if(Config.ShadowIntensity>0)
        {
            var dx=Config.ShadowX;var dy=Config.ShadowY;
            var depth=Math.Sqrt(dx*dx+dy*dy);
            var direction=Math.Atan2(-dy,dx)*180/Math.PI;if(direction<0)direction+=360;
            frame.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,ShadowDepth=depth,Direction=direction,
                BlurRadius=Config.ShadowBlur+Config.ShadowSpread*1.5,Opacity=Config.ShadowIntensity/100.0};
        }
        var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};frame.Child=stack;
        var previewLogo=Ui.Logo(38,28);previewLogo.Margin=new Thickness(0,7,0,5);stack.Children.Add(previewLogo);
        stack.Children.Add(Ui.Divider());
        var apps=Config.Items.Where(x=>x.Kind=="App").Take(2).ToArray();
        foreach(var app in apps)
        {
            var image=Ui.PathIcon(app.Path);
            if(image!=null)stack.Children.Add(new WpfImage{Source=image,Width=36,Height=36,Margin=new Thickness(0,7,0,2)});
        }
        if(apps.Length==0)foreach(var text in new[]{"◈","▣","⌘"})
            stack.Children.Add(new TextBlock{Text=text,Foreground=Ui.Brush(Ui.SoftGold),FontSize=29,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,7,0,7)});
        stack.Children.Add(Ui.Divider());
        stack.Children.Add(IconShapes.Plus(18,Ui.Brush(Ui.SoftGold)));
        var backdropHost=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=Ui.CardBorder(),
            Padding=new Thickness(12,10,12,10),Background=PreviewBackdropBrush(),HorizontalAlignment=HorizontalAlignment.Stretch};
        backdropHost.Child=frame;
        _preview.Children.Add(PreviewBackdropRow());
        _preview.Children.Add(new Border{Height=8});
        _preview.Children.Add(backdropHost);
        _preview.Children.Add(new Border{Height=12});
        _preview.Children.Add(Ui.Text($"{Config.Items.Count} top-level items · {Config.DockWidth}px width",11,false,Ui.Brush(Ui.Muted)));
        _preview.Children.Add(Ui.Text("ⓘ  Inner edge stays straight when docked to the screen edge.",11,false,Ui.Brush(Ui.Muted)));
    }
}
