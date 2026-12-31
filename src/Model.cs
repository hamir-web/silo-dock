using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace HamirDock;

public sealed class DockTheme
{
    public string Name = "";
    public string Accent = "";
    public string Background = "#2E2E2E";
    public string Mode = "Dark";
    public int? GlassOpacity;
    public int? BlurStrength;
}
public sealed class DockItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    // App, Group, Section. Only Apps may be children of Groups.
    public string Kind { get; set; } = "App";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    // Locked icons stay put: no dragging, grouping or removal.
    public bool Locked { get; set; }
    public string IconPath { get; set; } = "";
    public List<DockItem> Children { get; set; } = new();
}
public sealed class LegacyAppEntry
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
}
public sealed class DockConfig
{
    public string Edge { get; set; } = "Right";
    public string Theme { get; set; } = "Silo";
    public bool AlwaysVisible { get; set; }
    public int DockWidth { get; set; } = 85;
    public int IconSize { get; set; } = 40;
    public int GlassOpacity { get; set; } = 88;
    public int BlurStrength { get; set; } = 24;
    public int CornerRadius { get; set; } = 8;
    public string BorderColor { get; set; } = "#FF9A00";
    public string BackgroundColor { get; set; } = "#12151C";
    public string Mode { get; set; } = "Dark";
    public static readonly DockTheme[] Presets =
    {
        new(){Name="Silo",Accent="#FF9A00",Background="#12151C"},
        new(){Name="HamirWeb Gold",Accent="#F3B817",Background="#2E2E2E"},
        new(){Name="Midnight",Accent="#7EC7FF",Background="#2E2E2E"},
        new(){Name="Emerald",Accent="#6EE7B7",Background="#2E2E2E"},
        new(){Name="Violet",Accent="#C084FC",Background="#2E2E2E"},
        new(){Name="Sunset",Accent="#FF8A5B",Background="#2E2E2E"},
        new(){Name="Winter",Accent="#E63946",Background="#1B2A38",GlassOpacity=55,BlurStrength=28}
    };
    public static DockTheme? Preset(string name)=>Presets.FirstOrDefault(p=>p.Name==name);
    // Ask / Always / Never — what to do with a desktop icon when its app joins the dock.
    public string DesktopRemove { get; set; } = "Ask";
    // Native = original app/Windows icons, Silo = tinted Silo-style icons.
    public string IconStyle { get; set; } = "Native";
    // Column one (even indexes) is the built-in palette, column two (odd indexes)
    // is the user's own saved colours and starts white.
    public List<string> Swatches { get; set; } = DefaultSwatches();
    public static List<string> DefaultSwatches()=>new(){
        "#F3B817","#FFFFFF","#7EC7FF","#FFFFFF","#6EE7B7",
        "#FFFFFF","#C084FC","#FFFFFF","#FF8A5B","#FFFFFF"};
    public int BorderThickness { get; set; } = 1;
    public double DividerThickness { get; set; } = 1;
    public int ShadowX { get; set; } = 0;
    public int ShadowY { get; set; } = 6;
    public int ShadowIntensity { get; set; } = 35;
    public int ShadowBlur { get; set; } = 18;
    public int ShadowSpread { get; set; } = 0;
    public int HideDelayMs { get; set; } = 650;
    public int AnimationSpeed { get; set; } = 36;
    public string AnimationStyle { get; set; } = "Slide";
    public bool AutoUpdate { get; set; } = true;
    public string MonitorDevice { get; set; } = "";
    public bool FollowActiveMonitor { get; set; }
    public List<DockItem> Items { get; set; } = new();
    // One-time migration from v0.2 (uses Apps, not Items).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LegacyAppEntry>? Apps { get; set; }
    public DockConfig Clone() => JsonSerializer.Deserialize<DockConfig>(JsonSerializer.Serialize(this)) ?? new DockConfig();
    public void ApplyFrom(DockConfig value)
    {
        Edge=value.Edge; Theme=value.Theme; AlwaysVisible=value.AlwaysVisible;
        DockWidth=value.DockWidth; IconSize=value.IconSize; GlassOpacity=value.GlassOpacity;
        BlurStrength=value.BlurStrength; CornerRadius=value.CornerRadius;
        BorderColor=value.BorderColor; BorderThickness=value.BorderThickness; DividerThickness=value.DividerThickness;
        BackgroundColor=value.BackgroundColor; Mode=value.Mode; DesktopRemove=value.DesktopRemove; IconStyle=value.IconStyle; Swatches=value.Swatches.ToList();
        ShadowX=value.ShadowX; ShadowY=value.ShadowY; ShadowIntensity=value.ShadowIntensity;
        ShadowBlur=value.ShadowBlur; ShadowSpread=value.ShadowSpread;
        HideDelayMs=value.HideDelayMs; AnimationSpeed=value.AnimationSpeed; AnimationStyle=value.AnimationStyle; AutoUpdate=value.AutoUpdate;
        MonitorDevice=value.MonitorDevice; FollowActiveMonitor=value.FollowActiveMonitor;
        Items=value.Items.Select(x=>x).ToList(); Apps=null;
    }
}
internal static class ConfigStore
{
    internal static readonly string DirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"HamirWeb","Silo");
    internal static readonly string ConfigPath=Path.Combine(DirectoryPath,"config.json");
    private static readonly string LegacyDirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"HamirWeb","HamirDock");
    private static readonly JsonSerializerOptions Options=new() {WriteIndented=true};
    private static bool migratedBackground;
    internal static DockConfig Load()
    {
        migratedBackground=false;
        var cfg=new DockConfig();
        if(!File.Exists(ConfigPath))
        {
            try
            {
                var legacy=Path.Combine(LegacyDirectoryPath,"config.json");
                if(File.Exists(legacy)){Directory.CreateDirectory(DirectoryPath);File.Copy(legacy,ConfigPath);}
            }
            catch{}
        }
        if (!File.Exists(ConfigPath)) return cfg;
        try
        {
            cfg=JsonSerializer.Deserialize<DockConfig>(File.ReadAllText(ConfigPath)) ?? cfg;
            cfg.Items ??= new();
            if(cfg.Items.Count==0 && cfg.Apps?.Count>0)
            {
                try{File.Copy(ConfigPath,ConfigPath+".v0.2-backup",overwrite:false);}catch{}
                cfg.Items=cfg.Apps.Where(a=>!string.IsNullOrWhiteSpace(a.Path))
                    .Select(a=>new DockItem{Kind="App",Name=a.Name,Path=a.Path}).ToList();
            }
            cfg.Apps=null;
            cfg.Edge=cfg.Edge=="Left"?"Left":"Right";
            var validTheme=DockConfig.Preset(cfg.Theme)!=null||cfg.Theme=="Windows"||cfg.Theme=="Custom";
            cfg.Theme=validTheme?cfg.Theme:"Silo";
            cfg.IconSize=Math.Clamp(cfg.IconSize,28,96);
            cfg.DockWidth=Math.Clamp(cfg.DockWidth,72,180);
            cfg.GlassOpacity=Math.Clamp(cfg.GlassOpacity,0,100);
            cfg.BlurStrength=Math.Clamp(cfg.BlurStrength,0,40);
            cfg.CornerRadius=Math.Clamp(cfg.CornerRadius,5,10);
            cfg.BorderThickness=Math.Clamp(cfg.BorderThickness,0,8);
            cfg.DividerThickness=Math.Round(Math.Clamp(cfg.DividerThickness,0.5,5),1);
            cfg.ShadowX=Math.Clamp(cfg.ShadowX,-40,40);
            cfg.ShadowY=Math.Clamp(cfg.ShadowY,-40,40);
            cfg.ShadowIntensity=Math.Clamp(cfg.ShadowIntensity,0,100);
            cfg.ShadowBlur=Math.Clamp(cfg.ShadowBlur,0,80);
            cfg.ShadowSpread=Math.Clamp(cfg.ShadowSpread,0,40);
            if(string.IsNullOrWhiteSpace(cfg.BorderColor)||!Ui.TryColor(cfg.BorderColor,out _))cfg.BorderColor="#F3B817";
            if(string.IsNullOrWhiteSpace(cfg.BackgroundColor)||!Ui.TryColor(cfg.BackgroundColor,out _))cfg.BackgroundColor="#2E2E2E";
            // One-time move of the old HamirWeb Gold default tint to the new #2E2E2E default.
            if(cfg.Theme=="HamirWeb Gold"&&string.Equals(cfg.BackgroundColor,"#0B1421",StringComparison.OrdinalIgnoreCase)){cfg.BackgroundColor="#2E2E2E";migratedBackground=true;}
            if(cfg.Mode is not ("Dark" or "Light" or "System"))cfg.Mode="Dark";
            if(cfg.DesktopRemove is not ("Ask" or "Always" or "Never"))cfg.DesktopRemove="Ask";
            if(cfg.IconStyle is not ("Native" or "Silo"))cfg.IconStyle="Native";
            foreach(var entry in cfg.Items)Normalize(entry);
            cfg.Swatches??=new();
            var defaults=DockConfig.DefaultSwatches();
            while(cfg.Swatches.Count<10)cfg.Swatches.Add("");
            if(cfg.Swatches.Count>10)cfg.Swatches.RemoveRange(10,cfg.Swatches.Count-10);
            for(int i=0;i<cfg.Swatches.Count;i++)
                if(!Ui.TryColor(cfg.Swatches[i],out _))cfg.Swatches[i]=defaults[i];
            var legacy=new[]{"#F3B817","#FFD867","#7EC7FF","#6EE7B7","#C084FC","#FF8A5B","#0B1421","#1F2937","#E5E7EB","#DB2777"};
            if(cfg.Swatches.SequenceEqual(legacy,StringComparer.OrdinalIgnoreCase))cfg.Swatches=DockConfig.DefaultSwatches();
            cfg.HideDelayMs=Math.Clamp(cfg.HideDelayMs,200,2500);
            cfg.AnimationSpeed=Math.Clamp(cfg.AnimationSpeed,15,75);
            if(cfg.AnimationStyle is not ("Slide" or "Fade" or "Both"))cfg.AnimationStyle="Slide";
            foreach(var item in cfg.Items) Normalize(item);
        }
        catch(Exception ex)
        {
            try{File.Copy(ConfigPath,ConfigPath+".unreadable-"+DateTime.Now.ToString("yyyyMMddHHmmss"),true);}catch{}
            System.Windows.MessageBox.Show("Cannot read previous configuration; a backup was kept.\n"+ex.Message,"Silo",System.Windows.MessageBoxButton.OK,System.Windows.MessageBoxImage.Warning);
            cfg=new DockConfig();
        }
        if(migratedBackground){try{Save(cfg);}catch{}}
        return cfg;
    }
    private static void Normalize(DockItem item)
    {
        if(string.IsNullOrEmpty(item.Id))item.Id=Guid.NewGuid().ToString("N");
        if(item.Kind is not("App" or "Group" or "Section"))item.Kind="App";
        item.Children ??= new();
        if(item.Kind!="Group")item.Children.Clear();
        foreach(var child in item.Children) {child.Kind="App";Normalize(child);}
    }
    internal static void Save(DockConfig cfg)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temp=ConfigPath+".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(cfg,Options));
        File.Move(temp,ConfigPath,true);
    }
}
internal static class Startup
{
    private const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool Enabled()
    {
        try{using var k=Registry.CurrentUser.OpenSubKey(Key);return k?.GetValue("Silo") is string;}catch{return false;}
    }
    internal static void Set(bool enabled)
    {
        using var k=Registry.CurrentUser.CreateSubKey(Key,true);
        k.DeleteValue("HamirDock",false);
        if(!enabled)k.DeleteValue("Silo",false);
        else k.SetValue("Silo","\""+(Environment.ProcessPath??throw new InvalidOperationException("EXE path is unknown"))+"\" --background");
    }
}
