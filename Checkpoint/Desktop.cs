using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
namespace Checkpoint;

// Position uses WINDOWPLACEMENT workspace coordinates, so the usable area
// starts at the monitor origin even when its taskbar is at the top or left.
public record DisplayArea(string Name,int X,int Y,int Width,int Height);

public static partial class Desktop
{
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct MonitorInfo {
        public int Size;
        public Rect Screen,Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Device;
    }
    delegate bool MonitorCallback(nint monitor,nint context,nint rect,nint data);
    [DllImport("user32")] static extern bool EnumDisplayMonitors(nint context,nint clip,MonitorCallback callback,nint data);
    [DllImport("user32")] static extern nint MonitorFromWindow(nint handle,int flags);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(nint monitor,ref MonitorInfo info);
    static DisplayArea? ReadDisplay(nint handle){
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        if(handle==0 || !GetMonitorInfoW(handle,ref info))return null;
        return new(info.Device,info.Screen.Left,info.Screen.Top,
            info.Work.Right-info.Work.Left,info.Work.Bottom-info.Work.Top);
    }
    public static List<DisplayArea> Displays(){
        var screens=new List<DisplayArea>();
        EnumDisplayMonitors(0,0,(monitor,_,_,_)=>{
            if(ReadDisplay(monitor) is {Width:>0,Height:>0} screen)screens.Add(screen);
            return true;
        },0);
        return screens;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Placement { public int Length,Flags,Show,MinX,MinY,MaxX,MaxY,X,Y,R,B; }
    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public int Size,Load; public ulong Total,Free,Page,PageFree,Virtual,VirtualFree,Extra; }
    delegate bool Callback(nint handle,nint state);
    [DllImport("user32")] static extern bool EnumWindows(Callback callback,nint state);
    [DllImport("user32")] static extern int GetWindowThreadProcessId(nint h,out int pid);
    [DllImport("user32")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] static extern bool IsWindowEnabled(nint h);
    [DllImport("user32")] static extern nint GetWindow(nint h,int kind);
    [DllImport("user32")] static extern int GetWindowLongW(nint h,int index);
    [DllImport("user32")] static extern int GetWindowTextLengthW(nint h);
    [DllImport("user32")] static extern int GetClassNameW(nint h,[Out] StringBuilder name,int size);
    [DllImport("user32")] static extern bool GetWindowPlacement(nint h,ref Placement p);
    [DllImport("user32")] static extern bool SetWindowPlacement(nint h,ref Placement p);
    [DllImport("user32")] static extern bool PostMessageW(nint h,uint msg,nint w,nint l);
    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] static extern bool ShowWindowAsync(nint h,int state);
    [DllImport("user32")] static extern bool IsIconic(nint h);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern nint FindWindowEx(nint parent,nint after,string cls,string? title);
    [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetApplicationUserModelId(nint process,ref uint length,StringBuilder value);
    [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Memory m);
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h,int key,out int value,int size);

    static long lastIdle,lastTotal;
    public static (int cpu,int memory,ulong free,ulong total) Usage()
    {
        var m=new Memory{Size=Marshal.SizeOf<Memory>()};
        GlobalMemoryStatusEx(ref m);
        GetSystemTimes(out var idle,out var kernel,out var user);
        var total=kernel+user;
        int cpu=lastTotal==0?0:(int)Math.Clamp(100-100*(idle-lastIdle)/Math.Max(1,total-lastTotal),0,100);
        lastIdle=idle; lastTotal=total;
        return (cpu,m.Load,m.Free,m.Total);
    }
    public static void Focus(nint h)
    {
        if(IsIconic(h)) ShowWindowAsync(h,9);
        SetForegroundWindow(h);
    }
    static string Class(nint h)
    {
        var name=new StringBuilder(256);
        GetClassNameW(h,name,256);
        return name.ToString();
    }
    static List<(nint Handle,int Pid,bool Visible)> Windows()
    {
        List<(nint,int,bool)> result=[];
        EnumWindows((h,_)=>{
            if(GetWindow(h,4)!=0 || (GetWindowLongW(h,-20)&0x80)!=0 || GetWindowTextLengthW(h)==0) return true;
            GetWindowThreadProcessId(h,out int pid);
            if(pid==Environment.ProcessId || pid==0) return true;
            bool visible=IsWindowVisible(h);
            if(visible && DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0) return true;
            result.Add((h,pid,visible));
            return true;
        },0);
        return result;
    }
    static WindowRef Capture(nint h,Process p)
    {
        var b=new Placement{ Length=Marshal.SizeOf<Placement>() };
        Position? bounds=GetWindowPlacement(h,ref b)?new(b.X,b.Y,b.R-b.X,b.B-b.Y,b.Show,
            ReadDisplay(MonitorFromWindow(h,2))):null;
        return new(h.ToInt64(),p.Id,p.StartTime.ToFileTime(),bounds);
    }
    static readonly HashSet<string> Excluded=new(StringComparer.OrdinalIgnoreCase){
        "Plyfinch","Plyfinch.Helper","Checkpoint","ApplicationFrameHost","TextInputHost","ShellExperienceHost","StartMenuExperienceHost",
        "SearchHost","SystemSettings","Taskmgr","WindowsTerminal","cmd","powershell","pwsh","conhost","msedgewebview2",
        "RuntimeBroker","LockApp","SecurityHealthSystray","CredentialUIBroker","chrome","msedge","firefox","brave","opera","vivaldi",
        "WindowsDefender","dllhost","rundll32","SystemSettingsAdminFlows","OpenConsole","taskhostw"
    };
    static readonly HashSet<string> Tray=new(StringComparer.OrdinalIgnoreCase){
        "Discord","DiscordPTB","DiscordCanary","Spotify","Slack","Telegram","WhatsApp","Teams","ms-teams","Steam","EpicGamesLauncher","OneDrive","Dropbox","Notion","Zoom","Battle.net","Docker Desktop"
    };
    static string StartupCommands()
    {
        var names=new List<string>();
        foreach(var root in new[]{Registry.CurrentUser,Registry.LocalMachine})
        try {
            using var run=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if(run!=null) names.AddRange(run.GetValueNames().Select(n=>n+" "+run.GetValue(n)));
        } catch {}
        foreach(var folder in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup})
        try { names.AddRange(Directory.GetFiles(Environment.GetFolderPath(folder))); } catch {}
        return "\n"+string.Join("\n",names);
    }
    static Dictionary<long,string> Folders()
    {
        Dictionary<long,string> dirs=[];
        HashSet<long> ambiguous=[];
        try {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            foreach(dynamic window in shell.Windows())
            try {
                long h=(long)window.HWND;
                if(Class((nint)h)!="CabinetWClass") continue;
                var tab=FindWindowEx((nint)h,0,"ShellTabWindowClass",null);
                if(tab!=0&&FindWindowEx((nint)h,tab,"ShellTabWindowClass",null)!=0){ambiguous.Add(h);continue;}
                string path=window.Document.Folder.Self.Path;
                if(!Path.IsPathFullyQualified(path)||!dirs.TryAdd(h,path)) ambiguous.Add(h);
            } catch {}
        } catch {}
        foreach(var key in ambiguous) dirs.Remove(key);
        return dirs;
    }
    public static List<Target> Scan()
    {
        var startup=StartupCommands();
        var windows=Windows().ToLookup(w=>w.Pid);
        var dirs=Folders();
        var found=new Dictionary<string,Target>(StringComparer.OrdinalIgnoreCase);
        int session=Process.GetCurrentProcess().SessionId;
        foreach(var p in Process.GetProcesses())
        using(p)
        try {
            string name=p.ProcessName;
            if(Excluded.Contains(name)||p.Id==Environment.ProcessId||p.SessionId!=session) continue;
            var visible=windows[p.Id].Where(w=>w.Visible).ToArray();
            if(name.Equals("explorer",StringComparison.OrdinalIgnoreCase)){
                foreach(var w in visible)
                    if(dirs.TryGetValue(w.Handle,out var folder))
                        found[folder]=new(Path.GetFileName(folder.TrimEnd('\\')),"explorer.exe","Folder",0,[Capture(w.Handle,p)],Folder:folder);
                continue;
            }
            bool startupMatch=startup.Contains(name+".exe",StringComparison.OrdinalIgnoreCase)||startup.Contains("\n"+name+" ",StringComparison.OrdinalIgnoreCase);
            if(visible.Length==0 && !Tray.Contains(name) && !startupMatch) continue;
            string? path=p.MainModule?.FileName;
            if(path==null||!path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||
                path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\",StringComparison.OrdinalIgnoreCase)) continue;
            if(visible.Length==0 && !Tray.Contains(name) &&
                (!startup.Contains(path,StringComparison.OrdinalIgnoreCase)|| !windows[p.Id].Any())) continue;
            var handles=visible.Length>0?visible:windows[p.Id].Where(w=>Class(w.Handle)=="Chrome_WidgetWin_1").Take(1).ToArray();
            var refs=handles.Select(w=>Capture(w.Handle,p)).ToList();
            if(found.TryGetValue(path,out var existing))
            {
                existing.Windows.AddRange(refs);
                if(visible.Length>0) found[path]=existing with {Kind="App"};
                continue;
            }
            var label=p.MainModule?.FileVersionInfo.FileDescription;
            if(string.IsNullOrWhiteSpace(label)||label=="Electron"||label.Length>50) label=name;
            if(name.Equals("Code",StringComparison.OrdinalIgnoreCase)) label="Visual Studio Code";
            string? appId=null;
            if(path.Contains(@"\WindowsApps\",StringComparison.OrdinalIgnoreCase)){
                var id=new StringBuilder(256);uint length=256;
                if(GetApplicationUserModelId(p.Handle,ref length,id)!=0||!id.ToString().Contains('!')) continue;
                appId=id.ToString();
            }
            found[path]=new Target(label,path,visible.Length==0?"Background":"App",0,refs,Startup:startupMatch){AppId=appId};
        } catch { /* Process has exited or cannot be queried. */ }
        foreach(var (path,t) in found.ToArray())
        {
            if(t.Folder!=null) continue;
            found[path]=t with {Bytes=WorkingSet(path),Windows=t.Kind=="Background"?t.Windows:t.Windows.Where(w=>IsWindowVisible((nint)w.Handle)).ToList()};
        }
        return found.Values.OrderByDescending(t=>t.Bytes).ToList();
    }
    public static long WorkingSet(string path)
    {
        long size=0;
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
        using(p)
        try { if(p.Id!=Environment.ProcessId && string.Equals(p.MainModule?.FileName,path,StringComparison.OrdinalIgnoreCase)) size+=p.WorkingSet64; }catch{}
        return size;
    }
}
