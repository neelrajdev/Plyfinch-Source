using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Checkpoint;

// A visible, per-user Windows Startup shortcut. Registration is independent of the library.
public sealed class LoginShortcut(string folder,string dashboard,string helper)
{
    public static LoginShortcut Current=>new(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.ProcessPath!,Bridge.Helper);
    string Link{
        get{
            using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Plyfinch\Installer");
            bool installed=key?.GetValue("Location") is string directory &&
                string.Equals(Path.TrimEndingDirectorySeparator(directory),Path.GetDirectoryName(dashboard),StringComparison.OrdinalIgnoreCase);
            return Path.Combine(folder,installed?"Plyfinch installed at sign-in.lnk":"Plyfinch at sign-in.lnk");
        }
    }
    public string Mode {
        get {
            if(string.IsNullOrWhiteSpace(folder) || !File.Exists(Link))return "Off";
            try{
                string state="Other";
                WithShortcut(link=>{
                    var target=(string)link.TargetPath;
                    if(target.Equals(helper,StringComparison.OrdinalIgnoreCase) && link.Arguments=="--startup")state="Tray";
                    if(target.Equals(dashboard,StringComparison.OrdinalIgnoreCase) && link.Arguments=="")state="Dashboard";
                });
                return state;
            }catch{return "Other";}
        }
    }
    void WithShortcut(Action<dynamic> use){
        object? shell=null,shortcut=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            shortcut=((dynamic)shell!).CreateShortcut(Link);
            use(shortcut!);
        }finally{
            if(shortcut!=null)Marshal.ReleaseComObject(shortcut);
            if(shell!=null)Marshal.ReleaseComObject(shell);
        }
    }
    public void Set(string mode){
        if(mode!="Off" && Directory.Exists(folder)){
            foreach(var other in new[]{"Plyfinch at sign-in.lnk","Plyfinch installed at sign-in.lnk"}.Select(file=>Path.Combine(folder,file)))
                if(other!=Link && File.Exists(other))throw new IOException("Turn off startup in your other copy of Plyfinch first.");
        }
        if(!Path.IsPathFullyQualified(folder))throw new IOException("The Windows Startup folder is unavailable.");
        if(Mode=="Other")throw new IOException("Another copy owns this shortcut. Check the Windows Startup folder.");
        if(mode=="Off"){if(File.Exists(Link))File.Delete(Link);return;}
        var target=mode=="Tray"?helper:dashboard;
        if(!File.Exists(target))throw new IOException("The app files are missing. Check your installation.");
        Directory.CreateDirectory(folder);
        WithShortcut(link=>{
            link.TargetPath=target;
            link.Arguments=mode=="Tray"?"--startup":"";
            link.WorkingDirectory=Path.GetDirectoryName(dashboard);
            link.IconLocation=dashboard+",0";
            link.Description="Plyfinch workspace manager";
            link.Save();
        });
        if(Mode!=mode)throw new IOException("Windows could not save the startup shortcut.");
    }
}

public partial class MainWindow
{
    const string ScanScope="Plyfinch checks Start menu shortcuts, Windows app registrations and common installation paths. Windows will ask to run a read-only PowerShell check as administrator to verify executable files and app locations. Decline to use standard discovery only. Results stay encrypted on this PC.";
    bool onboarding;
    string discoveryReport="";
    void Welcome(bool startup){
        Mode.Text=startup?"Get started   /   2 of 2":"Get started   /   1 of 2";
        TitleLine.Text=startup?"Ready at sign-in?":"Welcome to Plyfinch";
        Description.Text=startup?"Choose how Plyfinch starts. Your workspaces launch only when you ask.":"Group your apps into workspaces and give every project its own setup.";
        if(!startup){
            Paragraph("Find your installed apps?",ScanScope);
            Card("Discover apps","Create suggested workspaces such as Development for VS Code. Review and edit them afterwards.",
                ButtonFor("Discover my apps","sparkles",()=>Discover(true),true));
            Card("Set up manually","Start with a blank workspace and choose apps yourself. You can run discovery later in Settings.",
                ButtonFor("Skip scan","arrow-right",()=>Render(16)));
        }else{
            Paragraph("Start Plyfinch with Windows?",(discoveryReport==""?"":discoveryReport+"\n")+
                "This adds a shortcut to your Windows Startup folder. Change it at any time in Settings.");
            Card("Start in the tray","Use the lightweight icon only. Open it for your dashboard, shortcuts and automations.",
                ButtonFor("Enable tray","power",()=>FinishWelcome("Tray"),true));
            Card("Open the dashboard","Show the full app when you sign in.",ButtonFor("Enable dashboard","monitor",()=>FinishWelcome("Dashboard")));
            Card("Open manually","Keep startup unchanged. You can still launch every workspace.",ButtonFor("Skip startup","arrow-right",()=>FinishWelcome(null)));
        }
    }

    bool SetLogin(string mode){
        try{LoginShortcut.Current.Set(mode);return true;}
        catch(Exception ex){Alert("Could not change Windows startup.\n"+ex.Message);return false;}
    }
    void FinishWelcome(string? mode){
        if(mode!=null && !SetLogin(mode))return;
        if(!EditLibrary(next=>next.SetupComplete=true))return;
        onboarding=false;
        SidebarSlot.IsEnabled=true;
        notice=discoveryReport;
        Render(5);
        StartRules();
        StartTools();
    }
    void Discover(bool first){
        if(!first && !Ask(new Prompt("Discover installed apps?",ScanScope+
            "\n\nThis refreshes your dropdown and creates missing suggestions. Existing workspaces and manually added apps stay unchanged.",
            "Discover apps","sparkles")))return;
        _=Run("Finding apps…",async ()=>{
            ShowProgress("Finding your apps","Checking Windows app registrations and Start menu shortcuts.");
            var found=await Task.Run(discoverApps);
            ShowProgress("Verifying app locations","Approve Windows PowerShell for a second check, or decline to keep standard results.");
            var report=await Task.Run(()=>verifyApps(found));
            HideProgress();
            pickerLogos.Clear();
            int count=0;
            if(!EditLibrary(next=>count=AppDiscovery.Suggest(next,report.Apps)))return;
            discoveryReport=$"{db.Catalog.Count} apps found   ·   {count} new workspace{(count==1?"":"s")}. "+report.Summary;
            if(first)Render(16);
            else{notice=discoveryReport;Render(page==10?10:5);}
        });
    }
    void DiscoverySettings(){
        Paragraph("App discovery and startup","Both are optional. Launch your workspaces manually with either setting off.");
        Card("Available apps",$"{db.Catalog.Count} discovered  ·  {db.ManualApps.Count} added manually. Refresh only when you choose.",
            ButtonFor("Discover apps","search",()=>Discover(false)));
        if(db.Catalog.Count>0)Card("Forget discovered apps","Remove the cached list. Your workspaces and their launch items stay intact.",
            ButtonFor("Forget list","trash-2",()=>{if(EditLibrary(next=>next.Catalog=[]))Render(8);}));
        var active=LoginShortcut.Current.Mode;
        Button Option(string label,string mode){
            var button=ButtonFor(label,"",()=>{if(SetLogin(mode))Render(8);},active==mode);
            button.Padding=new Thickness(10,9,10,9);
            AutomationProperties.SetItemStatus(button,active==mode?"Selected":"");
            return button;
        }
        Card("Start with Windows",active=="Other"?"A different installation owns this startup shortcut.":
            "Tray keeps only the icon running until you open the dashboard. Neither option launches a workspace.",
            Option("Off","Off"),Option("Tray","Tray"),Option("Dashboard","Dashboard"));
    }
}
