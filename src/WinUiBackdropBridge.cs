using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;

namespace HamirDock;

/// <summary>
/// IPC bridge to the WinUI 3 DesktopAcrylicController companion. The WPF overlay
/// remains pixel-transparent; the WinUI HWND owns the system Acrylic material.
/// No fabricated blur or screenshot-based compositing.
/// </summary>
internal sealed class WinUiBackdropBridge : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out NativeRect r);
    [DllImport("user32.dll", SetLastError=true)] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    private const uint SWP_NOACTIVATE=0x0010, SWP_NOMOVE=0x0002, SWP_NOSIZE=0x0001;
    private readonly Window _foreground;
    private readonly IntPtr _foregroundHwnd;
    private Process? _process;
    private IntPtr _hostHwnd;
    private bool _disposed;
    private string _lastCommand = "";
    private readonly object _writeLock = new();
    private static readonly string LogPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HamirWeb","HamirDock","winui-bridge.log");

    internal WinUiBackdropBridge(Window foreground, IntPtr foregroundHwnd)
    {
        _foreground=foreground;_foregroundHwnd=foregroundHwnd;
        var exe=Path.Combine(AppContext.BaseDirectory,"HamirDock.GlassHost.exe");
        if(!File.Exists(exe)) { Log("Missing WinUI host: "+exe); return; }
        try
        {
            _process=new Process { StartInfo=new ProcessStartInfo(exe) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                RedirectStandardOutput=true, RedirectStandardError=true,
                WorkingDirectory=AppContext.BaseDirectory } };
            _process.Start();
            _=Task.Run(async () => {
                try {
                    string? line;
                    while ((line=await _process.StandardOutput.ReadLineAsync()) != null) {
                        if(line.StartsWith("READY|",StringComparison.Ordinal) && long.TryParse(line.Substring(6),out var handle)) {
                            _hostHwnd=new IntPtr(handle);
                            await _foreground.Dispatcher.InvokeAsync(() => Sync(_foreground is DockWindow,
                                ((GlassWindow)_foreground).Config.Edge,((GlassWindow)_foreground).Config.MonitorDevice));
                        } else Log("Host: "+line);
                    }
                } catch(Exception ex) { Log("Host output: "+ex.Message); }
            });
            _=Task.Run(async () => {
                try { string error=await _process.StandardError.ReadToEndAsync(); if(error.Length>0) Log("Host stderr: "+error); }
                catch(Exception ex) { Log("stderr: "+ex.Message); }
            });
        } catch(Exception ex) { Log("Launch failed: "+ex); }
    }
    private static void Log(string msg) { try { Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);File.AppendAllText(LogPath,DateTime.UtcNow.ToString("O")+" "+msg+Environment.NewLine); }catch{} }
    private void Send(string command)
    {
        if(_disposed || _process==null || _process.HasExited) return;
        lock(_writeLock) { try { _process.StandardInput.WriteLine(command);_process.StandardInput.Flush(); } catch(Exception ex) {Log("IPC: "+ex.Message);} }
    }
    internal void Sync(bool isDock,string edge,string? monitorDevice)
    {
        if(_disposed || _hostHwnd==IntPtr.Zero)return;
        if(!_foreground.IsVisible || _foreground.WindowState==WindowState.Minimized || !GetWindowRect(_foregroundHwnd,out var rect)) {Hide();return;}
        int x=rect.Left,y=rect.Top,w=Math.Max(1,rect.Right-rect.Left),h=Math.Max(1,rect.Bottom-rect.Top);
        // Use identical physical pixel coordinates; no offsetting or stretching past the screen edge.
        string cmd=$"SHOW|{x}|{y}|{w}|{h}|{_foregroundHwnd.ToInt64()}";
        if(cmd!=_lastCommand) {Send(cmd);_lastCommand=cmd;}
        // Keep the transparent WPF controls above the WinUI acrylic surface.
        SetWindowPos(_foregroundHwnd,_hostHwnd,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE);
    }
    internal void Hide(){Send("HIDE");_lastCommand="";}
    public void Dispose(){if(_disposed)return;Hide();Send("QUIT");_disposed=true;try{if(_process!=null&&!_process.HasExited&&!_process.WaitForExit(1200))_process.Kill();}catch{} _process?.Dispose();}
}
