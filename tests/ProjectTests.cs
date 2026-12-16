using System.IO;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Checkpoint;
using static DialogTests;

static class ProjectTests
{
    [DllImport("user32.dll")] static extern bool PostMessageW(nint hwnd,uint message,nint key,nint value);
    static void Require(bool b,string message){if(!b)throw new Exception(message);}
    public static async Task Run(Vault vault,string root){
        Directory.CreateDirectory(".test");
        Directory.CreateDirectory(root);
        var log=Path.Combine(root,"logs");
        Directory.CreateDirectory(log);
        string folder=Path.Combine(root,"Portfolio Δ & Design");
        Directory.CreateDirectory(folder);
        var code=new AppChoice("VS Code",Path.Combine(root,"Code.exe"));
        var music=new AppChoice("Spotify",Path.Combine(root,"Spotify.exe"));
        // Each copied test apphost uses the same test assembly, loaded from its own directory.
        foreach(var file in Directory.GetFiles(AppContext.BaseDirectory,"Smoke.*"))
            File.Copy(file,Path.Combine(root,Path.GetFileName(file)));
        File.Copy(typeof(MainWindow).Assembly.Location,Path.Combine(root,"Plyfinch.dll"));
        File.Copy(Environment.ProcessPath!,code.Path);
        File.Copy(Environment.ProcessPath!,music.Path);
        var invalid=Path.Combine(root,"invalid.exe");
        File.WriteAllText(invalid,"test only");
        var report=await AppVerification.Check([code,music,new("Invalid",invalid),new("Missing",Path.Combine(root,"missing.exe"))],false);
        Require(report.Apps.Count==2 && report.Apps.All(x=>x.Check is "File only" or "Check path" or "Confirmed"),report.Summary);
        var conflicting=new Library();
        AppDiscovery.Suggest(conflicting,[code with {Check="Check path"}]);
        Require(!conflicting.Profiles.ContainsKey("Development"),"Conflicting path used automatically");
        Console.WriteLine("PASS read-only PowerShell verification, invalid and missing files excluded");
        var chord=WorkspaceKey.From(Key.P,ModifierKeys.Control|ModifierKeys.Alt|ModifierKeys.Shift);
        Require(chord is {Valid:true} && WorkspaceKey.From(Key.P,ModifierKeys.None)==null &&
            WorkspaceKey.From(Key.Space,ModifierKeys.Alt|ModifierKeys.Control)==null,"shortcut validation");
        var model=new Library();
        model.WorkspaceKeys["Default"]=chord!;
        model.MoveProjectLinks("Default","Work");
        Require(model.WorkspaceKeys["Work"]==chord && model.WorkspaceKeys.Count==1,"shortcut rename");
        model.MoveProjectLinks("Work",null);
        Require(model.WorkspaceKeys.Count==0,"shortcut removal");
        var shortcut=new LoginShortcut(root,code.Path,music.Path);
        shortcut.Set("Tray");Require(shortcut.Mode=="Tray","tray choice");
        shortcut.Set("Dashboard");Require(shortcut.Mode=="Dashboard","dashboard choice");
        shortcut.Set("Off");Require(shortcut.Mode=="Off","could not disable startup");
        Console.WriteLine("PASS startup modes in isolated shortcut folder");
        int reads=0;
        var db=new Library{Profiles=[],Current="",Theme="Iris",ReduceMotion=true};
        vault.Write(db);
        MainWindow Dashboard(Vault storage)=>new(storage,discovery:()=>{reads++;return [code,music,code];},verification:apps=>Task.FromResult(new DiscoveryResult(apps.Select(a=>a with {Check="Confirmed"}).ToList(),"2 confirmed."))){
            Left=-5000,Top=-5000,WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false,
            Width=925,Height=670};
        var w=Dashboard(vault);
        w.Show();
        await Task.Delay(350);
        Capture(w,"welcome-apps");
        Require(reads==0,"eager discovery");
        Click(Get(w,"Discover my apps"));
        async Task Idle(){
            for(int i=0;i<200 && !((Grid)w.Content).IsEnabled;i++){
                await Task.Delay(70);
                if(Application.Current.Windows.OfType<Prompt>().FirstOrDefault() is {} p){
                    string message=((TextBlock)p.FindName("Description")).Text;p.Close();throw new Exception(message);
                }
            }
            Require(((Grid)w.Content).IsEnabled,"operation timed out");
        }
        await Idle();
        Capture(w,"welcome-login");
        Click(Get(w,"Skip startup"));
        db=vault.Read();
        Require(reads==1 && db.SetupComplete && db.Catalog.Count==2 && db.Extras["Development"].Single().Path==code.Path && db.Extras["Music"].Single().Path==music.Path,"category generation");
        Require(AppDiscovery.Suggest(db,[code,music])==0,"duplicate suggestions");
        Console.WriteLine("PASS consent, catalog deduplication and category suggestions");
        Click(Get(w,"Projects in Development"));
        Act(Get(w,"New project"),"New project",p=>Entry(p).Text="Portfolio");
        Click(Get(w,"Choose an app"));
        bool Logo(string name)=>((Border)((DockPanel)Get(w,"Choose "+name).Content).Children[0]).Child is Image;
        for(int i=0;i<300 && !(Logo("Spotify") && Logo("VS Code"));i++)await Task.Delay(75);
        Capture(w,"project-app-picker");
        Require(Logo("Spotify") && Logo("VS Code"),$"Shell icons not loaded. Spotify {Logo("Spotify")}, VS Code {Logo("VS Code")}");
        Console.WriteLine("PASS Windows shell logo loading for two search results");
        Click(Get(w,"Choose Spotify"));
        Click(Get(w,"Add app"));
        Click(Get(w,"Choose an app"));
        Click(Get(w,"Choose VS Code"));
        Require(Get(w,"Open with folder").IsVisible,"Editor must support folder association");
        var editor=Desktop.AppItem(code,folder);
        Require(Desktop.LaunchUnavailable(editor)==null && Desktop.LaunchUnavailable(editor with {ProjectPath=root})!=null,"folder verification");
        typeof(MainWindow).GetMethod("SaveItem",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(w,["Portfolio",editor,null,false]);
        Click(Get(w,"Details"));
        Act(Get(w,"Customize launch button"),"Launch button",p=>{Entry(p).Text="Start coding";Click(Get(p,"Code"));});
        Click(Get(w,"Projects"));
        Act(Get(w,"New project"),"New project",p=>Entry(p).Text="Client website");
        Click(Get(w,"Projects"));
        db=vault.Read();
        Require(db.ChildrenOf("Development").Count()==2 && !db.ChildrenOf(null).Contains("Portfolio"),"hierarchy");
        Capture(w,"portfolio-grid");
        Environment.SetEnvironmentVariable("PLYFINCH_PROJECT_LOG",log);
        try{
            Click(Get(w,"Start coding"));await Idle();
            for(int i=0;i<100 && Directory.GetFiles(log).Length<2;i++)await Task.Delay(100);
            Require(File.ReadAllLines(Path.Combine(log,"Code.exe.log")).Single()==folder,"literal editor argument");
            Require(File.ReadAllLines(Path.Combine(log,"Spotify.exe.log")).Length==0,"music received a project folder");
            Require(vault.Read().Sessions.Count==0,"launch created a snapshot");
            var testVault=new Vault(Path.Combine(root,"tray-worker"));
            var state=vault.Read();
            state.WorkspaceKeys["Portfolio"]=chord!;
            testVault.Write(state);
            foreach(var f in Directory.GetFiles(log))File.Delete(f);
            Require(!await MainWindow.LaunchFromTray(testVault,0x750-1),"unassigned tray shortcut");
            Require(await MainWindow.LaunchFromTray(testVault,0x750),"tray launch failed");
            for(int i=0;i<100 && Directory.GetFiles(log).Length<2;i++)await Task.Delay(100);
            Require(File.ReadAllLines(Path.Combine(log,"Code.exe.log")).Single()==folder &&
                File.ReadAllLines(Path.Combine(log,"Spotify.exe.log")).Length==0,"tray arguments");
            state.Interrupted=Guid.NewGuid();
            testVault.Write(state);
            Require(!await MainWindow.LaunchFromTray(testVault,0x750),"recovery shortcut should pause");
            Console.WriteLine("PASS headless project launch and recovery guard");
        }finally{Environment.SetEnvironmentVariable("PLYFINCH_PROJECT_LOG",null);}
        Console.WriteLine("PASS independent project grid, custom button, VS Code folder and Spotify test processes");
        Click(Get(w,"Workspace details"));
        Act(Get(w,"Edit"),"Edit workspace",p=>Entry(p).Text="Engineering");
        Require(vault.Read().ChildrenOf("Engineering").Count()==2,"rename orphaned projects");
        Click(Get(w,"Workspaces"));
        Act(Get(w,"Delete workspace"),"Delete workspace?",_=>{});
        db=vault.Read();
        Require(db.ChildrenOf(null).Contains("Portfolio") && db.Extras["Portfolio"].Count==2,"parent removal lost projects");
        var blank=new Vault(Path.Combine(root,"blank"));
        var second=Dashboard(blank);
        second.Show();
        await Task.Delay(200);
        Click(Get(second,"Skip scan"));Click(Get(second,"Skip startup"));
        Act(Get(second,"New workspace"),"New workspace",p=>Entry(p).Text="Manual");
        Require(reads==1 && blank.Read().SetupComplete && blank.Read().Profiles.ContainsKey("Manual") && blank.Read().Catalog.Count==0,"skip blocked manual creation");
        Console.WriteLine("PASS rename, safe parent deletion and manual setup without a scan");
        second.Close();
        var isolated=new Vault(Path.Combine(root,"hotkeys"));
        var hot=new Library{SetupComplete=true,ReduceMotion=true,Shortcut="Off"};
        hot.WorkspaceKeys["Default"]=chord!;
        isolated.Write(hot);
        var target=Dashboard(isolated);
        target.ShowInTaskbar=true;
        target.Show();
        await Task.Delay(300);
        var window=new WindowInteropHelper(target).Handle;
        PostMessageW(window,0x312,0x510,(nint)((chord!.Key<<16)|chord.Modifiers));
        await Task.Delay(350);
        Require(((TextBlock)target.FindName("Heading")).Text=="Launch items","Windows hotkey did not route to assigned workspace");
        Click(Get(target,"Details"));
        Click(Get(target,"Remove shortcut"));
        Require(isolated.Read().WorkspaceKeys.Count==0,"hotkey removal not persisted");
        Act(Get(target,"Set shortcut"),"Launch shortcut",p=>Capture(p,"keyboard-shortcut"),false);
        Console.WriteLine("PASS registered global workspace key, dispatch, rename, removal and invalid combinations");
        target.Close();w.Close();
    }
}
