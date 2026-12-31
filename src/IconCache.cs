using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using FILETIME=System.Runtime.InteropServices.ComTypes.FILETIME;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HamirDock;

// Always resolve the underlying icon of a .lnk, not the overlaid shortcut icon.
// This also preserves app-defined icons stored in DLL/EXE resources.
internal static class IconCache
{
    private const uint SHGFI_ICON=0x100;
    private const uint SHGFI_LARGEICON=0;
    private const uint SHGFI_PIDL=0x8;
    private static readonly Dictionary<string,ImageSource?> Cache=new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync=new();

    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string szTypeName;
    }
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    private struct FindData
    {
        public uint dwFileAttributes;
        public FILETIME ftCreationTime,ftLastAccessTime,ftLastWriteTime;
        public uint nFileSizeHigh,nFileSizeLow,dwReserved0,dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] public string cAlternateFileName;
    }

    [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder file,int max,out FindData data,uint flags);
        void GetIDList(out IntPtr pidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string text);
        void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string text);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder text,int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string text);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int cmd);
        void SetShowCmd(int cmd);
        void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder iconPath,int max,out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,uint reserved);
        void Resolve(IntPtr hwnd,uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string path,uint attribs,ref SHFILEINFO info,uint cb,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern uint PrivateExtractIcons(string file,int index,int cx,int cy,out IntPtr icon,out uint iconId,uint count,uint flags);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attribs,ref SHFILEINFO info,uint cb,uint flags);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] private static extern int SHParseDisplayName(string name,IntPtr bindingContext,out IntPtr pidl,uint attrs,out uint attributes);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)] private static extern uint ExtractIconEx(string file,int index,out IntPtr large,out IntPtr small,uint count);
    [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr pointer);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);

    internal static ImageSource? Get(string path)
    {
        if(string.IsNullOrWhiteSpace(path))return null;
        lock(Sync){if(Cache.TryGetValue(path,out var hit))return hit;}
        var image=ReadIcon(path);
        lock(Sync){if(Cache.Count>350)Cache.Clear();Cache[path]=image;}
        return image;
    }
    internal static string? ResolveShortcutTarget(string path)
    {
        object? obj=null;
        try
        {
            obj=new ShellLink();
            ((IPersistFile)obj).Load(path,0);
            var target=new StringBuilder(1024);
            ((IShellLinkW)obj).GetPath(target,target.Capacity,out _,0);
            var value=Environment.ExpandEnvironmentVariables(target.ToString().Trim().Trim('"'));
            return string.IsNullOrWhiteSpace(value)?null:value;
        }
        catch{return null;}
        finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
    }
    private static ImageSource? ReadIcon(string path)
    {
        try
        {
            if(path.StartsWith("shell:AppsFolder\\",StringComparison.OrdinalIgnoreCase))
            {
                // UWP/Store shell namespace items do not have a conventional EXE icon.
                if(SHParseDisplayName(path,IntPtr.Zero,out var pidl,0,out _)==0 && pidl!=IntPtr.Zero)
                {
                    try{return ShellIcon(pidl);}
                    finally{CoTaskMemFree(pidl);}
                }
            }
            if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))
            {
                var image=ShortcutIcon(path);
                if(image!=null)return image;
            }
            if(path.EndsWith(".url",StringComparison.OrdinalIgnoreCase))
            {
                var image=UrlIcon(path);
                if(image!=null)return image;
            }
            if(path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||path.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))
            {
                var big=ExtractLarge(path,0);
                if(big!=null)return big;
            }
            return ShellIcon(path);
        }
        catch{return null;}
    }
    private static ImageSource? UrlIcon(string path)
    {
        try
        {
            var lines=File.ReadAllLines(path);
            string icon=lines.FirstOrDefault(x=>x.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))?.Substring(9).Trim().Trim('"')??"";
            string index=lines.FirstOrDefault(x=>x.StartsWith("IconIndex=",StringComparison.OrdinalIgnoreCase))?.Substring(10).Trim()??"0";
            if(File.Exists(icon))return Extract(icon,int.TryParse(index,out var parsed)?parsed:0);
        }
        catch{}
        return null;
    }
    private static ImageSource? ShortcutIcon(string path)
    {
        object? obj=null;
        try
        {
            obj=new ShellLink();
            ((IPersistFile)obj).Load(path,0);
            var link=(IShellLinkW)obj;
            var location=new StringBuilder(1024);
            link.GetIconLocation(location,location.Capacity,out var index);
            var file=Environment.ExpandEnvironmentVariables(location.ToString().Trim().Trim('"'));
            if(File.Exists(file))
            {
                if(file.EndsWith(".ico",StringComparison.OrdinalIgnoreCase))
                {
                    var ico=FromIcoFile(file);
                    if(ico!=null)return ico;
                }
                var found=ExtractLarge(file,index);
                if(found!=null)return found;
                found=Extract(file,index);
                if(found!=null)return found;
            }
            var target=new StringBuilder(1024);
            link.GetPath(target,target.Capacity,out _,0);
            var targetPath=Environment.ExpandEnvironmentVariables(target.ToString().Trim().Trim('"'));
            if(File.Exists(targetPath))
            {
                var found=ExtractLarge(targetPath,0);
                if(found!=null)return found;
            }
            if(File.Exists(targetPath)||Directory.Exists(targetPath))return ShellIcon(targetPath);
        }
        catch{}
        finally{if(obj!=null && Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
        return null;
    }
    private static ImageSource? FromIcoFile(string file)
    {
        try
        {
            using var icon=new System.Drawing.Icon(file,new System.Drawing.Size(256,256));
            return FromHicon(icon.Handle);
        }
        catch{return null;}
    }
    private static ImageSource? ExtractLarge(string file,int index)
    {
        foreach(var size in new[]{256,128,64,48})
        {
            try
            {
                if(PrivateExtractIcons(file,index,size,size,out var icon,out _,1,0)==0||icon==IntPtr.Zero)continue;
                try{return FromHicon(icon);}
                finally{DestroyIcon(icon);}
            }
            catch{}
        }
        return null;
    }
    private static ImageSource? Extract(string file,int index)
    {
        IntPtr large=IntPtr.Zero,small=IntPtr.Zero;
        try
        {
            var count=ExtractIconEx(file,index,out large,out small,1);
            if(count==0)return null;
            return FromHicon(large!=IntPtr.Zero?large:small);
        }
        finally
        {
            if(large!=IntPtr.Zero)DestroyIcon(large);
            if(small!=IntPtr.Zero)DestroyIcon(small);
        }
    }
    private static ImageSource? ShellIcon(string path)
    {
        var info=new SHFILEINFO();
        if(SHGetFileInfo(path,0,ref info,(uint)Marshal.SizeOf<SHFILEINFO>(),SHGFI_ICON|SHGFI_LARGEICON)==IntPtr.Zero)return null;
        try{return FromHicon(info.hIcon);}
        finally{if(info.hIcon!=IntPtr.Zero)DestroyIcon(info.hIcon);}
    }
    private static ImageSource? ShellIcon(IntPtr pidl)
    {
        var info=new SHFILEINFO();
        if(SHGetFileInfo(pidl,0,ref info,(uint)Marshal.SizeOf<SHFILEINFO>(),SHGFI_ICON|SHGFI_LARGEICON|SHGFI_PIDL)==IntPtr.Zero)return null;
        try{return FromHicon(info.hIcon);}
        finally{if(info.hIcon!=IntPtr.Zero)DestroyIcon(info.hIcon);}
    }
    private static ImageSource? FromHicon(IntPtr icon)
    {
        if(icon==IntPtr.Zero)return null;
        var img=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        img.Freeze();
        return img;
    }
}
