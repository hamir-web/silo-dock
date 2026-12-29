using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using WpfImage=System.Windows.Controls.Image;

namespace HamirDock;

internal abstract class DialogGlass:GlassWindow
{
    protected DialogGlass(DockConfig cfg):base(cfg)
    {
        ShowInTaskbar=false;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        ShowActivated=true;
        Loaded+=(_,_)=>ClipWindow();
    }
    protected void CenterToDisplay()
    {
        if(!IsLoaded)return;
        var own=Owner!=null?new WindowInteropHelper(Owner).Handle:IntPtr.Zero;
        var screen=own!=IntPtr.Zero?Forms.Screen.FromHandle(own):Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        var hwnd=new WindowInteropHelper(this).Handle;
        if(!Native.GetWindowRect(hwnd,out var rect))return;
        var a=screen.WorkingArea;
        Native.Move(hwnd,a.Left+(a.Width-(rect.Right-rect.Left))/2,a.Top+(a.Height-(rect.Bottom-rect.Top))/2);
    }
    protected override void ClipWindow() => base.ClipWindow();

}

internal sealed class MenuEntry
{
    internal string Label="";
    internal string Glyph="";
    internal Action? Action;
    internal bool Checked;
    internal bool Danger;
}

internal sealed class PopupMenuWindow:DialogGlass
{
    private Action? _afterClose;
    private bool _dismissed;
    internal PopupMenuWindow(DockConfig cfg,IEnumerable<MenuEntry> entries,double left,double top,
        double areaLeft,double areaTop,double areaRight,double areaBottom):base(cfg)
    {
        WindowStartupLocation=WindowStartupLocation.Manual;
        Title="Silo menu";
        Width=244;
        var list=entries.ToList();
        Height=14+list.Count*36+6;
        var panel=Ui.Panel(cfg,9,true);panel.Padding=new Thickness(7);
        var stack=new StackPanel();panel.Child=stack;Content=panel;
        foreach(var entry in list)
        {
            var row=new Border{Height=34,Margin=new Thickness(1),Padding=new Thickness(10,0,9,0),CornerRadius=new CornerRadius(7),
                Background=Brushes.Transparent,Cursor=Cursors.Hand};
            var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(27)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            var color=entry.Checked?Ui.SoftGold:entry.Danger?DangerColor:Ui.Muted;
            var glyph=Ui.Text(entry.Checked?"\uE73E":entry.Glyph,13,false,Ui.Brush(color));
            glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");grid.Children.Add(glyph);
            var label=Ui.Text(entry.Label,12.5,entry.Checked,Ui.Brush(entry.Danger?DangerColor:Ui.White));
            Grid.SetColumn(label,1);grid.Children.Add(label);
            row.Child=grid;
            row.MouseEnter+=(_,_)=>row.Background=Ui.B(80,158,121,52);
            row.MouseLeave+=(_,_)=>row.Background=Brushes.Transparent;
            row.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;Pick(entry);};
            stack.Children.Add(row);
        }
        Left=Math.Clamp(left,areaLeft+4,Math.Max(areaLeft+4,areaRight-Width-4));
        Top=Math.Clamp(top,areaTop+4,Math.Max(areaTop+4,areaBottom-Height-4));
        Closed+=(_,_)=>
        {
            var action=_afterClose;_afterClose=null;
            if(action!=null)Dispatcher.BeginInvoke(action,System.Windows.Threading.DispatcherPriority.Background);
        };
        Deactivated+=(_,_)=>
        {
            if(_dismissed||_afterClose!=null)return;
            _dismissed=true;
            Dispatcher.BeginInvoke(new Action(Close),System.Windows.Threading.DispatcherPriority.Background);
        };
    }
    private static Color DangerColor=>Color.FromRgb(255,122,122);
    private void Pick(MenuEntry entry)
    {
        if(_dismissed||_afterClose!=null)return;
        _dismissed=true;_afterClose=entry.Action;Close();
    }
}

internal sealed class PromptWindow:DialogGlass
{
    private readonly TextBox _input;
    private PromptWindow(Window parent,string caption,string initial,DockConfig cfg):base(cfg)
    {
        Owner=parent;Title=caption;Width=390;Height=218;Topmost=true;
        var shell=Ui.Panel(cfg,10,true);shell.Padding=new Thickness(22);
        var stack=new StackPanel();shell.Child=stack;Content=shell;
        stack.Children.Add(Ui.Text(caption,20,true));
        stack.Children.Add(Ui.Text("Enter a name for this item",12,false,Ui.Brush(Ui.Muted)));
        _input=new TextBox{Text=initial,Height=36,FontSize=15,BorderThickness=new Thickness(0),
            Background=Brushes.Transparent,Foreground=Ui.Brush(Ui.White),CaretBrush=Ui.Brush(Ui.AccentColor),
            SelectionBrush=Ui.WithAlpha(120,Ui.AccentColor),Padding=new Thickness(8,6,8,6),MaxLength=60,
            VerticalContentAlignment=VerticalAlignment.Center};
        var field=new Border{Margin=new Thickness(0,20,0,20),Height=38,CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(1.5),
            BorderBrush=Ui.WithAlpha(95,Ui.AccentColor),Background=Ui.FieldBg(),Child=_input};
        field.MouseEnter+=(_,_)=>field.BorderBrush=Ui.WithAlpha(190,Ui.AccentColor);
        field.MouseLeave+=(_,_)=>field.BorderBrush=_input.IsKeyboardFocusWithin?Ui.Brush(Ui.AccentColor):Ui.WithAlpha(95,Ui.AccentColor);
        _input.GotKeyboardFocus+=(_,_)=>{field.BorderBrush=Ui.Brush(Ui.AccentColor);field.BorderThickness=new Thickness(2);};
        _input.LostKeyboardFocus+=(_,_)=>{field.BorderBrush=Ui.WithAlpha(95,Ui.AccentColor);field.BorderThickness=new Thickness(1.5);};
        _input.BorderBrush=Brushes.Transparent;
        stack.Children.Add(field);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        buttons.Children.Add(Ui.Button("Cancel",()=>{DialogResult=false;},cfg));
        buttons.Children.Add(Ui.Button("Save",Save,cfg,13,true));stack.Children.Add(buttons);
        Loaded+=(_,_)=>{_input.Focus();_input.SelectAll();};
        _input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Save();if(e.Key==Key.Escape){DialogResult=false;}};
    }
    private void Save(){if(string.IsNullOrWhiteSpace(_input.Text))return;DialogResult=true;}
    internal static string? Ask(Window owner,string caption,string initial)
    {
        var cfg=(owner as GlassWindow)?.Config ?? new DockConfig();
        var prompt=new PromptWindow(owner,caption,initial,cfg);
        return prompt.ShowDialog()==true?prompt._input.Text.Trim():null;
    }
}

internal sealed class DockMenuWindow:DialogGlass
{
    private readonly DockWindow _dock;
    private readonly StackPanel _content=new();
    private DisplayFlyoutWindow? _flyout;
    private Action? _afterClose;
    private bool _dismissed;

    internal DockMenuWindow(DockWindow dock,DockConfig cfg):base(cfg)
    {
        _dock=dock;Title="Silo menu";
        Width=344;Height=585;Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
        var border=Ui.Panel(cfg,10,true);border.Padding=new Thickness(15,13,15,12);
        Content=border;
        var scroll=new ScrollViewer
        {
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            Content=_content,Background=System.Windows.Media.Brushes.Transparent
        };
        border.Child=scroll;
        var header=new DockPanel{Height=57,Margin=new Thickness(9,0,9,2)};
        var logo=Ui.Logo(44,34);DockPanel.SetDock(logo,Dock.Left);header.Children.Add(logo);
        var version=new Border
        {
            Padding=new Thickness(8,3,8,3),Margin=new Thickness(8,8,4,8),
            BorderBrush=Ui.B(171,247,189,38),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),
            Background=Ui.WithAlpha(65,Ui.AccentColor),Child=Ui.Text("v1.0.0",10.5,true,Ui.Brush(Ui.SoftGold))
        };
        DockPanel.SetDock(version,Dock.Right);header.Children.Add(version);
        header.Children.Add(Ui.Text("Silo",18.5,true));
        _content.Children.Add(header);
        _content.Children.Add(Ui.Divider());
        Row("\uE710","Add programs...",_dock.OpenPicker);
        Row("\uE713","Appearance Settings...",_dock.OpenSettings);
        Row("\uE8B7","Add folder...",_dock.OpenFolder);
        Row("\uE80F","New named group...",_dock.CreateGroup);
        Row("\uE8A5","Add section...",_dock.CreateSection);
        _content.Children.Add(Ui.Divider());
        Row("\uE8A7","Dock on left",()=>_dock.SetEdge("Left"),cfg.Edge=="Left");
        Row("\uE8A7","Dock on right",()=>_dock.SetEdge("Right"),cfg.Edge=="Right");
        Row("\uE890","Always visible",_dock.ToggleVisible,cfg.AlwaysVisible);
        Row("\uE782","Start with Windows",_dock.ToggleStartup,Startup.Enabled());
        _content.Children.Add(Ui.Divider());
        Row("\uE7F4","Display",OpenDisplays,false,true,true);
        _content.Children.Add(Ui.Divider());
        Row("\uE8AC","Exit Silo",_dock.Exit);
        Closed+=(_,_)=>
        {
            if(_flyout!=null){_flyout.Close();_flyout=null;}
            var action=_afterClose;
            if(action!=null)Dispatcher.BeginInvoke(action,System.Windows.Threading.DispatcherPriority.Background);
        };
        Deactivated+=(_,_)=>
        {
            if(_dismissed || _flyout?.IsVisible==true)return;
            _dismissed=true;
            Dispatcher.BeginInvoke(new Action(()=>Close()),System.Windows.Threading.DispatcherPriority.Background);
        };
    }
    private void InvokeAfterClose(Action action)
    {
        if(_dismissed)return;
        _afterClose=action;
        _dismissed=true;
        // Never show an owned modal window from inside the Closing/Deactivated event of this menu.
        Close();
    }
    private void Row(string symbol,string label,Action action,bool selected=false,bool keepOpen=false,bool arrow=false)
    {
        var row=new Border
        {
            Height=37,Margin=new Thickness(2,1,2,1),Padding=new Thickness(12,0,11,0),
            CornerRadius=new CornerRadius(8),
            Background=selected?Ui.B(77,163,125,43):Ui.B(4,255,255,255),
            BorderBrush=selected?Ui.WithAlpha(155,Ui.AccentColor):Ui.B(0,0,0,0),
            BorderThickness=new Thickness(1),Cursor=Cursors.Hand
        };
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(35)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(23)});
        var glyph=Ui.Text(symbol,18,false,Ui.Brush(selected?Ui.SoftGold:Ui.Muted));
        glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");Grid.SetColumn(glyph,0);grid.Children.Add(glyph);
        var title=Ui.Text(label,13.2,selected,Ui.Brush(selected?Ui.White:Ui.White));
        Grid.SetColumn(title,1);grid.Children.Add(title);
        if(selected||arrow)
        {
            var mark=Ui.Text(arrow?"›":"✓",selected?16:21,true,Ui.Brush(Ui.SoftGold));
            mark.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(mark,2);grid.Children.Add(mark);
        }
        row.Child=grid;
        var normal=row.Background;
        row.MouseEnter+=(_,_)=>row.Background=Ui.B(75,158,121,52);
        row.MouseLeave+=(_,_)=>row.Background=normal;
        row.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(keepOpen)action();else InvokeAfterClose(action);};
        _content.Children.Add(row);
    }
    private void OpenDisplays()
    {
        if(_flyout!=null){_flyout.Close();_flyout=null;return;}
        var fly=new DisplayFlyoutWindow(Config,_dock,InvokeAfterClose){Owner=this};
        _flyout=fly;
        fly.Closed+=(_,_)=>{if(ReferenceEquals(_flyout,fly))_flyout=null;};
        fly.Show();
        // Explicit flyout, not an inline section that can be clipped by the menu.
        var area=Forms.Screen.FromPoint(Forms.Cursor.Position).WorkingArea;
        var preferred=Left-fly.Width-8;
        if(preferred<area.Left+4)preferred=Left+Width+8;
        fly.Left=Math.Clamp(preferred,area.Left+4,area.Right-fly.Width-4);
        fly.Top=Math.Clamp(Top+Height-fly.Height-68,area.Top+4,area.Bottom-fly.Height-4);
        fly.Activate();
    }

}

internal sealed class DisplayFlyoutWindow:DialogGlass
{
    private bool _isClosing;
    internal DisplayFlyoutWindow(DockConfig cfg,DockWindow dock,Action<Action> select):base(cfg)
    {
        Title="Display selection";
        var screens=Forms.Screen.AllScreens;
        Width=272;Height=28+(screens.Length+2)*47;
        Topmost=true;WindowStartupLocation=WindowStartupLocation.Manual;
        var glass=Ui.Panel(cfg,8,true);
        glass.Padding=new Thickness(10);
        var stack=new StackPanel();glass.Child=stack;Content=glass;
        for(int i=0;i<screens.Length;i++)
        {
            var screen=screens[i];
            var selected=cfg.MonitorDevice==screen.DeviceName ||
                (string.IsNullOrEmpty(cfg.MonitorDevice) && screen.Primary && !cfg.FollowActiveMonitor);
            AddOption(stack,$"Monitor {i+1}"+(screen.Primary?" · Primary":""),
                $"{screen.Bounds.Width} × {screen.Bounds.Height}",selected,()=>dock.SetScreen(screen),select);
        }
        AddOption(stack,"Next monitor", "Switch to the next connected display",false,dock.NextMonitor,select);
        AddOption(stack,"Follow active monitor", "Move when the active app changes display",
            cfg.FollowActiveMonitor,dock.ToggleFollow,select);
        Closing+=(_,_)=>_isClosing=true;
        Deactivated+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(!_isClosing&&IsVisible)Close();}),
            System.Windows.Threading.DispatcherPriority.Background);
    }
    private void AddOption(StackPanel parent,string title,string hint,bool selected,Action action,Action<Action> run)
    {
        var border=new Border{Margin=new Thickness(2),Height=43,Padding=new Thickness(12,2,9,2),
            CornerRadius=new CornerRadius(8),Background=selected?Ui.B(90,148,114,42):Ui.B(25,65,84,108),
            BorderBrush=selected?Ui.WithAlpha(170,Ui.AccentColor):Ui.B(26,209,221,238),BorderThickness=new Thickness(1),
            Cursor=Cursors.Hand};
        var row=new DockPanel();border.Child=row;
        if(selected){var check=Ui.Text("✓",16,true,Ui.Brush(Ui.SoftGold));DockPanel.SetDock(check,Dock.Right);row.Children.Add(check);}
        var texts=new StackPanel();texts.Children.Add(Ui.Text(title,12.5,selected));
        texts.Children.Add(Ui.Text(hint,9.5,false,Ui.Brush(Ui.Muted)));row.Children.Add(texts);
        border.MouseEnter+=(_,_)=>border.Background=Ui.B(95,154,123,53);
        border.MouseLeave+=(_,_)=>border.Background=selected?Ui.B(90,148,114,42):Ui.B(25,65,84,108);
        border.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;run(action);};
        parent.Children.Add(border);
    }
}

internal sealed class GroupWindow:DialogGlass
{
    private readonly DockItem _group;
    private readonly Action<DockItem> _launch;
    private readonly Action _changed;
    private readonly StackPanel _items=new(){Margin=new Thickness(0,4,0,0)};
    private readonly TextBlock _count=Ui.Text("",11,false,Ui.Brush(Ui.Muted));
    private readonly TextBlock _nameBlock;
    private readonly StackPanel _footer=new(){Margin=new Thickness(3,6,3,0)};
    private Button _selectButton=null!;
    private System.Windows.Shapes.Path _selectIcon=null!;
    private readonly HashSet<string> _selected=new();
    private bool _selectMode;
    internal DockItem Group=>_group;
    internal GroupWindow(DockConfig cfg,DockItem group,Action<DockItem> launch,Action changed):base(cfg)
    {
        _group=group;_launch=launch;_changed=changed;
        Title="Group: "+group.Name;Width=206;SizeToContent=SizeToContent.Height;MaxHeight=560;Topmost=true;
        WindowStartupLocation=WindowStartupLocation.Manual;
        var root=Ui.Panel(cfg,12,true);root.Padding=new Thickness(10,9,10,10);Content=root;
        var stack=new StackPanel();root.Child=stack;
        var head=new Grid{Margin=new Thickness(3,0,3,6)};
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        head.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        _nameBlock=Ui.Text(group.Name,13.5,true);
        _nameBlock.Cursor=Cursors.Hand;_nameBlock.VerticalAlignment=VerticalAlignment.Center;
        _nameBlock.ToolTip="Click to rename";
        _nameBlock.MouseLeftButtonUp+=(_,_)=>RenameGroup();
        Grid.SetColumn(_nameBlock,0);head.Children.Add(_nameBlock);
        var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        _selectButton=Ui.Button("",()=>{_selectMode=!_selectMode;if(!_selectMode)_selected.Clear();Refresh();},cfg,13,_selectMode);
        _selectIcon=IconShapes.SelectAll(14,Ui.Brush(Ui.SoftGold));
        _selectButton.Content=_selectIcon;
        _selectButton.Width=26;_selectButton.Height=26;_selectButton.Padding=new Thickness(0);_selectButton.Margin=new Thickness(0,0,10,0);
        _selectButton.ToolTip="Select several icons to act on them together";
        tools.Children.Add(_selectButton);
        var add=Ui.Button("",AddApps,cfg,15,true);
        add.Content=IconShapes.Plus(13,Ui.Brush(Ui.SoftGold));
        add.Width=26;add.Height=26;add.Padding=new Thickness(0);add.Margin=new Thickness(0);
        tools.Children.Add(add);
        Grid.SetColumn(tools,1);head.Children.Add(tools);
        stack.Children.Add(head);
        stack.Children.Add(new Border{Height=1,Margin=new Thickness(2,0,2,6),Background=Ui.WithAlpha(80,Ui.AccentColor)});
        var sc=new ScrollViewer{Content=_items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=420,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        stack.Children.Add(sc);
        stack.Children.Add(_footer);
        AllowDrop=true;
        DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("HamirDock.Internal")?DragDropEffects.Move:e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        Drop+=(_,e)=>
        {
            if(e.Data.GetDataPresent(DataFormats.FileDrop)&&e.Data.GetData(DataFormats.FileDrop) is string[] files)
                (Owner as DockWindow)?.AddPaths(files,_group);
            else if(e.Data.GetDataPresent("HamirDock.Internal")&&e.Data.GetData("HamirDock.Internal") is string id)
            {
                var dock=Owner as DockWindow;
                List<DockItem>? parent=null;
                var item=dock?.Locate(id,out parent);
                if(item?.Kind=="App"&&parent!=null&&parent!=_group.Children)
                {
                    parent.Remove(item);_group.Children.Add(item);_changed();
                }
            }
            Refresh();e.Handled=true;
        };
        // Accordion reveal: the list slides out from the dock edge while fading in.
        var slide=new TranslateTransform(cfg.Edge=="Right"?16:-16,0);
        root.RenderTransform=slide;root.Opacity=0;
        Loaded+=(_,_)=>
        {
            var ease=new System.Windows.Media.Animation.QuadraticEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut};
            var duration=TimeSpan.FromMilliseconds(190);
            root.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,duration){EasingFunction=ease});
            slide.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(cfg.Edge=="Right"?16:-16,0,duration){EasingFunction=ease});
        };
        Refresh();
    }
    private void RenameGroup()
    {
        var value=PromptWindow.Ask(this,"Rename group",_group.Name);
        if(value==null||value.Trim().Length==0)return;
        _group.Name=value.Trim();
        _nameBlock.Text=_group.Name;
        _changed();
    }
    private void AddApps()
    {
        var entries=new List<MenuEntry>
        {
            new(){Label="Add applications...",Glyph="\uE71D",Action=()=>
            {
                var p=new PickerWindow(Config){Owner=this};
                if(p.ShowDialog()==true){(Owner as DockWindow)?.AddCatalogApps(p.SelectedApps,_group);Refresh();}
            }},
            new(){Label="Add folder...",Glyph="\uE8B7",Action=()=>
            {
                using var dlg=new Forms.FolderBrowserDialog{Description="Select a folder to pin to this group"};
                if(dlg.ShowDialog()==Forms.DialogResult.OK){(Owner as DockWindow)?.AddPaths(new[]{dlg.SelectedPath},_group);Refresh();}
            }},
            new(){Label="Add files...",Glyph="\uE8E5",Action=()=>
            {
                var dlg=new Microsoft.Win32.OpenFileDialog{Title="Select files to pin",Multiselect=true};
                if(dlg.ShowDialog()==true){(Owner as DockWindow)?.AddPaths(dlg.FileNames,_group);Refresh();}
            }}
        };
        OpenPopupMenu(entries);
    }
    private void Refresh()
    {
        _items.Children.Clear();
        _selectButton.Foreground=Ui.Brush(_selectMode?Ui.SoftGold:Ui.White);
        _selectIcon.Fill=Ui.Brush(_selectMode?Ui.SoftGold:Ui.White);
        _selectButton.Background=_selectMode?Ui.WithAlpha(120,Ui.AccentColor):Ui.WithAlpha(45,Ui.Muted);
        if(_selectMode)_selected.RemoveWhere(id=>_group.Children.All(c=>c.Id!=id));
        foreach(var app in _group.Children.ToArray())
        {
            var idle=IdleManager.IsIdle(app);
            var isSelected=_selectMode&&_selected.Contains(app.Id);
            var row=new Border{Height=44,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,2,0,2),Padding=new Thickness(6,4,8,4),
                Background=isSelected?Ui.WithAlpha(96,Ui.AccentColor):Brushes.Transparent,Cursor=Cursors.Hand,Opacity=idle?.55:1};
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(_selectMode?28:0)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            if(_selectMode)
            {
                var tick=Ui.Text("✓",11,true,Ui.Brush(Ui.AccentColor));
                tick.HorizontalAlignment=HorizontalAlignment.Center;tick.VerticalAlignment=VerticalAlignment.Center;
                tick.Visibility=isSelected?Visibility.Visible:Visibility.Collapsed;
                var box=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(1),
                    BorderBrush=isSelected?Ui.Brush(Ui.AccentColor):Ui.FieldBorder(),Background=Ui.FieldBg(),Child=tick,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                Grid.SetColumn(box,0);grid.Children.Add(box);
            }
            var img=Ui.PathIcon(app.Path);
            FrameworkElement icon;
            if(img!=null)
            {
                var picture=new WpfImage{Source=img,Width=28,Height=28,Stretch=Stretch.Uniform};
                RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
                icon=picture;
            }
            else icon=Ui.Text("◈",20,true,Ui.Brush(Ui.SoftGold));
            icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(icon,1);grid.Children.Add(icon);
            var label=Ui.Text(app.Name+(idle?" · Idle":""),12,false);
            label.Margin=new Thickness(8,0,0,0);
            Grid.SetColumn(label,2);grid.Children.Add(label);
            row.Child=grid;
            row.MouseEnter+=(_,_)=>row.Background=isSelected?Ui.WithAlpha(96,Ui.AccentColor):Ui.WithAlpha(72,Ui.AccentColor);
            row.MouseLeave+=(_,_)=>row.Background=isSelected?Ui.WithAlpha(96,Ui.AccentColor):Brushes.Transparent;
            Point down=default;bool dragged=false;
            row.PreviewMouseLeftButtonDown+=(_,e)=>{down=e.GetPosition(row);dragged=false;};
            row.PreviewMouseMove+=(_,e)=>
            {
                if(_selectMode||app.Locked)return;
                if(e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(row)-down).Length>7)
                {
                    dragged=true;
                    System.Windows.DragDrop.DoDragDrop(row,new System.Windows.DataObject("HamirDock.Internal",app.Id),DragDropEffects.Move);
                }
            };
            row.MouseLeftButtonUp+=(_,_)=>
            {
                if(_selectMode)
                {
                    if(!_selected.Remove(app.Id))_selected.Add(app.Id);
                    Refresh();return;
                }
                if(!dragged){_launch(app);Refresh();}
                dragged=false;
            };
            row.MouseRightButtonUp+=(_,e)=>
            {
                e.Handled=true;
                var entries=new List<MenuEntry>();
                if(IdleManager.IsIdle(app))entries.Add(new MenuEntry{Label="Activate (resume)",Glyph="\uE768",Action=()=>{(Owner as DockWindow)?.ActivateItem(app);Refresh();}});
                else if(IdleManager.IsRunning(app))entries.Add(new MenuEntry{Label="Send to Idle",Glyph="\uE769",Action=()=>{(Owner as DockWindow)?.SendToIdle(app);Refresh();}});
                entries.Add(new MenuEntry{Label=app.Locked?"Unlock icon":"Lock icon",Glyph=app.Locked?"\uE785":"\uE72E",Action=()=>{app.Locked=!app.Locked;_changed();Refresh();}});
                if(!app.Locked)entries.Add(new MenuEntry{Label="Move out of group",Glyph="\uE8B7",Action=()=>{_group.Children.Remove(app);Config.Items.Add(app);_changed();Refresh();}});
                entries.Add(new MenuEntry{Label="Rename shortcut...",Glyph="\uE70F",Action=()=>{var name=PromptWindow.Ask(this,"Rename shortcut",app.Name);if(name!=null){app.Name=name;_changed();Refresh();}}});
                OpenPopupMenu(entries);
            };
            _items.Children.Add(row);
        }
        BuildFooter();
    }
    private void BuildFooter()
    {
        _footer.Children.Clear();
        if(!_selectMode)
        {
            _count.Text=_group.Children.Count+" applications";
            _footer.Children.Add(_count);
            return;
        }
        _count.Text=_selected.Count+" selected";
        _footer.Children.Add(_count);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var remove=Ui.Button("Remove",()=>
        {
            var items=_group.Children.Where(c=>_selected.Contains(c.Id)&&!c.Locked).ToArray();
            if(items.Length==0)return;
            foreach(var item in items)_group.Children.Remove(item);
            _selected.Clear();_selectMode=false;
            _changed();Refresh();
            DesktopLinks.OfferShortcuts(this,Config,items);
        },Config,11);
        actions.Children.Add(remove);
        _footer.Children.Add(actions);
    }
}
