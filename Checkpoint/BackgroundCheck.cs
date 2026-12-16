using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace Checkpoint;

public static class BackgroundCheck
{
    public const string Verified="Closed · verified", Running="Running in background",
        Visible="Still open · check app", Unknown="Could not verify", Changed="State changed · recheck";

    public static bool Applies(Target item)=>!item.Browser && item.Folder==null;
    public static async Task Verify(List<Target> items)
    {
        var targets=items.Where(Applies).ToArray();
        if(targets.Length==0)return;
        var paths=targets.Select(t=>t.Path).ToArray();
        var results=await CheckWithPowerShell(paths).ConfigureAwait(false);
        // Sample again after PowerShell to catch tray apps that restart on close.
        for(int i=0;i<targets.Length;i++){
            var target=targets[i];
            var native=Inspect(target.Path);
            target.Status=native switch {
                Sample.Window=>Visible,
                Sample.Background=>Running,
                Sample.Absent when results?[i]=="0"=>Verified,
                Sample.Absent when results?[i]=="1"=>Changed,
                _=>Unknown
            };
        }
    }

    enum Sample { Absent, Background, Window, Unknown }
    static Sample Inspect(string path){
        using var current=Process.GetCurrentProcess();
        var result=Sample.Absent;
        try{
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
            using(p){
                try{
                    if(p.Id==current.Id || p.SessionId!=current.SessionId)continue;
                    var file=p.MainModule?.FileName;
                    if(string.IsNullOrEmpty(file)){if(result==Sample.Absent)result=Sample.Unknown;continue;}
                    if(!file.Equals(path,StringComparison.OrdinalIgnoreCase))continue;
                    if(p.MainWindowHandle!=0)result=Sample.Window;
                    else if(result!=Sample.Window)result=Sample.Background;
                }catch{if(result==Sample.Absent)result=Sample.Unknown;}
            }
        }catch{return Sample.Unknown;}
        return result;
    }

    static async Task<string[]?> CheckWithPowerShell(string[] paths)
    {
        const string batch="CheckBackground.bat";
        if(!File.Exists(Path.Combine(AppContext.BaseDirectory,batch)))return null;
        using var shell=new Process{StartInfo=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe")){
            WorkingDirectory=AppContext.BaseDirectory,Arguments="/d /q /c .\\"+batch,
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        }};
        try{
            if(!shell.Start())return null;
            using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var output=shell.StandardOutput.ReadToEndAsync(limit.Token);
            var errors=shell.StandardError.ReadToEndAsync(limit.Token);
            // The default JSON encoder escapes non-ASCII names for the Windows console.
            var request=JsonSerializer.Serialize(new{owner=Environment.ProcessId,paths});
            await shell.StandardInput.WriteAsync(request.AsMemory(),limit.Token);
            shell.StandardInput.Close();
            await shell.WaitForExitAsync(limit.Token);
            var rows=(await output).Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
            return shell.ExitCode==0 && string.IsNullOrWhiteSpace(await errors) && rows.Length==paths.Length?rows:null;
        }catch(Exception ex) when(ex is IOException or OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException){
            try{if(!shell.HasExited)shell.Kill(entireProcessTree:true);}catch{}
            return null;
        }
    }
}
