using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;

namespace Checkpoint;

public sealed record AppRelease(Version Version,string Notes,string Asset,long Size,string Hash)
{
    public static readonly Version Current=new(typeof(AppRelease).Assembly.GetName().Version!.ToString(3));
    const string Repository="neelrajdev/Plyfinch";
    // GitHub asset redirects can outlast the first connection attempt on dual-stack networks.
    static readonly HttpClient Client=new(){Timeout=TimeSpan.FromSeconds(50),MaxResponseContentBufferSize=1024*1024};
    static AppRelease()=>Client.DefaultRequestHeaders.UserAgent.ParseAdd("Plyfinch/"+Current);

    public static Task<AppRelease> Latest(bool installed)=>Lookup(installed,async url=>{
        if(!url.StartsWith("https://api.github.com/",StringComparison.Ordinal))return await Client.GetStringAsync(url);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        return await Client.GetStringAsync(url,timeout.Token);
    });
    public static async Task<AppRelease> Lookup(bool installed,Func<string,Task<string>> get){
        string json;
        try{
            json=await get($"https://api.github.com/repos/{Repository}/releases/latest");
        }catch(Exception e) when(e is OperationCanceledException ||
            e is HttpRequestException {StatusCode:System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests}){
            // Shared networks may exhaust the anonymous API quota. Use the same
            // parser and pinned repository download paths for both responses.
            json=await get($"https://github.com/{Repository}/releases/latest/download/update.json");
        }
        return Parse(json,installed);
    }
    public static AppRelease Parse(string json,bool installed){
        using var doc=JsonDocument.Parse(json);
        var data=doc.RootElement;
        string tag=data.GetProperty("tag_name").GetString()??"";
        if(data.GetProperty("draft").GetBoolean() || data.GetProperty("prerelease").GetBoolean() ||
           !Version.TryParse(tag.TrimStart('v'),out var version) || version.Build<0 || version.Revision>=0 || tag!="v"+version)
            throw new InvalidDataException("Invalid stable release.");
        string asset=installed?"Plyfinch-Setup.exe":"Plyfinch-win-x64.zip";
        var file=data.GetProperty("assets").EnumerateArray().Single(x=>x.GetProperty("name").GetString()==asset);
        string digest=file.GetProperty("digest").GetString()??"";
        long size=file.GetProperty("size").GetInt64();
        if(size is <=0 or >536870912 || digest.Length!=71 || !digest.StartsWith("sha256:",StringComparison.Ordinal)
            || !digest[7..].All(Uri.IsHexDigit))throw new InvalidDataException("Missing or invalid release checksum.");
        return new(version,data.GetProperty("body").GetString()??"",asset,size,digest[7..]);
    }
    public async Task VerifyCopy(Stream input,Stream output,Action<int> progress,CancellationToken token){
        var buffer=new byte[65536];
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long total=0;
        int last=-1;
        while(await input.ReadAsync(buffer,token) is int n && n>0){
            total+=n;
            if(total>Size)throw new InvalidDataException("Unexpected download size.");
            hash.AppendData(buffer,0,n);
            await output.WriteAsync(buffer.AsMemory(0,n),token);
            int percent=(int)(total*100/Size);
            if(percent!=last)progress(last=percent);
        }
        if(total!=Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(Hash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Verification failed. The download was discarded.");
    }
    public async Task<string> Download(Action<int> progress){
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(6));
        var token=timeout.Token;
        string url=$"https://github.com/{Repository}/releases/download/v{Version}/{Asset}";
        using var response=await Client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        using var input=await response.Content.ReadAsStreamAsync(token);
        var path=Path.Combine(Directory.CreateTempSubdirectory("Plyfinch-").FullName,Asset);
        try{
            await using(var file=new FileStream(path+".part",FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true)){
                await VerifyCopy(input,file,progress,token);
            }
            File.WriteAllText(path+".part:Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\n");
            File.Move(path+".part",path);
            return path;
        }finally{File.Delete(path+".part");}
    }
}

public partial class MainWindow
{
    string updateStatus="Check GitHub for a newer Windows build.";
    CancellationTokenSource? updateSchedule;
    bool checking;
    static bool InstalledBuild(){
        using var key=Registry.CurrentUser.OpenSubKey(@"Software\Plyfinch\Installer");
        return key?.GetValue("Location") is string location &&
            Path.TrimEndingDirectorySeparator(location).Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),StringComparison.OrdinalIgnoreCase);
    }
    async void StartUpdateSchedule(){
        updateSchedule?.Cancel();
        if(!db.AutoUpdates || !ShowInTaskbar)return;
        updateSchedule=new();
        var token=updateSchedule.Token;
        try{
            while(true){
                var delay=(db.LastCheckedUtc?.AddDays(1)-DateTime.UtcNow)?.TotalSeconds??0;
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(delay,10,86400)),token);
                if(!checking && !busy && db.Pending==null && db.Interrupted==null &&
                   (db.LastCheckedUtc==null || db.LastCheckedUtc<=DateTime.UtcNow.AddDays(-1))){
                    checking=true;
                    try{
                        var update=await AppRelease.Latest(InstalledBuild());
                        if(token.IsCancellationRequested)return;
                        updateStatus=StatusFor(update);
                        if(update.Version>AppRelease.Current)notice=updateStatus+"  ·  Open Settings to download.";
                    }catch{if(!token.IsCancellationRequested)updateStatus="Couldn’t reach the release service. Try again manually.";}
                    finally{checking=false;}
                    if(!token.IsCancellationRequested && !busy && IsLoaded){
                        EditLibrary(n=>n.LastCheckedUtc=DateTime.UtcNow);
                        if(page==8 && OwnedWindows.Count==0)Render(8);
                    }
                }
                await Task.Delay(TimeSpan.FromMinutes(1),token);
            }
        }catch(OperationCanceledException){}
    }
    static string StatusFor(AppRelease update)=>update.Version>AppRelease.Current?
        "Version "+update.Version+" is available.":"You’re up to date.";
    void CheckUpdates(){
        if(checking){Alert("An update check is already in progress.");return;}
        _=Run("Checking for updates",async ()=>{
            checking=true;
            try{
                bool installed=InstalledBuild();
                ShowProgress("Checking for updates","Contacting GitHub Releases…");
                AppRelease update;
                try{update=await AppRelease.Latest(installed);}
                catch{throw new IOException("Couldn’t verify the latest release. Check your connection and try again later.");}
                EditLibrary(n=>n.LastCheckedUtc=DateTime.UtcNow);
                updateStatus=StatusFor(update);
                notice=updateStatus;
                Render(8);
                HideProgress();
                if(update.Version<=AppRelease.Current){Alert(updateStatus);return;}
                var notes=update.Notes.Trim();
                if(notes.Length>220)notes=notes[..217]+"…";
                if(!Ask(new Prompt(updateStatus,notes+"\n\n"+update.Asset+"  ·  "+SizeOf(update.Size),"Download","arrow-up-right")))return;
                ShowProgress("Downloading "+update.Version,"Starting secure download…");
                var path=await update.Download(p=>ProgressDetail.Text=update.Asset+"  ·  "+p+"%");
                HideProgress();
                if(installed && Ask(new Prompt("Download verified","Close Plyfinch and start setup? Save your work first.","Run setup","arrow-up-right"))){
                    Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
                    _=Dispatcher.InvokeAsync(Close);
                }else{
                    if(!installed)Alert("ZIP verified. Exit Plyfinch, then extract the entire ZIP before opening the new version.");
                    Process.Start(new ProcessStartInfo("explorer.exe"){ArgumentList={"/select,",path}});
                }
            }finally{checking=false;}
        });
    }
}
