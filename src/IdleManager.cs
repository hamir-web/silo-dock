using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace HamirDock;

internal sealed class IdleProcessInfo
{
    public int Pid { get; set; }
    public long StartFileTime { get; set; }
    public string Name { get; set; } = "";
}
internal sealed class IdleItemState
{
    public string ItemId { get; set; } = "";
    public string Target { get; set; } = "";
    public long Window { get; set; }
    public List<IdleProcessInfo> Processes { get; set; } = new();
}

// "Idle" = suspend every thread of the application's process tree (CPU goes to 0)
// and empty its working set (pages move to the pagefile, RAM is released).
internal static class IdleManager
{
    private const uint PROCESS_SUSPEND_RESUME=0x0800,PROCESS_SET_QUOTA=0x0100,PROCESS_QUERY_INFORMATION=0x0400,PROCESS_QUERY_LIMITED_INFORMATION=0x1000;
    private const uint TH32CS_SNAPPROCESS=0x2;
    private const int SW_SHOW=5,SW_RESTORE=9;
    private static readonly IntPtr InvalidHandle=new(-1);
    private static readonly Dictionary<string,IdleItemState> States=new();
    private static readonly string StatePath=Path.Combine(ConfigStore.DirectoryPath,"idle-state.json");
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=true};

    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr process);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool Process32FirstW(IntPtr snapshot,ref PROCESSENTRY32 entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern bool Process32NextW(IntPtr snapshot,ref PROCESSENTRY32 entry);
    private delegate bool EnumWindowsProc(IntPtr hwnd,IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback,IntPtr param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hwnd,StringBuilder text,int max);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd,int cmd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hwnd,bool altTab);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct PROCESSENTRY32
    {
        public uint dwSize,cntUsage,th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID,cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string szExeFile;
    }

    internal static void Load()
    {
        try
        {
            if(!File.Exists(StatePath))return;
            var saved=JsonSerializer.Deserialize<List<IdleItemState>>(File.ReadAllText(StatePath))??new();
            foreach(var state in saved)
            {
                if(string.IsNullOrEmpty(state.ItemId))continue;
                state.Processes=state.Processes.Where(IsSameProcess).ToList();
                if(state.Processes.Count==0)continue;
                States[state.ItemId]=state;
            }
        }
        catch{}
    }
    internal static bool IsIdle(DockItem item)=>item.Kind=="App"&&States.ContainsKey(item.Id);
    internal static bool IsRunning(DockItem item)
    {
        if(item.Kind!="App")return false;
        var roots=RootProcesses(ResolveTarget(item.Path));
        var running=roots.Count>0;
        foreach(var p in roots)p.Dispose();
        return running;
    }
    internal static bool TrySendToIdle(DockItem item,out string error)
    {
        error="";
        var target=ResolveTarget(item.Path);
        if(target==null){error="This dock item is not an executable application.";return false;}
        var roots=RootProcesses(target);
        if(roots.Count==0){error="The application is not running.";return false;}
        var rootPids=roots.Select(p=>p.Id).ToList();
        foreach(var p in roots)p.Dispose();
        var parents=ParentMap();
        var pids=new List<int>();
        foreach(var root in rootPids) CollectTree(root,parents,pids);
        long window=0;
        foreach(var pid in rootPids){window=FindMainWindow(pid);if(window!=0)break;}
        var suspended=new List<IdleProcessInfo>();
        int failed=0;
        foreach(var pid in pids)
        {
            try
            {
                using var process=Process.GetProcessById(pid);
                long started=process.StartTime.ToFileTime();
                var handle=OpenProcess(PROCESS_SUSPEND_RESUME|PROCESS_SET_QUOTA|PROCESS_QUERY_INFORMATION|PROCESS_QUERY_LIMITED_INFORMATION,false,pid);
                if(handle==IntPtr.Zero)handle=OpenProcess(PROCESS_SUSPEND_RESUME,false,pid);
                if(handle==IntPtr.Zero){failed++;continue;}
                try
                {
                    if(NtSuspendProcess(handle)!=0){failed++;continue;}
                    EmptyWorkingSet(handle);
                    suspended.Add(new IdleProcessInfo{Pid=pid,StartFileTime=started,Name=process.ProcessName});
                }
                finally{CloseHandle(handle);}
            }
            catch{failed++;}
        }
        if(suspended.Count==0)
        {
            error=failed>0?"Could not suspend the application. If it runs as administrator, run Silo as administrator too.":"The application is not running.";
            return false;
        }
        States[item.Id]=new IdleItemState{ItemId=item.Id,Target=target,Window=window,Processes=suspended};
        Save();
        return true;
    }
    internal static bool TryActivate(DockItem item,out string error)
    {
        error="";
        if(!States.TryGetValue(item.Id,out var state))return false;
        int resumed=0,failed=0;
        foreach(var info in state.Processes.AsEnumerable().Reverse())
        {
            try
            {
                using var process=Process.GetProcessById(info.Pid);
                if(process.StartTime.ToFileTime()!=info.StartFileTime)continue;
                var handle=OpenProcess(PROCESS_SUSPEND_RESUME,false,info.Pid);
                if(handle==IntPtr.Zero){failed++;continue;}
                try{if(NtResumeProcess(handle)==0)resumed++;else failed++;}finally{CloseHandle(handle);}
            }
            catch{}
        }
        States.Remove(item.Id);
        Save();
        if(resumed==0)
        {
            error=failed>0?"The application could not be resumed. If it runs as administrator, run Silo as administrator too.":"";
            return false;
        }
        long window=state.Window;
        if(window==0||!IsWindow(new IntPtr(window)))
        {
            window=0;
            foreach(var info in state.Processes){window=FindMainWindow(info.Pid);if(window!=0)break;}
        }
        RestoreWindow(new IntPtr(window));
        return true;
    }
    internal static void ResumeAll()
    {
        foreach(var itemId in States.Keys.ToList())
        {
            var state=States[itemId];
            foreach(var info in state.Processes.AsEnumerable().Reverse())
            {
                try
                {
                    using var process=Process.GetProcessById(info.Pid);
                    if(process.StartTime.ToFileTime()!=info.StartFileTime)continue;
                    var handle=OpenProcess(PROCESS_SUSPEND_RESUME,false,info.Pid);
                    if(handle==IntPtr.Zero)continue;
                    try{NtResumeProcess(handle);}finally{CloseHandle(handle);}
                }
                catch{}
            }
        }
        States.Clear();
        Save();
    }
    private static bool IsSameProcess(IdleProcessInfo info)
    {
        try
        {
            using var process=Process.GetProcessById(info.Pid);
            return process.StartTime.ToFileTime()==info.StartFileTime;
        }
        catch{return false;}
    }
    private static string? ResolveTarget(string path)
    {
        if(string.IsNullOrWhiteSpace(path))return null;
        if(path.StartsWith("shell:AppsFolder\\",StringComparison.OrdinalIgnoreCase))return null;
        var target=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if(target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))target=IconCache.ResolveShortcutTarget(target)??"";
        return target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(target)?target:null;
    }
    private static List<Process> RootProcesses(string? target)
    {
        var result=new List<Process>();
        if(target==null)return result;
        var name=Path.GetFileNameWithoutExtension(target);
        foreach(var process in Process.GetProcessesByName(name))
        {
            bool match=false;
            try
            {
                var file=process.MainModule?.FileName;
                match=string.IsNullOrEmpty(file)||string.Equals(Path.GetFullPath(file),Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase);
            }
            catch{match=true;}
            if(match)result.Add(process);else process.Dispose();
        }
        return result;
    }
    private static Dictionary<int,int> ParentMap()
    {
        var map=new Dictionary<int,int>();
        var snapshot=CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS,0);
        if(snapshot==IntPtr.Zero||snapshot==InvalidHandle)return map;
        try
        {
            var entry=new PROCESSENTRY32{dwSize=(uint)Marshal.SizeOf<PROCESSENTRY32>(),szExeFile=""};
            if(Process32FirstW(snapshot,ref entry))
            {
                do{map[(int)entry.th32ProcessID]=(int)entry.th32ParentProcessID;}
                while(Process32NextW(snapshot,ref entry));
            }
        }
        finally{CloseHandle(snapshot);}
        return map;
    }
    private static void CollectTree(int root,Dictionary<int,int> parents,List<int> result)
    {
        if(result.Contains(root))return;
        result.Add(root);
        foreach(var pair in parents)
            if(pair.Value==root && pair.Key!=root)CollectTree(pair.Key,parents,result);
    }
    private static long FindMainWindow(int pid)
    {
        long found=0;
        EnumWindows((hwnd,_)=>
        {
            GetWindowThreadProcessId(hwnd,out var owner);
            if(owner!=(uint)pid||!IsWindowVisible(hwnd)||GetWindow(hwnd,4)!=IntPtr.Zero)return true;
            var title=new StringBuilder(256);
            if(GetWindowTextW(hwnd,title,title.Capacity)<=0)return true;
            found=hwnd.ToInt64();return false;
        },IntPtr.Zero);
        return found;
    }
    private static void RestoreWindow(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero||!IsWindow(hwnd))return;
        ShowWindowAsync(hwnd,IsIconic(hwnd)?SW_RESTORE:SW_SHOW);
        SetForegroundWindow(hwnd);
        SwitchToThisWindow(hwnd,true);
    }
    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigStore.DirectoryPath);
            var temp=StatePath+".tmp";
            File.WriteAllText(temp,JsonSerializer.Serialize(States.Values.ToList(),JsonOptions));
            File.Move(temp,StatePath,true);
        }
        catch{}
    }
}
