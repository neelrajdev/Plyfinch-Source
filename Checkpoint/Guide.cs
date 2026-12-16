using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Checkpoint;
public partial class MainWindow
{
    record GuideTopic(string Name,string Destination,int Page,(string Button,string Help)[] Steps);
    static readonly GuideTopic[] Topics=[
        new("Start here","Running apps",0,[
            ("Discover apps or skip","Allow a one-time check of Windows shortcuts and app registrations to suggest workspaces. Skip to set up manually. Settings lets you refresh or forget the discovered list."),
            ("Check app locations","Discovery asks Windows to run a read-only PowerShell check. Confirmed means a registration matches. File only means an executable was found without a matching App Paths entry. Review a path conflict before adding the app. This does not check publisher trust."),
            ("Start with Windows","Choose Off, Tray or Dashboard in Settings. Tray loads the icon only. Open it to run automations or use Quick actions. Applications launch separately."),
            ("Save your first setup","Open a few apps. Go to Running apps, click Refresh and check what you want to bring back. Use Save workspace or Update workspace to remember your checklist."),
            ("Save snapshot","Capture the checked apps, folders and connected tabs at this moment. Everything stays open. If asked to update a workspace, leave that option off for a separate snapshot."),
            ("Save desktop","Select all available items for review. Uncheck private items and click Save snapshot to finish. Save documents and web forms separately."),
            ("Resume or choose items","Resume requests the latest saved setup. Choose items opens a list so you can restore only part of it."),
            ("Quick actions","Search for a workspace or recent snapshot. Press Ctrl + Shift + Space while the dashboard runs. Change the shortcut in Settings.")]),
        new("Workspaces","Workspaces",2,[
            ("New workspace or Templates","Give a routine a name and icon, or use a template to suggest matching running apps. Review the selection before you create it."),
            ("Apply and Update workspace","Apply checks matching running items. Change the checkmarks and click Update workspace to replace the saved selection. Add a snapshot to capture browser tabs."),
            ("Workspace shortcuts","Open workspace details using the sliders or click a project card. Choose Set shortcut, then press Ctrl + Alt or Ctrl + Shift and a letter or number. Save it. Open Settings for the list. Keys work in the dashboard and sign-in tray. Gaming mode pauses them."),
            ("Projects","Select a main workspace to see its projects. Choose New project, give it a unique name, then add apps. Each project launches independently. Deleting a main workspace keeps its projects as separate workspaces."),
            ("Choose an app","Search the dropdown or use Browse for app. Select VS Code, choose Open with folder and pick Portfolio. Add Spotify with Add app. Changes save immediately."),
            ("Launch and Switch","Launch opens just this setup without closing apps or making a snapshot. Change the label, icon and color from the palette in details. Switch workspace previews a handoff and can save and close previous apps."),
            ("Details and launch items","Use the pencil on Home for colors, notes and launch items. Manage adds apps, files, folders, VS Code projects or Windows Terminal directories, even when closed."),
            ("List, grid and cards","Use the layout buttons to switch views. Use the list icon to compare a workspace with its latest snapshot. Drag Home cards to reorder."),
            ("Edit and delete","Use the pencil in Workspaces to rename a workspace. The trash button removes the workspace, shortcuts and linked rules. Snapshots stay in History.")]),
        new("History","History",1,[
            ("Choose items and Note","The list icon opens a snapshot. Add a reminder with Note. Use Clear, Select all or Select window, then check the apps, folders or browser groups you need."),
            ("Restore and Restore selected","Restore requests the full snapshot. Restore selected requests only checked items. Window placement is approximate, especially on another monitor."),
            ("Pencil and layers","The pencil renames a snapshot. On standalone saves, the layers icon makes a reusable workspace from its contents."),
            ("Delete snapshot and Delete all","The bin deletes one snapshot. Delete all permanently removes manual and automatic snapshots across every page, including switch undo. Both ask first. Workspaces and open apps remain.")]),
        new("Automations","Automations",6,[
            ("New rule or Set up","Start with an empty rule or use a suggestion. Plyfinch must stay open. Rules pause during gaming mode."),
            ("When → App starts or App exits","Choose app selects a Windows .exe to watch without launching it. For example, watch your editor start and choose Suggest Development after creating that workspace."),
            ("When → Weekdays or Meeting","Enter 18:00 for a weekday backup. For a meeting, type the local date and time in YYYY-MM-DD HH:mm format. The rule runs once, five minutes early. Calendar access is unnecessary."),
            ("Then → Save snapshot","Choose this for a hands-free local backup of the checked items. Apps stay open. Set retention in Settings."),
            ("Then → Suggest or Offer previous desktop","A suggestion asks before switching. Offer previous desktop uses the snapshot from your last switch. Suggestions wait for focus and expire after 15 minutes."),
            ("Save rule, On and Off","Save rule enables the new rule. Use On or Off to pause or resume it, the pencil to change it and the trash button to remove it.")]),
        new("Browsers","Browsers",3,[
            ("Enable and Open folder","Choose your browser and enable its local connection. Open folder shows the extension files. Keep Plyfinch in this location."),
            ("Chrome and Microsoft Edge","Open chrome://extensions or edge://extensions. Enable Developer mode, select Load unpacked and choose the Chrome folder. Reload the extension after an upgrade."),
            ("Firefox","Visit about:debugging#/runtime/this-firefox, select Load Temporary Add-on and choose Firefox/manifest.json. Repeat after each browser restart."),
            ("Connect and test","Close the extensions page. Open two normal sites, click the Plyfinch extension and check the profile in Running apps. Save a snapshot and review its tabs in History. Repeat for each browser profile."),
            ("Privacy and disconnect","Private windows are excluded. Unsupported pages and local files can block capture. URLs may contain personal information. Use Disable, then remove the extension in that browser.")]),
        new("Gaming","Running apps",0,[
            ("Start gaming","Save documents and drafts first. Plyfinch saves a recovery snapshot and requests closure of checked items. Answer any save prompts. Tray apps can stay running."),
            ("View saved items and Check again","Check again compares PowerShell and Windows process readings for the selected executable paths. Separately named services and helpers are outside this check. Quit stubborn apps from their tray menus."),
            ("Minimize to tray or Quit to play","Minimize to tray releases the dashboard. Click the Plyfinch icon to return. Quit to play exits Plyfinch completely. Reopen it and reconnect your browser before restoring."),
            ("Restore workspace or End mode","Restore workspace reopens the saved setup. End mode keeps the snapshot in History and leaves everything as it is.")]),
        new("Preferences","Settings",8,[
            ("Sidebar","Press Ctrl+B to switch layouts. Hover over an icon to see its name. The last button in the dock expands the sidebar. Use the button next to the logo to collapse it. Your choice is saved on this PC."),
            ("Choose theme and Import theme","Pick a landscape and move your pointer over the Home banner. Reduce motion keeps it still. Import a Plyfinch JSON theme and choose Restart now or Later. A restart reloads your saved selection. Save any changed checkmarks first."),
            ("Compact view and Reduce motion","Compact view shortens banners. Reduce motion stops transition effects, meter animation and the progress spinner. Status text stays visible."),
            ("Automatic snapshots and retention","Click to cycle between Off, 15, 30 and 60 minutes. Keep automatic snapshots cycles between 10, 25 and 50. Older automatic saves expire on the next automatic save."),
            ("Save before Windows sign-out","Attempts to capture checked apps and folders from the last scan. It excludes browser tabs. Save a manual snapshot before restarting."),
            ("Local summaries and Insights","See local activity counts and the largest apps from your last scan. Rescan refreshes the memory readings. Shared memory can appear more than once."),
            ("Open folder","Shows encrypted local files. To back up, close Plyfinch and copy the index and sessions folder together. They depend on this Windows account.")])
    ];
    int guideTopic;
    void OpenGuide(int topic){guideTopic=topic;Render(13);}
    void Guide(){
        var topic=Topics[guideTopic];
        Add(Tools,ButtonFor("Open "+topic.Destination,"arrow-up-right",()=>Render(topic.Page),true));
        var tabs=new WrapPanel();
        for(int i=0;i<Topics.Length;i++){
            int index=i;
            var b=ButtonFor(Topics[i].Name,"",()=>OpenGuide(index),quiet:true);
            b.FontSize=13;b.Padding=new Thickness(8,7,8,7);b.Margin=new Thickness(0,0,4,5);
            b.Foreground=Paint(i==guideTopic?Accent:Muted);
            if(i==guideTopic)b.Background=Palette.Get("Selected");
            tabs.Children.Add(b);
        }
        Rows.Children.Add(tabs);
        var banner=new Grid{Height=69,Margin=new Thickness(0,9,0,12),Background=Paint(Panel),IsHitTestVisible=false};
        banner.SizeChanged+=(_,e)=>banner.Clip=new RectangleGeometry(new Rect(e.NewSize),10,10);
        var view=new Grid{HorizontalAlignment=HorizontalAlignment.Right,Width=385};
        view.Children.Add(new Border{Background=Sky.Fill});
        view.Children.Add(new Border{Background=Shore.Fill});
        view.OpacityMask=new LinearGradientBrush(Colors.Transparent,Colors.Black,0){
            GradientStops={new GradientStop(Colors.Black,.63)}};
        banner.Children.Add(view);
        var title=Label(topic.Name,18,Light,true);
        title.Margin=new Thickness(17,0,0,0);banner.Children.Add(title);
        Rows.Children.Add(banner);
        foreach(var step in topic.Steps)Card(step.Button,step.Help);
    }
}
