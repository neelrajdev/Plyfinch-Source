using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace Checkpoint;

public partial class MainWindow
{
    readonly DispatcherTimer metricsTimer=new(){Interval=TimeSpan.FromSeconds(2)};
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern nint FindWindow(string cls,string? title);

    bool deferLiveScan;
    void ResumeDashboard(Task<List<Target>>? initialScan)
    {
        var tray=FindWindow("Checkpoint.GamingTray.02",null);
        if(tray!=0)SendMessageTimeoutW(tray,0x10,0,0,2,500,out _);
        AnimateIn();
        if(initialScan==null){
            deferLiveScan=true;
            SidebarSlot.IsEnabled=!onboarding;
            Render(onboarding?15:5);
        }else _=RefreshApps(initialScan);
    }
    [DllImport("user32")]static extern nint SendMessageTimeoutW(nint hwnd,uint message,nint wp,nint lp,uint flags,uint timeout,out nint result);
    [DllImport("user32")]static extern bool PostMessageW(nint hwnd,uint message,nint wp,nint lp);

    void OnStateChanged(object? sender,EventArgs args)
    {
        if(WindowState!=WindowState.Minimized)Frame.Margin=new Thickness(WindowState==WindowState.Maximized?7:0);
        bool returning=minimized;
        minimized=WindowState==WindowState.Minimized;
        int transition=++transitionId;
        if(WindowState!=WindowState.Minimized){
            metricsTimer.Start();
            if(returning){Metrics();AnimateIn();}
            return;
        }
        metricsTimer.Stop();
        StopEffects();
        if(db.Pending!=null && !busy)_=Handoff(transition,immediateTray);
    }
    int transitionId;
    bool minimized,immediateTray;
    void MinimizeToTray(){
        immediateTray=true;
        try{WindowState=WindowState.Minimized;}finally{immediateTray=false;}
    }
    async Task Handoff(int transition,bool immediate){
        // Allow a quick taskbar restore before unloading the WPF process.
        if(!immediate)await Task.Delay(1500);
        if(transition==transitionId && IsLoaded)await SleepDashboard();
    }

    async Task SleepDashboard()
    {
        if(busy || db.Pending==null || WindowState!=WindowState.Minimized)return;
        if(!File.Exists(Bridge.Helper))return;
        busy=true;
        try{
            // Only exit after both the on-disk recovery state and the tray icon are ready.
            if(await Task.Run(()=>vault.Read().Active)!=db.Active)throw new IOException("The current session is not saved.");
            if(WindowState!=WindowState.Minimized)return;
            string name=@"Local\Checkpoint.Ready."+Guid.NewGuid().ToString("N");
            using var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name);
            var start=new ProcessStartInfo(Bridge.Helper){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"--tray",name}};
            using var tray=Process.Start(start);
            if(tray==null || !await Task.Run(()=>ready.WaitOne(5000)) || tray.HasExited)
                throw new IOException("The tray icon could not start. You can quit and reopen Plyfinch instead.");
            if(WindowState==WindowState.Minimized){
                busy=false;
                Close();
            }else{
                var handle=FindWindow("Checkpoint.GamingTray.02",null);
                if(handle!=0)PostMessageW(handle,0x10,0,0);
            }
        }catch(Exception e){
            WindowState=WindowState.Normal;
            Alert(e.Message);
        }finally{busy=false;}
    }
}
