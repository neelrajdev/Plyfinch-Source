using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Checkpoint;

static class MemoryTest
{
    public static int Run(string mode,string dir)
    {
        var vault=new Vault(dir);
        if(mode=="seed"){
            var lib=new Library();
            for(int i=0;i<80;i++){
                var session=new Session{Name="Studio "+i,Profile="Creative studio"};
                string[] names=["Visual Studio Code","Notion","Spotify","Figma","Obsidian","Blender","Slack"];
                for(int j=0;j<50;j++){
                    var name=j<names.Length?names[j]:"App "+j;
                    session.Items.Add(new(name,$@"C:\Studio\{name}.exe",j<40?"App":"Background",42,[],Startup:j>=40));
                }
                for(int j=0;j<15;j++)
                    session.Items.Add(new("Project "+j,"explorer.exe","Folder",0,[],Folder:$@"D:\Projects\Project {j}"));
                var profile=new Target("Chrome · Work","chrome.exe","Browser",0,[],Guid.NewGuid().ToString());
                var tabs=Enumerable.Range(0,1000).Select(n=>new{id=n,url=$"https://example.invalid/work/{i}/{n}/article?source=test&category=sample",pinned=n<5,active=n==0,group=n/20});
                var groups=Enumerable.Range(0,50).Select(n=>new{id=n,title="Research "+n});
                profile.Snapshot=JsonSerializer.SerializeToElement(new{windows=new[]{new{id=i,tabs,groups}}});
                session.Items.Add(profile);
                lib.Sessions.Add(session);
            }
            lib.Active=lib.Sessions[0].Id;
            lib.Current="Creative studio";
            lib.SetSelection(lib.Current,lib.Sessions[0].Items);
            lib.ProfileIcons[lib.Current]="braces";
            vault.Write(lib);
            Console.WriteLine("Seeded 80 x (1,000 synthetic tabs + 40 apps + 10 background + 15 folders)");
            return 0;
        }
        if(mode=="check"){
            var lib=vault.Read();
            if(lib.Sessions.Count!=80||lib.Pending?.Items.Last().Tabs!=1000||
                lib.Sessions.Skip(1).Any(s=>s.Items.Count!=0)||lib.Pending.Items.Last().Snapshot!=null)
                throw new Exception("Index retained payloads or lost metadata");
            var header=lib.Sessions.Last();
            var before=vault.Load(header).Items.Last().Snapshot!.Value;
            if(before.GetProperty("windows")[0].GetProperty("tabs")[999].GetProperty("url").GetString()!
                .Contains("work/79/999")==false)throw new Exception("Wrong URL");
            lib.Profiles["Test"]=["Example"];
            vault.Write(lib);
            if(vault.Load(lib.Pending!).Items.Last().Tabs!=1000)throw new Exception("Missing active payload");
            Console.WriteLine("PASS index, active recovery, on-demand loading and profile edits");
            return 0;
        }
        var app=new Application();
        var proc=Process.GetCurrentProcess();
        void Measure(string label){
            proc.Refresh();
            Console.WriteLine($"{label}   working set {proc.WorkingSet64/1048576d:F1} MiB    private {proc.PrivateMemorySize64/1048576d:F1} MiB    peak working set {proc.PeakWorkingSet64/1048576d:F1} MiB");
        }
        int result=1;
        app.Startup+=async (_,_)=>{
            try {
                var w=new MainWindow(vault,showWelcome:false){WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false};
                w.Show();
                Console.WriteLine("READY");
                await Task.Delay(3000);
                if(((StackPanel)w.FindName("Rows")).Children.Count<1)throw new Exception("Session not displayed");
                Measure("Dashboard");
                if(mode=="inspect"){
                    await ProfileStress.Run(w);
                    result=0;
                    return;
                }
                var bridge=(Bridge)typeof(MainWindow).GetField("bridge",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(w)!;
                Console.WriteLine("Profiles "+bridge.Targets.Count());
                if(bridge.Targets.SingleOrDefault() is {} profile){
                    var active=vault.Read().Pending!;
                    var synthetic=vault.Load(active).Items.Last();
                    var result=await bridge.Send(profile with {Snapshot=synthetic.Snapshot},"bench",active.Id);
                    if(result.GetInt32()!=1000)throw new Exception("Large native message failed");
                    Console.WriteLine("PASS 1,000-tab native message");
                }
                if(mode=="resume"){result=0;return;}
                if(mode=="quit"){
                    DialogTests.Click(DialogTests.Get(w,"View saved items"));
                    var quit=((StackPanel)w.FindName("Tools")).Children.OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Quit to play");
                    w.Closed+=(_,_)=>{Console.WriteLine("PASS Quit to play");result=0;};
                    DialogTests.Act(quit,"Quit to play?",_=>{});
                    await Task.Delay(2000);
                    return;
                }
                w.Closed+=(_,_)=>{Console.WriteLine("TRAY");result=0;};
                w.WindowState=WindowState.Minimized;
                await Task.Delay(3000);
                Measure("Minimized");
                result=0;
            }catch(Exception ex){Console.WriteLine(ex);}
            finally{app.Shutdown();}
        };
        app.Run();
        return result;
    }
}
