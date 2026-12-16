using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Checkpoint;

public record DiscoveryResult(List<AppChoice> Apps,string Summary);

public static class AppVerification
{
    [DllImport("kernel32")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);

    // No paths or names are interpolated into code. Only the packaged script goes to PowerShell.
    // The child gets a same-user stream and returns bounded status strings, never commands or replacement paths.
    public static async Task<DiscoveryResult> Check(List<AppChoice> apps,bool elevate=true){
        if(apps.Count==0)return new(apps,"No apps to verify.");
        try{
            var name="Plyfinch.Check."+Guid.NewGuid().ToString("N");
            using var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            using var script=new StreamReader(typeof(AppVerification).Assembly.GetManifestResourceStream("VerifyApps.ps1")!);
            var system=Environment.SystemDirectory;
            var start=new ProcessStartInfo(Path.Combine(system,@"WindowsPowerShell\v1.0\powershell.exe")){
                UseShellExecute=elevate,WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true,WorkingDirectory=system,
                ArgumentList={"-NoLogo","-NoProfile","-NonInteractive","-Command",script.ReadToEnd().Replace("PLYFINCH_PIPE_ID",name)}
            };
            if(elevate)start.Verb="runas";
            using var child=Process.Start(start)??throw new IOException();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));
            var token=timeout.Token;
            var connect=pipe.WaitForConnectionAsync(token);
            if(await Task.WhenAny(connect,child.WaitForExitAsync(token))!=connect)throw new IOException();
            await connect;
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out int pid) || pid!=child.Id)throw new IOException();

            using var data=new MemoryStream();
            using(var writer=new BinaryWriter(data,Encoding.UTF8,true)){
                writer.Write(apps.Count);
                foreach(var app in apps){writer.Write(app.AppId!=null);writer.Write(app.Identity);}
            }
            var send=pipe.WriteAsync(data.GetBuffer().AsMemory(0,(int)data.Length),token);
            var checkedApps=new List<AppChoice>();
            int confirmed=0,files=0,conflicts=0;
            byte[] buffer=new byte[32];
            foreach(var app in apps){
                await pipe.ReadExactlyAsync(buffer.AsMemory(0,1),token);
                int length=buffer[0];
                if(length==0 || length>buffer.Length)throw new InvalidDataException();
                await pipe.ReadExactlyAsync(buffer.AsMemory(0,length),token);
                string result=Encoding.UTF8.GetString(buffer,0,length);
                switch(result){
                    case "Missing":case "Invalid":continue;
                    case "Confirmed":confirmed++;break;
                    case "File only":files++;break;
                    case "Check path":conflicts++;break;
                    case "Unchecked":break;
                    default:throw new InvalidDataException();
                }
                checkedApps.Add(app with {Check=result});
            }
            await send;
            var summary=$"{confirmed} confirmed · {files} file only · {conflicts} path conflicts · {checkedApps.Count-confirmed-files-conflicts} unchecked · {apps.Count-checkedApps.Count} excluded.";
            return new(checkedApps,summary);
        }catch(Win32Exception ex) when(ex.NativeErrorCode==1223){
            return new(apps,"Administrator check declined. Using standard discovery only.");
        }catch(Exception ex) when(ex is Win32Exception or IOException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException){
            return new(apps,"PowerShell check unavailable. Using standard discovery only.");
        }
    }
}
