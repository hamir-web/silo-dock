using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using WpfImage=System.Windows.Controls.Image;

namespace HamirDock;

internal sealed record CatalogApp(string Name,string Path,string Source);

internal static class Catalog
{
    internal static List<CatalogApp> EnumerateShortcuts()
    {
        var entries=new Dictionary<string,CatalogApp>(StringComparer.OrdinalIgnoreCase);
        foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)})
        {
            if(!Directory.Exists(root))continue;
            var stack=new Stack<string>();stack.Push(root);
            while(stack.Count>0)
            {
                var dir=stack.Pop();
                try
                {
                    foreach(var child in Directory.EnumerateDirectories(dir))stack.Push(child);
                    foreach(var file in Directory.EnumerateFiles(dir))
                    {
                        if(!new[]{".lnk",".url"}.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase))continue;
                        var name=Path.GetFileNameWithoutExtension(file);
                        if(name.StartsWith("Uninstall",StringComparison.OrdinalIgnoreCase)||name.StartsWith("Remove ",StringComparison.OrdinalIgnoreCase))continue;
                        entries.TryAdd(file,new CatalogApp(name,file,"Start menu"));
                    }
                }
                catch(UnauthorizedAccessException){}catch(IOException){}
            }
        }
        foreach(var pair in new[]{
            ("File Explorer",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")),
            ("Notepad",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"notepad.exe")),
            ("PowerShell",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsPowerShell","v1.0","powershell.exe"))})
            if(File.Exists(pair.Item2))entries.TryAdd(pair.Item2,new CatalogApp(pair.Item1,pair.Item2,"System"));
        return entries.Values.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    internal static List<CatalogApp> EnumerateWindowsApps()
    {
        var entries=new Dictionary<string,CatalogApp>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var psi=new ProcessStartInfo("powershell.exe")
            {
                Arguments="-NoProfile -NonInteractive -Command \"Get-StartApps | ConvertTo-Json -Compress\"",
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
            };
            using var proc=Process.Start(psi);
            if(proc!=null)
            {
                var read=proc.StandardOutput.ReadToEndAsync();
                if(proc.WaitForExit(5500)&&read.IsCompletedSuccessfully)
                {
                    var data=read.Result;
                    if(!string.IsNullOrWhiteSpace(data))
                    {
                        using var json=JsonDocument.Parse(data);
                        var elements=json.RootElement.ValueKind==JsonValueKind.Array?
                            json.RootElement.EnumerateArray().ToArray():new[]{json.RootElement};
                        foreach(var node in elements)
                        {
                            if(!node.TryGetProperty("Name",out var name)||!node.TryGetProperty("AppID",out var appid))continue;
                            var title=name.GetString();var id=appid.GetString();
                            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(title))continue;
                            var target="shell:AppsFolder\\"+id;
                            entries.TryAdd(target,new CatalogApp(title,target,"Windows apps"));
                        }
                    }
                }
                else if(!proc.HasExited){try{proc.Kill(true);}catch{}}
            }
        }
        catch{}
        return entries.Values.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }

}

internal sealed class PickerWindow:DialogGlass
{
    private readonly TextBox _search;
    private readonly StackPanel _results=new();
    private readonly TextBlock _count=Ui.Text("Reading Start menu shortcuts...",12,false,Ui.Brush(Ui.Muted));
    private readonly HashSet<string> _selected=new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CatalogApp> _found=new();
    private bool _ready;
    private bool _closed;
    private string _filter="All apps";
    private readonly Button _commit;
    private readonly System.Windows.Threading.DispatcherTimer _searchTimer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    internal List<CatalogApp> SelectedApps{get;}=new();
    internal PickerWindow(DockConfig cfg):base(cfg)
    {
        Title="Add programs";Width=785;Height=740;Topmost=true;
        WindowStartupLocation=WindowStartupLocation.Manual;
        Loaded+=(_,_)=>CenterToDisplay();
        var outer=Ui.Panel(Config,11,true);outer.Padding=new Thickness(25,19,25,19);Content=outer;
        var grid=new Grid();outer.Child=grid;
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(65)});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(60)});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(56)});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(60)});
        var header=new DockPanel();
        header.MouseLeftButtonDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Left)try{DragMove();}catch{}};
        Grid.SetRow(header,0);grid.Children.Add(header);
        var logo=Ui.Logo(59,42);DockPanel.SetDock(logo,Dock.Left);header.Children.Add(logo);
        var closeIcon=IconShapes.Plus(15,Ui.Brush(Ui.White));
        closeIcon.RenderTransformOrigin=new Point(.5,.5);
        closeIcon.RenderTransform=new RotateTransform(45);
        var close=Ui.Button("",()=>Close(),Config,13);
        close.Content=closeIcon;close.Width=40;close.Height=38;close.Padding=new Thickness(0);
        close.ToolTip="Close";
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        var title=new StackPanel{Margin=new Thickness(13,0,0,0)};
        title.Children.Add(Ui.Text("Add programs",23,true));
        title.Children.Add(Ui.Text("Search installed applications and pin them to your dock",12,false,Ui.Brush(Ui.Muted)));
        header.Children.Add(title);
        var searchFrame=new Border{Margin=new Thickness(0,8,0,6),Padding=new Thickness(13,6,13,6),CornerRadius=new CornerRadius(14),
            BorderThickness=new Thickness(1.5),BorderBrush=Ui.WithAlpha(95,Ui.AccentColor),Background=Ui.FieldBg()};
        _search=new TextBox{Height=34,FontSize=15,Background=Brushes.Transparent,Foreground=Ui.Brush(Ui.White),CaretBrush=Ui.Brush(Ui.AccentColor),
            BorderThickness=new Thickness(0),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="Type to search applications",
            SelectionBrush=Ui.WithAlpha(120,Ui.AccentColor)};
        searchFrame.MouseEnter+=(_,_)=>searchFrame.BorderBrush=Ui.WithAlpha(190,Ui.AccentColor);
        searchFrame.MouseLeave+=(_,_)=>searchFrame.BorderBrush=_search.IsKeyboardFocusWithin?Ui.Brush(Ui.AccentColor):Ui.WithAlpha(95,Ui.AccentColor);
        _search.GotKeyboardFocus+=(_,_)=>{searchFrame.BorderBrush=Ui.Brush(Ui.AccentColor);searchFrame.BorderThickness=new Thickness(2);};
        _search.LostKeyboardFocus+=(_,_)=>{searchFrame.BorderBrush=Ui.WithAlpha(95,Ui.AccentColor);searchFrame.BorderThickness=new Thickness(1.5);};
        var searchRow=new DockPanel();searchRow.Children.Add(Ui.Text("⌕   ",23,false,Ui.Brush(Ui.SoftGold)));searchRow.Children.Add(_search);
        searchFrame.Child=searchRow;Grid.SetRow(searchFrame,1);grid.Children.Add(searchFrame);
        var filterRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,7)};
        foreach(var filter in new[]{"All apps","Start menu","Windows apps"})
        {
            var tab=Ui.Button(filter,()=>{_filter=filter;Render();},Config,12,filter=="All apps");
            tab.MinWidth=145;filterRow.Children.Add(tab);
        }
        Grid.SetRow(filterRow,2);grid.Children.Add(filterRow);
        var listPanel=Ui.Panel(Config,9,false);listPanel.Padding=new Thickness(6);listPanel.Effect=null;
        listPanel.Background=Ui.B(28,8,15,28);listPanel.BorderBrush=Ui.B(103,201,178,115);
        var sc=new ScrollViewer{Content=_results,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        listPanel.Child=sc;Grid.SetRow(listPanel,3);grid.Children.Add(listPanel);
        var footer=new DockPanel{Margin=new Thickness(0,11,0,0)};Grid.SetRow(footer,4);grid.Children.Add(footer);
        footer.Children.Add(_count);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        DockPanel.SetDock(actions,Dock.Right);footer.Children.Add(actions);
        actions.Children.Add(Ui.Button("Browse…",Browse,Config));
        actions.Children.Add(Ui.Button("Cancel",()=>{DialogResult=false;},Config));
        _commit=Ui.Button("✓  Add selected",Commit,Config,13,true);_commit.MinWidth=150;
        actions.Children.Add(_commit);
        _searchTimer.Tick+=(_,_)=>{_searchTimer.Stop();Render();};
        _search.TextChanged+=(_,_)=>{_searchTimer.Stop();_searchTimer.Start();};
        Loaded+=async (_,_)=>
        {
            _search.Focus();
            try
            {
                // Show the local Start menu immediately. Store app discovery continues off-thread.
                var shortcuts=await Task.Run(Catalog.EnumerateShortcuts);
                if(_closed)return;
                _found.AddRange(shortcuts);_ready=true;Render();
                _count.Text=$"{_found.Count} shortcuts indexed • loading Windows apps...";
                var windowsApps=await Task.Run(Catalog.EnumerateWindowsApps);
                if(_closed)return;
                _found.AddRange(windowsApps.Where(x=>!_found.Any(i=>i.Path.Equals(x.Path,StringComparison.OrdinalIgnoreCase))));
                Render();
            }
            catch(Exception ex){if(!_closed)_count.Text="Could not scan: "+ex.Message;}
        };
    }
    private void Render()
    {
        _results.Children.Clear();
        var query=_search.Text.Trim();
        var matches=_found.Where(x=>(_filter=="All apps"||(_filter=="Start menu"?x.Source!="Windows apps":x.Source=="Windows apps")) &&
            (query.Length==0||x.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)))
            .GroupBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(70).ToArray();
        foreach(var app in matches)
        {
            var line=new Border{CornerRadius=new CornerRadius(8),Padding=new Thickness(12,9,10,9),Margin=new Thickness(1),
                BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ui.B(53,191,197,210),Background=Ui.B(20,88,102,128)};
            line.MouseEnter+=(_,_)=>line.Background=Ui.B(82,106,108,94);
            line.MouseLeave+=(_,_)=>line.Background=Ui.B(20,88,102,128);
            var row=new DockPanel();line.Child=row;
            var selected=_selected.Contains(app.Path);
            var add=Ui.Button(selected?"✓ Added":"+ Add",()=>
            {
                if(!_selected.Add(app.Path))_selected.Remove(app.Path);
                Render();
            },Config,11,selected);
            add.Width=95;add.Height=37;DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);
            var src=Ui.PathIcon(app.Path);
            FrameworkElement icon=src!=null?new WpfImage{Source=src,Width=38,Height=38,Stretch=Stretch.Uniform,Margin=new Thickness(3,0,13,0)}:
                new Border{Width=38,Height=38,Margin=new Thickness(3,0,13,0),Background=Ui.B(65,64,78,100),
                    CornerRadius=new CornerRadius(8),Child=Ui.Text("▦",23,false,Ui.Brush(Ui.SoftGold))};
            DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
            var texts=new StackPanel();row.Children.Add(texts);
            texts.Children.Add(Ui.Text(app.Name,13.5,true));
            texts.Children.Add(Ui.Text(app.Source+" · "+app.Path,10,false,Ui.Brush(Ui.Muted)));
            _results.Children.Add(line);
        }
        if(matches.Length==0)_results.Children.Add(Ui.Text(_ready?"No matching apps. Try another name or Browse…":"Reading installed applications...",14,false,Ui.Brush(Ui.Muted)));
        _count.Text=$"{_selected.Count} selected    ·    {_found.Count} indexed apps";
        _commit.IsEnabled=_selected.Count>0;
    }
    private void Browse()
    {
        using var picker=new Forms.OpenFileDialog
        {
            Filter="Programs and shortcuts|*.exe;*.lnk;*.url;*.bat;*.cmd|All files|*.*",
            Multiselect=true,Title="Add a program not shown in the Start menu"
        };
        if(picker.ShowDialog()!=Forms.DialogResult.OK)return;
        foreach(var path in picker.FileNames)
        {
            _found.Add(new CatalogApp(Path.GetFileNameWithoutExtension(path),path,"Browse"));
            _selected.Add(path);
        }
        Render();
    }
    private void Commit()
    {
        SelectedApps.AddRange(_found.Where(x=>_selected.Contains(x.Path)).DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase));
        if(SelectedApps.Count==0)return;
        DialogResult=true;
    }
    protected override void OnClosed(EventArgs e){_closed=true;_searchTimer.Stop();base.OnClosed(e);}
}
