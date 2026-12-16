using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Checkpoint;

public partial class MainWindow
{
    void InspectProfile(string name)
    {
        if(Shade.Child!=null || busy)return;
        try{
            var latest=db.Sessions.FirstOrDefault(s=>s.Profile==name);
            var panel=new ProfilePanel(name,ProfileSymbol(name),db.Profiles[name],db.ProfileLabels.GetValueOrDefault(name),
                latest,vault,Available,db.Active,db.Extras.GetValueOrDefault(name));
            var focus=Keyboard.FocusedElement;
            void Dismiss(string action){
                panel.Release();
                Shade.Child=null;
                Shade.Visibility=Visibility.Collapsed;
                metricsTimer.Start();
                if(focus!=null)Keyboard.Focus(focus);
                switch(action){
                    case "edit":ProfileEditor(name);break;
                    case "apply":ApplyProfile(name);break;
                    case "restore" when latest!=null:ConfirmRestore(latest);break;
                }
            }
            panel.Request=Dismiss;
            metricsTimer.Stop();
            Shade.Child=panel;
            Shade.Visibility=Visibility.Visible;
            panel.Open(MotionEnabled);
        }catch(Exception ex){
            Shade.Child=null;
            Shade.Visibility=Visibility.Collapsed;
            metricsTimer.Start();
            Alert("Could not open this workspace.\n"+ex.Message);
        }
    }
}

public partial class ProfilePanel : UserControl
{
    static readonly (string Name,string Icon,string Ink)[] Groups=[
        ("All items","layers","#FF9968"),("Applications","monitor","#BBA7FF"),
        ("Folders","folder-open","#F8CA78"),("Browsers","globe","#76BFFF"),
        ("Background","refresh-cw","#77DBBD")];
    static Brush[] Inks=Groups.Select(g=>Symbols.Tint(g.Ink)).ToArray();
    static Brush[] Backs=Groups.Select(g=>Symbols.Tint(g.Ink,25)).ToArray();
    static Brush Quiet=>Palette.Get("Muted");
    internal static void RefreshPalette(){
        Inks=Groups.Select(g=>Symbols.Tint(g.Ink)).ToArray();
        Backs=Groups.Select(g=>Symbols.Tint(g.Ink,25)).ToArray();
    }
    sealed record Detail(int Category,string Name,string Info,string Tag,bool Running=false)
    {
        public Geometry Glyph=>Symbols.GeometryFor(Groups[Category].Icon);
        public Brush Ink=>Inks[Category];
        public Brush Back=>Backs[Category];
        public Brush TagColor=>Running?Inks[4]:Quiet;
    }
    readonly Vault vault;
    readonly Session? header;
    readonly Dictionary<string,Target> live;
    readonly string accent;
    readonly List<Detail> selection=[];
    readonly List<Button> filters=[];
    readonly List<TextBlock> counts=[];
    readonly Button selectionButton,latestButton;
    readonly HashSet<string> keys;
    List<Target>? saved;
    List<Detail>? savedRows;
    List<Detail>? tabs;
    bool showLatest;
    int category;
    public Action<string>? Request {get;set;}

    public ProfilePanel(string name,string icon,List<string> profileKeys,ProfileLabel[]? labels,Session? latest,Vault storage,
        List<Target> running,Guid? active,List<Target>? pins=null)
    {
        InitializeComponent();
        keys=new(profileKeys,StringComparer.OrdinalIgnoreCase);
        vault=storage;header=latest;
        live=new(StringComparer.OrdinalIgnoreCase);
        foreach(var t in running)live[t.Key]=t;
        accent=Symbols.ColorOf(icon);
        ProfileTitle.Text=name;ProfileTitle.ToolTip=name;
        AutomationProperties.SetName(this,name+" workspace contents");
        DrawHeader(icon);
        Dismiss.Content=Symbols.Draw("x",18);
        Dismiss.Click+=(_,_)=>Request?.Invoke("close");
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Request?.Invoke("close");}};
        MouseLeftButtonDown+=(_,e)=>e.Handled=true;
        SearchIcon.Children.Add(Symbols.Draw("search",15,"#AAABBE"));
        EmptyIcon.Children.Add(Symbols.Tile("layers",accent,50));

        var known=new Dictionary<string,Target>(StringComparer.OrdinalIgnoreCase);
        if(latest!=null && (labels==null || labels.Length!=profileKeys.Count))
            foreach(var item in SavedItems())known[item.Key]=item;
        for(int i=0;i<profileKeys.Count;i++){
            string key=profileKeys[i];
            var label=labels?.Length==profileKeys.Count?labels[i]:null;
            var match=known.GetValueOrDefault(key)??live.GetValueOrDefault(key);
            string kind=label?.Kind??match?.Kind??(Guid.TryParse(key,out _)?"Browser":
                key.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?"App":"Folder");
            string title=label?.Name??match?.Name??(kind=="Browser"?"Chrome · "+key[..Math.Min(6,key.Length)]:
                Path.GetFileNameWithoutExtension(key.TrimEnd('\\')));
            selection.Add(Describe(key,title,kind,label?.Startup??match?.Startup??false,match?.Tabs??0));
        }
        foreach(var pin in pins??[]){
            if(keys.Contains(pin.Key))continue;
            var detail=Describe(pin.Key,pin.Name,pin.Kind,false,0);
            selection.Add(detail with {Info=pin.ProjectPath??pin.Folder??pin.Path,Tag=detail.Running?detail.Tag:"Pinned"});
        }
        int connected=selection.Count(r=>r.Running);
        Subtitle.Text=$"{selection.Count} selected   ·   {connected} running"+
            (latest==null?"   ·   No snapshots yet":$"   ·   Last saved {latest.Created:dd MMM, h:mm tt}");
        for(int i=0;i<Groups.Length;i++){
            int index=i;
            var item=MainWindow.ButtonFor("","",()=>SelectCategory(index),quiet:true);
            item.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            item.Height=44;item.Padding=new Thickness(10,0,10,0);item.Margin=new Thickness(0,0,0,5);
            AutomationProperties.SetName(item,Groups[i].Name);
            if(i==3)item.ToolTip="Browser profiles · Open to browse saved tabs";
            var row=new DockPanel();
            var total=new TextBlock{FontSize=12,VerticalAlignment=VerticalAlignment.Center};
            counts.Add(total);
            DockPanel.SetDock(total,Dock.Right);row.Children.Add(total);
            row.Children.Add(Symbols.Draw(Groups[i].Icon,16,Groups[i].Ink));
            row.Children.Add(new TextBlock{Text=Groups[i].Name,FontSize=13,Margin=new Thickness(8,0,3,0),VerticalAlignment=VerticalAlignment.Center});
            item.Content=row;
            filters.Add(item);Categories.Children.Add(item);
        }
        Button Source(string caption,bool isLatest){
            var b=MainWindow.ButtonFor(caption,"",()=>SwitchSource(isLatest));
            b.Padding=new Thickness(12,7,12,7);b.FontSize=13;b.Height=34;
            Sources.Children.Add(b);return b;
        }
        selectionButton=Source("Selection",false);
        latestButton=Source("Latest snapshot",true);
        latestButton.IsEnabled=latest!=null;
        latestButton.ToolTip=latest?.Name??"Save a snapshot to see it here";
        ToolTipService.SetShowOnDisabled(latestButton,true);
        Search.TextChanged+=(_,_)=>ShowRows();
        var edit=MainWindow.ButtonFor("Edit workspace","pencil",()=>Request?.Invoke("edit"),quiet:true);
        edit.Foreground=Quiet;
        LeftAction.Children.Add(edit);
        var apply=MainWindow.ButtonFor(keys.Count==0?"Choose apps":"Apply","",()=>Request?.Invoke("apply"),primary:latest==null);
        apply.ToolTip="Check matching running items in Running apps";
        Buttons.Children.Add(apply);
        if(latest!=null){
            var restore=MainWindow.ButtonFor("Restore latest","rotate-ccw",()=>Request?.Invoke("restore"),true);
            restore.IsEnabled=active==null||active==latest.Id;
            restore.Margin=new Thickness(10,0,0,0);
            Buttons.Children.Add(restore);
        }
        SwitchSource(keys.Count==0 && latest!=null);
    }
    List<Target> SavedItems(){
        if(saved!=null)return saved;
        if(header==null)return [];
        try{return saved=vault.Load(header).Items;}
        catch(Exception e) when(e is IOException or JsonException or System.Security.Cryptography.CryptographicException or UnauthorizedAccessException){
            readFailure=true;return saved=[];
        }
    }
    bool readFailure;
    Detail Describe(string key,string title,string kind,bool startup,int count){
        int group=kind switch{"Folder"=>2,"Browser"=>3,"Background"=>4,_=>1};
        bool isLive=live.ContainsKey(key);
        var tag=isLive?(group==3?"Connected":group==2?"Open":"Running"):group==3?"Offline":"Closed";
        var info=group==3?(count>0?$"{count} saved tabs":"Browser profile"):
            (startup?"Startup   ·   ":"")+key;
        return new(group,string.IsNullOrWhiteSpace(title)?key:title,info,tag,isLive);
    }
    void SwitchSource(bool latest){
        showLatest=latest;
        if(latest)savedRows??=SavedItems().Select(t=>Describe(t.Key,t.Name,t.Kind,t.Startup,t.Tabs)).ToList();
        tabs=null;
        Search.Clear();
        selectionButton.Background=latest?Brushes.Transparent:Symbols.Tint("#31323F");
        latestButton.Background=latest?Symbols.Tint("#31323F"):Brushes.Transparent;
        selectionButton.Foreground=latest?Quiet:Palette.Get("Text");
        latestButton.Foreground=latest?Palette.Get("Text"):Quiet;
        SelectCategory(0);
    }
    List<Detail> Current=>showLatest?savedRows!:selection;
    void SelectCategory(int index){
        category=index;
        for(int i=0;i<Groups.Length;i++){
            int count=i==0?Current.Count:Current.Count(r=>r.Category==i);
            var b=filters[i];
            b.Background=i==index?Symbols.Tint(accent,31):Brushes.Transparent;
            b.Foreground=i==index?Symbols.Tint(accent):Symbols.Tint("#D0D0DF");
            counts[i].Text=count.ToString();
            counts[i].Foreground=i==index?b.Foreground:Quiet;
            AutomationProperties.SetItemStatus(b,i==index?"Selected":"");
        }
        Hint.Text=category==3?"Search tabs":"Search items";
        if(Search.Text!="")Search.Clear();else ShowRows();
    }
    List<Detail> TabRows(){
        if(tabs!=null)return tabs;
        tabs=[];
        if(!Current.Any(r=>r.Category==3))return tabs;
        foreach(var browser in SavedItems().Where(t=>t.Browser && (showLatest||keys.Contains(t.Key)))){
            if(browser.Snapshot is not {} snapshot)continue;
            int number=0;
            foreach(var w in snapshot.GetProperty("windows").EnumerateArray()){
                number++;
                var groups=new Dictionary<int,string>();
                if(w.TryGetProperty("groups",out var data))
                    foreach(var g in data.EnumerateArray())
                        if(g.TryGetProperty("title",out var title) && !string.IsNullOrEmpty(title.GetString()))
                            groups[g.GetProperty("id").GetInt32()]=title.GetString()!;
                foreach(var t in w.GetProperty("tabs").EnumerateArray()){
                    var url=t.GetProperty("url").GetString()??"";
                    var group=t.TryGetProperty("group",out var id)?groups.GetValueOrDefault(id.GetInt32()):null;
                    var pinned=t.TryGetProperty("pinned",out var pin) && pin.GetBoolean();
                    tabs.Add(new(3,url,browser.Name+"   ·   Window "+number+(group==null?"":"   ·   "+group),pinned?"Pinned":"Saved"));
                }
            }
        }
        return tabs;
    }
    void ShowRows(){
        var term=Search.Text.Trim();
        Hint.Visibility=term.Length==0?Visibility.Visible:Visibility.Collapsed;
        bool chrome=category==3;
        var source=chrome?TabRows():Current;
        bool savedTabs=chrome && source.Count!=0;
        if(chrome&&!savedTabs)source=Current;
        var rows=term.Length==0 && (savedTabs||category==0)?source:source.Where(r=>(category==0||category==r.Category) && (term.Length==0 ||
            r.Name.Contains(term,StringComparison.OrdinalIgnoreCase)||r.Info.Contains(term,StringComparison.OrdinalIgnoreCase))).ToList();
        Results.ItemsSource=rows;
        if(rows.Count>0)Results.ScrollIntoView(rows[0]);
        string context=savedTabs?"Saved tabs from "+header!.Name:showLatest?header!.Name+"   ·   "+header.Created.ToString("dd MMM, h:mm tt"):"Saved selection";
        ListInfo.Text=readFailure?"Session unavailable. Showing saved selection where possible.":$"{context}   ·   {rows.Count} result{(rows.Count==1?"":"s")}";
        ListInfo.ToolTip=ListInfo.Text;
        Empty.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        EmptyTitle.Text=term!=""?"No matches":Current.Count==0?"Your workspace is empty":"Nothing in this category";
        EmptyHelp.Text=term!=""?"Try another name or path.":Current.Count==0?"Choose apps in Running apps, then click Update workspace.":"Choose another category to explore this workspace.";
    }
}
