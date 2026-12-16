using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Checkpoint;

public sealed class Bridge
{
    public const string Origin="chrome-extension://nbdldjgmjhcikdcpaohalnjbgoihfoan/";
    const string FirefoxId="checkpoint@local.checkpoint.workspace";
    // Separate host names prevent Edge from falling back to Chrome's registration.
    sealed record Host(string Name,string Vendor,string ManifestFile,string Executable)
    {
        public string Key=>$@"Software\{Vendor}\NativeMessagingHosts\{Name}";
        public string Manifest=>Path.Combine(Vault.Home,ManifestFile);
    }
    static readonly Dictionary<string,Host> Hosts=new(){
        ["Chrome"]=new("local.checkpoint.workspace",@"Google\Chrome","native-host.json","chrome.exe"),
        ["Edge"]=new("local.checkpoint.edge",@"Microsoft\Edge","native-host-edge.json","msedge.exe"),
        ["Firefox"]=new("local.checkpoint.firefox","Mozilla","native-host-firefox.json","firefox.exe")
    };
    static string PipeName=>(Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="Smoke"?"CheckpointSmoke-":"Checkpoint-")+Process.GetCurrentProcess().SessionId;
    public static string FolderFor(string browser)=>Path.Combine(AppContext.BaseDirectory,browser switch{
        "Chrome" or "Edge"=>"Chrome","Firefox"=>"Firefox",_=>throw new ArgumentOutOfRangeException(nameof(browser))
    });
    public static string DirectoryPath=>FolderFor("Chrome");
    public static string Helper=>Path.Combine(AppContext.BaseDirectory,"Plyfinch.Helper.exe");
    static string HostPath=>File.Exists(Helper)?Helper:Environment.ProcessPath!;
    public static bool Installed=>InstalledFor("Chrome");
    public static bool InstalledFor(string browser)
    {
        if(!Hosts.TryGetValue(browser,out var host))return false;
        try {
            if(!File.Exists(host.Manifest) || Registry.GetValue(@"HKEY_CURRENT_USER\"+host.Key,"",null) as string!=host.Manifest)return false;
            using var doc=JsonDocument.Parse(File.ReadAllText(host.Manifest));
            var root=doc.RootElement;
            var allowed=root.GetProperty(browser=="Firefox"?"allowed_extensions":"allowed_origins");
            return root.GetProperty("path").GetString()==HostPath && root.GetProperty("name").GetString()==host.Name
                && allowed.GetArrayLength()==1 && allowed[0].GetString()==(browser=="Firefox"?FirefoxId:Origin);
        } catch {return false;}
    }
    public static void Register(bool enable)=>RegisterFor("Chrome",enable);
    public static void RegisterFor(string browser,bool enable)
    {
        var host=Hosts[browser];
        if(!enable){
            if(InstalledFor(browser)) Registry.CurrentUser.DeleteSubKey(host.Key,false);
            return;
        }
        if(browser=="Firefox" && !File.Exists(Helper))throw new IOException("The Firefox connection requires Plyfinch.Helper.exe beside the app.");
        Directory.CreateDirectory(Vault.Home);
        var manifest=new Dictionary<string,object>{
            ["name"]=host.Name,["description"]="Plyfinch desktop bridge",["path"]=HostPath,["type"]="stdio"
        };
        if(browser=="Firefox")manifest["allowed_extensions"]=new[]{FirefoxId};
        else manifest["allowed_origins"]=new[]{Origin};
        File.WriteAllText(host.Manifest+".tmp",JsonSerializer.Serialize(manifest));
        File.Move(host.Manifest+".tmp",host.Manifest,true);
        using var key=Registry.CurrentUser.CreateSubKey(host.Key);
        key.SetValue("",host.Manifest);
    }
    [DllImport("kernel32")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out int pid);
    [DllImport("kernel32")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out int pid);
    static bool SameApp(int pid,bool client=false)
    {
        using var process=Process.GetProcessById(pid);
        var path=process.MainModule?.FileName;
        return string.Equals(path,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase)
            || (client && string.Equals(path,Helper,StringComparison.OrdinalIgnoreCase));
    }
    public static async Task Relay()
    {
        try {
            using var pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(3000);
            if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out var pid)||!SameApp(pid))return;
            using var input=Console.OpenStandardInput();
            using var output=Console.OpenStandardOutput();
            await Task.WhenAny(Task.Run(()=>input.CopyToAsync(pipe)),Task.Run(()=>pipe.CopyToAsync(output)));
        } catch {}
    }
    sealed class Peer(NamedPipeServerStream pipe)
    {
        public NamedPipeServerStream Pipe=pipe;
        public string Browser="Chrome",Name="Profile";
        public int Count;
        public ConcurrentDictionary<string,TaskCompletionSource<JsonElement>> Waiting=new();
    }
    readonly ConcurrentDictionary<string,Peer> peers=new();
    public event Action? Changed;
    public IEnumerable<Target> Targets => peers.Select(k=>new Target(k.Value.Browser+" · "+k.Value.Name,Hosts[k.Value.Browser].Executable,"Browser",0,[],k.Key));
    public int Count(string id)=>peers.TryGetValue(id,out var peer)?peer.Count:0;
    public async Task Listen()
    {
        while(true){
            var pipe=new NamedPipeServerStream(PipeName,PipeDirection.InOut,32,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync();
            _=Receive(pipe);
        }
    }
    async Task Receive(NamedPipeServerStream pipe)
    {
        string? id=null;
        var peer=new Peer(pipe);
        try {
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out var pid)||!SameApp(pid,true)) return;
            while(true){
                var header=new byte[4];
                await pipe.ReadExactlyAsync(header);
                int n=BitConverter.ToInt32(header);
                if(n<=0 || n>1_000_000) break;
                var msg=await ReadFrame(pipe,n);
                if(msg.TryGetProperty("profile",out var profile)){
                    var key=Guid.Parse(profile.GetString()!).ToString();
                    var browser=msg.TryGetProperty("browser",out var kind)?kind.GetString():"Chrome";
                    if(browser==null || !Hosts.ContainsKey(browser) || id!=null && (id!=key || browser!=peer.Browser))break;
                    id=key;
                    peer.Browser=browser;
                    peer.Name=msg.GetProperty("name").GetString()!;
                    peer.Count=msg.GetProperty("count").GetInt32();
                    peers[id]=peer;
                    Changed?.Invoke();
                }else if(msg.TryGetProperty("request",out var req)&&peer.Waiting.TryRemove(req.GetString()!,out var pending))
                    pending.TrySetResult(msg);
            }
        } catch {} finally {
            pipe.Dispose();
            foreach(var p in peer.Waiting.Values)p.TrySetException(new IOException(peer.Browser+" disconnected."));
            if(id!=null&&peers.TryRemove(new KeyValuePair<string,Peer>(id,peer)))Changed?.Invoke();
        }
    }
    static async Task<JsonElement> ReadFrame(Stream pipe,int n)
    {
        var data=new byte[n];
        await pipe.ReadExactlyAsync(data);
        return JsonSerializer.Deserialize<JsonElement>(data);
    }
    public async Task<JsonElement> Send(Target item,string command,Guid session)
    {
        if(!peers.TryGetValue(item.Profile!,out var peer) || !string.Equals(Hosts[peer.Browser].Executable,item.Path,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Open the matching browser profile and click the Plyfinch extension.");
        var request=Guid.NewGuid().ToString();
        var data=JsonSerializer.SerializeToUtf8Bytes(new{command,request,session,snapshot=item.Snapshot});
        if(data.Length>950000)throw new IOException("Too many tabs for a single snapshot. No tabs were closed.");
        var tcs=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        peer.Waiting[request]=tcs;
        try{
            await peer.Pipe.WriteAsync(BitConverter.GetBytes(data.Length));
            await peer.Pipe.WriteAsync(data);
            var reply=await tcs.Task.WaitAsync(TimeSpan.FromSeconds(command=="restore"?120:20));
            if(reply.TryGetProperty("error",out var err))throw new IOException(err.GetString());
            return reply.GetProperty("result");
        } finally {peer.Waiting.TryRemove(request,out _);}
    }
}
