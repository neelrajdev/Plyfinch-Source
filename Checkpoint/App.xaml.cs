using System.Windows;
using System.Diagnostics;

namespace Checkpoint;
public partial class App : Application
{
    Mutex? gate;
    protected override void OnStartup(StartupEventArgs e)
    {
        if(e.Args.FirstOrDefault()==Bridge.Origin)
        {
            Task.Run(Bridge.Relay).GetAwaiter().GetResult();
            Shutdown();
            return;
        }
        if(e.Args is ["--tray-launch",var code]){
            gate=new Mutex(true,@"Local\Checkpoint-Workspace-01",out var acquired);
            int result=1;
            if(acquired && ushort.TryParse(code,out var chord)){
                try{result=Task.Run(()=>Checkpoint.MainWindow.LaunchFromTray(new Vault(Vault.Home),chord)).GetAwaiter().GetResult()?0:1;}
                catch{ /* Background launches never open a dashboard or a modal prompt. */ }
            }
            Shutdown(result);
            return;
        }
        if(e.Args is ["--restart",var previous] && int.TryParse(previous,out int id) && id!=Environment.ProcessId){
            try{using var old=Process.GetProcessById(id);if(old.ProcessName==Process.GetCurrentProcess().ProcessName)old.WaitForExit(10000);}
            catch(ArgumentException){}
        }
        gate=new Mutex(true,@"Local\Checkpoint-Workspace-01",out var first);
        if(!first)
        {
            var other=Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName)
                .FirstOrDefault(p=>p.Id!=Environment.ProcessId && p.MainWindowHandle!=0);
            if(other!=null) Desktop.Focus(other.MainWindowHandle);
            Shutdown();
            return;
        }
        try { new MainWindow().Show(); }
        catch(Exception ex)
        {
            new Prompt("Plyfinch couldn’t start","Your session file was left in place.\n\n"+ex.Message,"Close",notice:true)
                {WindowStartupLocation=WindowStartupLocation.CenterScreen}.ShowDialog();
            Shutdown(1);
        }
    }
}
