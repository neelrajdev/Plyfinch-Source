using Checkpoint;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Net.Http;
using static DialogTests;

static class UpdateTests
{
    // Exercise the real Settings button and modal with an isolated, empty library.
    public static async Task Settings(Vault vault,Version expected){
        Directory.CreateDirectory(".test");
        vault.Write(new Library{SetupComplete=true,ReduceMotion=true,Theme="Iris",Shortcut="Off",Profiles=[]});
        var window=new MainWindow(vault,showWelcome:false){WindowStartupLocation=WindowStartupLocation.Manual,
            Left=-5000,Top=-5000,ShowActivated=false,ShowInTaskbar=false,Width=1050,Height=730};
        window.Show();
        await Task.Delay(500);
        Click(Get(window,"Settings"));
        var button=Get(window,"Check for updates");
        button.BringIntoView();
        await Task.Delay(200);
        var result=new TaskCompletionSource<(string Title,string Detail)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        timer.Tick+=(_,_)=>{
            var prompt=Application.Current.Windows.OfType<Prompt>().FirstOrDefault(p=>p.IsVisible);
            if(prompt==null)return;
            timer.Stop();
            try{
                var detail=((TextBlock)prompt.FindName("Description")).Text;
                Capture(prompt,"update-"+AppRelease.Current,1.5);
                result.TrySetResult((prompt.Title,detail));
            }catch(Exception e){result.TrySetException(e);}
            finally{prompt.DialogResult=false;}
        };
        timer.Start();
        Click(button);
        var (title,detail)=await result.Task.WaitAsync(TimeSpan.FromSeconds(75));
        Console.WriteLine($"Settings {AppRelease.Current}: {title} {detail}");
        if(expected>AppRelease.Current){
            if(title!=$"Version {expected} is available." || !detail.Contains("Plyfinch-win-x64.zip"))
                throw new Exception("Expected the new portable release");
        }else if(expected!=AppRelease.Current || detail!="You’re up to date.")throw new Exception("Expected current version");
        if(vault.Read().LastCheckedUtc==null)throw new Exception("No successful check recorded");
        Console.WriteLine("PASS Settings update prompt");
    }
    static async Task CheckFallback(string json){
        foreach(var code in new System.Net.HttpStatusCode?[]{System.Net.HttpStatusCode.Forbidden,System.Net.HttpStatusCode.TooManyRequests,null}){
            var calls=new List<string>();
            var release=await AppRelease.Lookup(false,url=>{
                calls.Add(url);
                if(calls.Count==1)throw code==null?new TaskCanceledException():new HttpRequestException("Rate limited",null,code);
                return Task.FromResult(json);
            });
            if(calls.Count!=2 || calls[1]!="https://github.com/neelrajdev/Plyfinch/releases/latest/download/update.json" ||
               release!=AppRelease.Parse(json,false))throw new Exception("Incorrect fallback");
        }
        int requests=0;
        try{
            await AppRelease.Lookup(false,_=>{requests++;return Task.FromResult(json.Replace("sha256:","invalid:"));});
            throw new Exception("Accepted invalid digest");
        }catch(InvalidDataException) when(requests==1){}
        Console.WriteLine("PASS quota fallback and rejection of invalid metadata");
    }
    public static async Task Run(bool live){
        var data="sample release"u8.ToArray();
        string hash=Convert.ToHexString(SHA256.HashData(data));
        var names=new[]{"Plyfinch-Setup.exe","Plyfinch-win-x64.zip"};
        var json=JsonSerializer.Serialize(new{tag_name="v0.17.1",draft=false,prerelease=false,body="notes",
            assets=names.Select(name=>new{name,digest="sha256:"+hash,size=data.Length})});
        await CheckFallback(json);
        using var client=new HttpClient();
        var checks=live?await client.GetStringAsync($"https://github.com/neelrajdev/Plyfinch/releases/download/v{AppRelease.Current}/SHA256SUMS.txt"):"";
        foreach(var installed in new[]{true,false}){
            var asset=AppRelease.Parse(json,installed);
            if(asset.Asset!=names[installed?0:1] || asset.Version<=new Version(0,17,0))throw new Exception("Release selection");
            await asset.VerifyCopy(new MemoryStream(data),Stream.Null,_=>{},default);
            foreach(var bad in new[]{data[..^1],data.Concat(new byte[]{0}).ToArray(),new byte[data.Length]}){
                try{await asset.VerifyCopy(new MemoryStream(bad),Stream.Null,_=>{},default);throw new Exception("Bad asset accepted");}
                catch(InvalidDataException){}
            }
            if(live){
                var published=await AppRelease.Latest(installed);
                if(published.Version!=AppRelease.Current)throw new Exception("Release mismatch");
                var path=await published.Download(_=>{});
                try{
                    using var file=File.OpenRead(path);
                    string line=Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant()+"  "+published.Asset;
                    if(!checks.Split('\n').Any(x=>x.TrimEnd()==line))throw new Exception("Published checksum mismatch");
                }finally{
                    File.Delete(path);
                    Directory.Delete(Path.GetDirectoryName(path)!);
                }
                Console.WriteLine($"PASS anonymous download {published.Version} {published.Asset} {published.Size} bytes");
            }
        }
        foreach(var bad in new[]{json.Replace("v0.17.1","v0.17.1-preview"),json.Replace("false","true"),json.Replace(hash,"123")}){
            try{AppRelease.Parse(bad,true);throw new Exception("Invalid release accepted");}catch(InvalidDataException){}
        }
        Console.WriteLine("PASS channel, version, package choice, truncation, oversize and SHA-256 checks");
    }
}
