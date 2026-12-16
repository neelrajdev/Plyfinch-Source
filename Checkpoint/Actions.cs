using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Checkpoint;
public static partial class Desktop
{
    static bool Same(WindowRef w)
    {
        GetWindowThreadProcessId((nint)w.Handle,out var pid);
        if(pid!=w.Pid) return false;
        try { using var p=Process.GetProcessById(pid);return p.StartTime.ToFileTime()==w.Started; } catch{return false;}
    }
    public static async Task<string> Close(Target t)
    {
        if(t.Browser) throw new InvalidOperationException();
        if(t.LaunchKind!=null)return "Launch only";
        if(t.Folder!=null && t.Windows.Count==0)return "Folder unavailable";
        if(t.Folder!=null && Folders().GetValueOrDefault(t.Windows[0].Handle)!=t.Folder) return "Folder changed · skipped";
        foreach(var w in t.Windows)
            if(Same(w)&&IsWindowEnabled((nint)w.Handle)) PostMessageW((nint)w.Handle,0x10,0,0);
        for(int i=0;i<15 && t.Windows.Any(Same);i++) await Task.Delay(120);
        if(t.Windows.Any(w=>Same(w)&&IsWindowVisible((nint)w.Handle))) return "Still open · check prompts";
        if(t.Folder==null && WorkingSet(t.Path)>0){
            // A destroyed main window can precede process shutdown by a few ticks.
            for(int i=0;i<4;i++){
                await Task.Delay(100);
                if(WorkingSet(t.Path)==0)return "Closed";
            }
            return "Running · quit from tray";
        }
        return "Closed";
    }
    public static Position FitDisplay(Position saved,IReadOnlyList<DisplayArea> screens)
    {
        // Prefer the same display. Older saves only include a rectangle, so
        // choose the screen nearest its center and bring the title bar in reach.
        var old=saved.Display;
        double Dist(DisplayArea screen){
            double x=saved.X+saved.Width/2d, y=saved.Y+saved.Height/2d;
            double dx=x-Math.Clamp(x,screen.X,screen.X+screen.Width);
            double dy=y-Math.Clamp(y,screen.Y,screen.Y+screen.Height);
            return dx*dx+dy*dy;
        }
        var screen=screens.FirstOrDefault(s=>s.Name==old?.Name && s.Width>0 && s.Height>0)
            ??screens.Where(s=>s.Width>0 && s.Height>0).MinBy(Dist);
        if(screen==null || saved.Width<=0 || saved.Height<=0)return saved;
        int x=saved.X,y=saved.Y,width=saved.Width,height=saved.Height;
        // Keep intentional spanning and invisible resize borders when the
        // original rectangle is still reachable on the current desktop.
        bool Visible(int px,int py)=>screens.Any(s=>px>=s.X-12 && px<=s.X+s.Width+12 && py>=s.Y-12 && py<=s.Y+s.Height+12);
        if((old==screen || old==null) && Visible(x,y) && Visible(x+width,y) &&
            Visible(x,y+height) && Visible(x+width,y+height))return saved;
        if(old is {Width:>0,Height:>0} && old!=screen){
            double sx=screen.Width/(double)old.Width, sy=screen.Height/(double)old.Height;
            x=screen.X+(int)Math.Round((saved.X-old.X)*sx);
            y=screen.Y+(int)Math.Round((saved.Y-old.Y)*sy);
            width=(int)Math.Round(saved.Width*sx);
            height=(int)Math.Round(saved.Height*sy);
        }
        width=Math.Clamp(width,1,screen.Width);
        height=Math.Clamp(height,1,screen.Height);
        x=Math.Clamp(x,screen.X,screen.X+screen.Width-width);
        y=Math.Clamp(y,screen.Y,screen.Y+screen.Height-height);
        return new(x,y,width,height,saved.State,screen);
    }
    static void PositionWindow(nint h,Position? b,bool alreadyOpen=false)
    {
        if(b is not {Width:>0,Height:>0})return;
        var adjusted=FitDisplay(b,Displays());
        // A shared window may have been moved since capture. Leave it alone
        // unless its saved display has moved or is no longer connected.
        if(alreadyOpen && (b.Display==null || b.Display==adjusted.Display))return;
        b=adjusted;
        var p=new Placement{Length=Marshal.SizeOf<Placement>(),Show=b.State is 2 or 3?b.State:1,
            X=b.X,Y=b.Y,R=b.X+b.Width,B=b.Y+b.Height};
        SetWindowPlacement(h,ref p);
    }
    public static async Task<string> Open(Target t)
    {
        if(t.Browser) throw new InvalidOperationException();
        if(t.LaunchKind!=null){
            if(LaunchUnavailable(t) is string reason)throw new InvalidOperationException(reason);
            if(t.LaunchKind is not ("App" or "Folder"))return OpenResource(t);
        }
        if(t.Folder!=null)
        {
            if(!Directory.Exists(t.Folder))return "Folder unavailable";
            var existing=Folders().FirstOrDefault(p=>p.Value.Equals(t.Folder,StringComparison.OrdinalIgnoreCase));
            if(existing.Key!=0){
                PositionWindow((nint)existing.Key,t.Windows.FirstOrDefault()?.Bounds,true);
                return "Already open";
            }
            Process.Start(new ProcessStartInfo(ExplorerPath){ArgumentList={t.Folder}})?.Dispose();
            for(int i=0;i<16;i++){
                await Task.Delay(220);
                var pair=Folders().FirstOrDefault(p=>p.Value.Equals(t.Folder,StringComparison.OrdinalIgnoreCase));
                if(pair.Key!=0){PositionWindow((nint)pair.Key,t.Windows.FirstOrDefault()?.Bounds);return "Reopened";}
            }
            return "Check Explorer";
        }
        if(t.AppId==null && (!File.Exists(t.Path)||!t.Path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))return "App missing";
        var visible=t.Windows.Where(w=>Same(w)&&IsWindowVisible((nint)w.Handle)).ToList();
        if(visible.Count>0){
            foreach(var window in visible)PositionWindow((nint)window.Handle,window.Bounds,true);
            return "Already open";
        }
        if(WorkingSet(t.Path)>0)
        {
            var hidden=t.Windows.FirstOrDefault(Same);
            if(hidden!=null && t.Kind=="App"){
                ShowWindowAsync((nint)hidden.Handle,9);
                return "Window requested";
            }
            return "Already running";
        }
        if(t.AppId!=null){
            Process.Start(new ProcessStartInfo(ExplorerPath){ArgumentList={@"shell:AppsFolder\"+t.AppId}})?.Dispose();
            for(int i=0;i<24;i++){
                await Task.Delay(200);
                if(WorkingSet(t.Path)>0)return "Reopened";
            }
            return "Launch requested";
        }
        var info=new ProcessStartInfo(t.Path){WorkingDirectory=Path.GetDirectoryName(t.Path)!};
        using var launched=Process.Start(info);
        if(launched==null)return "Launch failed";
        if(t.Kind=="Background")return "Started";
        for(int i=0;i<32;i++){
            await Task.Delay(150);
            launched.Refresh();
            if(launched.HasExited)break;
            if(launched.MainWindowHandle!=0){
                PositionWindow(launched.MainWindowHandle,t.Windows.FirstOrDefault()?.Bounds);
                return "Reopened";
            }
        }
        return "Launch requested";
    }
}
