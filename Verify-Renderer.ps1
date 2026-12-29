# Read-only renderer verification for HamirDock 0.4.0. PowerShell 5.1 compatible.
$ErrorActionPreference = 'Stop'
$processes = @(Get-Process HamirDock -ErrorAction SilentlyContinue)
if ($processes.Count -eq 0) { throw 'HamirDock is not running. Start the installed program before running this check.' }
$source = @'
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
public sealed class HdWindowState {
    public string Name;
    public long Handle;
    public bool Layered;
    public bool Visible;
    public int Backdrop;
    public int HResult;
}
public static class HdWindowProbe {
    private delegate bool EnumCallback(IntPtr hwnd, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, IntPtr param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int data, int bytes);
    public static List<HdWindowState> Check(uint pid) {
        var rows = new List<HdWindowState>();
        EnumWindows((hwnd, param) => {
            uint current;
            GetWindowThreadProcessId(hwnd, out current);
            if (current != pid) return true;
            var title = new StringBuilder(240);
            GetWindowText(hwnd, title, title.Capacity);
            var name = title.ToString();
            if (name != "HamirDock Acrylic backdrop" && !name.StartsWith("HamirDock")) return true;
            var style = GetWindowLongPtr(hwnd, -20).ToInt64();
            int backdrop = -1;
            int hr = DwmGetWindowAttribute(hwnd, 38, out backdrop, 4);
            rows.Add(new HdWindowState { Name=name, Handle=hwnd.ToInt64(), Layered=(style & 0x80000) != 0,
                Visible=IsWindowVisible(hwnd), Backdrop=backdrop, HResult=hr });
            return true;
        }, IntPtr.Zero);
        return rows;
    }
}
'@
Add-Type -TypeDefinition $source -ErrorAction Stop
foreach ($p in $processes) {
    Write-Host "HamirDock PID=$($p.Id) version=$((Get-Item $p.Path).VersionInfo.ProductVersion)" -ForegroundColor Cyan
    $rows = [HdWindowProbe]::Check([uint32]$p.Id)
    $rows | Format-Table Name, Layered, Visible, Backdrop, HResult -AutoSize
    $hostRow = $rows | Where-Object { $_.Name -eq 'HamirDock Acrylic backdrop' -and $_.Visible } | Select-Object -First 1
    $uiRow = $rows | Where-Object { $_.Name -eq 'HamirDock' -and $_.Visible } | Select-Object -First 1
    if ($hostRow -and $uiRow -and !$hostRow.Layered -and $uiRow.Layered -and $hostRow.Backdrop -eq 3) {
        Write-Host 'STRUCTURE: PASS (native non-layered Acrylic HWND + transparent layered WPF overlay)' -ForegroundColor Green
    } else {
        Write-Host 'STRUCTURE: NEEDS REVIEW (copy all rows above; a DWM success is not a visual blur test)' -ForegroundColor Yellow
    }
}
$log = Join-Path $env:LOCALAPPDATA 'HamirWeb\HamirDock\acrylic-debug.log'
if (Test-Path $log) { Write-Host 'Recent native host log:'; Get-Content $log -Tail 8 }
