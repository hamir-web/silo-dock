using System.Net.Http;
using System.Text.Json;
using System.Windows;

namespace HamirDock;

internal sealed record UpdateInfo(string Version,string ReleaseUrl,string? AssetUrl,string Name);

// Update discovery against the public GitHub releases of the project.
internal static class Updates
{
    private const string Repo="hamir-web/silo-dock";
    private static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(20)};
    private static DateTime _lastCheckUtc=DateTime.MinValue;

    internal static string CurrentVersion =>
        typeof(Updates).Assembly.GetName().Version is { } v
            ? $"{v.Major}.{v.Minor}.{v.Build}"
            : "1.0.0";

    internal static UpdateInfo? Latest {get; private set;}
    internal static bool LastCheckFailed {get; private set;}

    internal static bool IsNewer(UpdateInfo info)
    {
        var remote=Parse(info.Version);
        var local=Parse(CurrentVersion);
        return remote!=null && (local==null || remote>local);
    }

    private static Version? Parse(string text)
    {
        var cleaned=(text??"").Trim().TrimStart('v','V');
        var dash=cleaned.IndexOfAny(new[]{'-','+'});
        if(dash>=0)cleaned=cleaned[..dash];
        return Version.TryParse(cleaned,out var version)?version:null;
    }

    internal static async Task<UpdateInfo?> CheckAsync(bool force=false)
    {
        if(!force&&DateTime.UtcNow-_lastCheckUtc<TimeSpan.FromMinutes(30))return Latest;
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,$"https://api.github.com/repos/{Repo}/releases/latest");
            request.Headers.UserAgent.ParseAdd("Silo/"+CurrentVersion);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response=await Http.SendAsync(request).ConfigureAwait(false);
            if(!response.IsSuccessStatusCode){LastCheckFailed=true;return null;}
            using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            var root=document.RootElement;
            var tag=root.TryGetProperty("tag_name",out var tagElement)?tagElement.GetString():null;
            if(string.IsNullOrWhiteSpace(tag)){LastCheckFailed=true;return null;}
            var version=tag.TrimStart('v','V');
            var html=root.TryGetProperty("html_url",out var htmlElement)?htmlElement.GetString()??"":"";
            string? asset=null;
            if(root.TryGetProperty("assets",out var assets)&&assets.ValueKind==JsonValueKind.Array)
            {
                foreach(var item in assets.EnumerateArray())
                {
                    var name=item.TryGetProperty("name",out var nameElement)?nameElement.GetString():null;
                    var url=item.TryGetProperty("browser_download_url",out var urlElement)?urlElement.GetString():null;
                    if(name!=null&&name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&url!=null){asset=url;break;}
                }
            }
            Latest=new UpdateInfo(version,html,asset,root.TryGetProperty("name",out var nameProperty)?nameProperty.GetString()??"":tag);
            _lastCheckUtc=DateTime.UtcNow;
            LastCheckFailed=false;
            return Latest;
        }
        catch
        {
            LastCheckFailed=true;
            return null;
        }
    }

    internal static async Task<string> DownloadAsync(UpdateInfo info,IProgress<double>? progress=null)
    {
        if(string.IsNullOrWhiteSpace(info.AssetUrl))throw new InvalidOperationException("No installer asset on this release.");
        var target=Path.Combine(Path.GetTempPath(),$"Silo-{info.Version}-Setup.exe");
        using var response=await Http.GetAsync(info.AssetUrl,HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total=response.Content.Headers.ContentLength??0;
        await using var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        await using var file=File.Create(target);
        var buffer=new byte[81920];
        long read=0;
        int count;
        while((count=await stream.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0)
        {
            await file.WriteAsync(buffer.AsMemory(0,count)).ConfigureAwait(false);
            read+=count;
            if(total>0)progress?.Report((double)read/total);
        }
        progress?.Report(1);
        return target;
    }

    internal static void Install(string installerPath)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(installerPath){UseShellExecute=true});
        }
        catch
        {
            MessageBox.Show("Could not start the updater:\n"+installerPath,"Silo",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
}
