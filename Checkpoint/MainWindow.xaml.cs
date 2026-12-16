using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;

namespace Checkpoint;

public partial class MainWindow : Window
{
    readonly Vault vault;
    Library db;
    readonly Bridge bridge=new();
    readonly HashSet<string> selected=new(StringComparer.OrdinalIgnoreCase);
    readonly List<Button> nav=[];
    List<Target> apps=[];
    int page,filter;
    bool busy;
    string search="";
    static SolidColorBrush Paint(string color)=>Palette.Resolve(color);
    const string Light="#F5F4FB",Muted="#A9ABBF",Accent="#FF9666",Panel="#1B1C25";
    static readonly FontFamily Glyphs=new("Segoe Fluent Icons, Segoe MDL2 Assets");
    static TextBlock Label(string text,double size=14,string color=Light,bool bold=false)=>new(){
        Text=text,FontSize=size,Foreground=Paint(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    internal static Button ButtonFor(string title,string icon,Action action,bool primary=false,bool quiet=false)
    {
        var stack=new StackPanel{Orientation=Orientation.Horizontal};
        if(icon!=""){
            FrameworkElement glyph=icon.Length==1 && icon!="x" ? new TextBlock{Text=icon,FontSize=16,FontFamily=Glyphs}:Symbols.Draw(icon,17);
            glyph.VerticalAlignment=VerticalAlignment.Center;
            glyph.Margin=new Thickness(0,0,title.Length>0?9:0,0);
            stack.Children.Add(glyph);
        }
        if(title.Length>0)stack.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center});
        var b=new Button{Content=stack};
        if(primary){b.Background=Paint(Accent);b.Foreground=Paint("#241613");b.Padding=new Thickness(20,12,20,12);}
        else if(quiet)b.Background=Brushes.Transparent;
        b.Click+=(_,_)=>action();
        AutomationProperties.SetName(b,title);
        return b;
    }
    static void Add(Panel panel,FrameworkElement el,double gap=8){
        if(panel.Children.Count>0)el.Margin=new Thickness(gap,0,0,0);
        panel.Children.Add(el);
    }
    static string SizeOf(long n)=>n>=1073741824?$"{n/1073741824d:0.0} GB":$"{n/1048576d:0} MB";
    readonly Func<List<AppChoice>> discoverApps;
    readonly Func<List<AppChoice>,Task<DiscoveryResult>> verifyApps;
    public MainWindow(Vault? storage=null,bool showWelcome=true,Func<List<AppChoice>>? discovery=null,
        Func<List<AppChoice>,Task<DiscoveryResult>>? verification=null)
    {
        InitializeComponent();
        vault=storage??new(Vault.Home);
        db=vault.Read();
        onboarding=showWelcome && !db.SetupComplete && db.Active==null && db.Interrupted==null;
        discoverApps=discovery??AppDiscovery.Read;
        verifyApps=verification??(found=>AppVerification.Check(found));
        var initialScan=onboarding || db.SetupComplete && db.Pending==null && db.Profiles.Values.All(keys=>keys.Count==0)
            ?null:Task.Run(Desktop.Scan);
        ApplyTheme();
        Hero.MouseMove+=TrackLandscape;
        Hero.MouseLeave+=(_,_)=>ShiftLandscape(0);
        if(db.HasProfile)selected.UnionWith(db.Profiles[db.Current]);
        InitializeSidebar();
        foreach(var (name,glyph,action) in new (string,string,Action)[]{
            ("Minimize","\uE921",()=>WindowState=WindowState.Minimized),
            ("Maximize or restore","\uE922",()=>WindowState=WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal),
            ("Close","\uE8BB",CloseAnimated)}){
            var b=ButtonFor("",glyph,action,quiet:true);
            b.Width=46;b.ToolTip=name;b.Padding=new Thickness(0);
            ((TextBlock)((StackPanel)b.Content).Children[0]).FontSize=11;
            AutomationProperties.SetName(b,name);
            Caption.Children.Add(b);
        }
        StateChanged+=OnStateChanged;
        Shade.MouseLeftButtonDown+=(_,e)=>{
            if(Shade.Child is ProfilePanel panel && e.OriginalSource==Shade){
                e.Handled=true;
                panel.Request?.Invoke("close");
            }else if(e.OriginalSource==Shade && Shade.Child is Border){
                Shade.Child=null;Shade.Visibility=Visibility.Collapsed;e.Handled=true;
            }
        };
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        metricsTimer.Tick+=(_,_)=>Metrics();
        metricsTimer.Start();
        Metrics();
        bridge.Changed+=()=>Dispatcher.InvokeAsync(()=>{ if(!onboarding && !busy && (page==0 || page==3))Render(page); });
        _=Task.Run(bridge.Listen);
        Loaded+=(_,_)=>{
            ResumeDashboard(initialScan);
            if(!onboarding){StartRules();StartTools();}
        };
    }
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint hwnd,int attribute,in int value,int size);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;

        const int cornerPreference=33,round=2,borderColor=34,noBorder=-2;
        var hwnd=new WindowInteropHelper(this).Handle;
        if(DwmSetWindowAttribute(hwnd,cornerPreference,round,sizeof(int))!=0)return;

        // A nonzero glass frame lets DWM blend the edge. With zero glass WPF
        // installs a binary window region, which leaves a staircase at each corner.
        WindowChrome.GetWindowChrome(this).GlassFrameThickness=new Thickness(1);
        DwmSetWindowAttribute(hwnd,borderColor,noBorder,sizeof(int));
    }
    async Task RefreshApps(Task<List<Target>>? scan=null)
    {
        if(busy)return;
        await Run("Checking running apps…",async ()=>{
            apps=await (scan??Task.Run(Desktop.Scan));
            Render(scan!=null && db.Pending==null?5:0);
        });
    }
    async Task Run(string message,Func<Task> operation)
    {
        if(busy)return;
        busy=true;
        Frame.IsEnabled=false;
        Summary.Text=message;Note.Text="";
        try { await operation(); }
        catch(Exception ex) {
            Alert(ex.Message);
            Render(page);
        } finally {
            HideProgress();
            busy=false;Frame.IsEnabled=true;
            if(WindowState==WindowState.Minimized && db.Pending!=null)await SleepDashboard();
        }
    }
    void Render(int index)
    {
        if(onboarding && index is not (15 or 16))return;
        if(index==0 && deferLiveScan && !busy){
            deferLiveScan=false;
            _=RefreshApps();return;
        }
        bool changed=page!=index;
        double offset=Scroller.VerticalOffset;
        page=index==4 && db.Pending==null?0:index;
        UpdateNavigation(changed && MotionEnabled && IsLoaded);
        layoutChoice=null;
        foreach(Panel p in new Panel[]{Tools,Actions,Filters,BarRight,Rows,HeroActions})p.Children.Clear();
        Heading.Text=new[]{"Running apps","History","Workspaces","Browsers","Gaming session","Home","Automations","Insights","Settings","Restore items","Launch items","Workspace details","Templates","Guide","Themes","Welcome","Windows startup","Projects"}[page];
        Hero.Visibility=page is 0 or 4 or 5 or 15 or 16?Visibility.Visible:Visibility.Collapsed;
        Bar.Visibility=Bottom.Visibility=page is 0 or 4?Visibility.Visible:Visibility.Collapsed;
        Hero.Height=db.Compact || page==16?127:158;
        TitleLine.FontSize=db.Compact?24:30;
        if(page!=9)inspected=null;
        TitleLine.ToolTip=null;
        if(changed || page!=8)Scroller.ScrollToTop();
        switch(page){
            case 0: Workspace();break;
            case 1: History();break;
            case 2: Profiles();break;
            case 3: Setup();break;
            case 4: Active(db.Pending!);break;
            case 5: Home();break;
            case 6: Automations();break;
            case 7: Insights();break;
            case 8: Settings();break;
            case 9: Recovery();break;
            case 10: ManageLaunchItems(launchWorkspace);break;
            case 11: WorkspaceDetails();break;
            case 12: Templates();break;
            case 13: Guide();break;
            case 14: Themes();break;
            case 15: Welcome(false);break;
            case 16: Welcome(true);break;
            case 17: Projects();break;
        }
        if(page==8 && !changed)Scroller.ScrollToVerticalOffset(offset);
        if(changed && MotionEnabled){
            Motion.Enter(PageHeader,4,145);
            Motion.Enter(Body,8,185);
            if(Bottom.IsVisible)Motion.Enter(Bottom,5,185);
        }
        if(changed && Hero.Visibility==Visibility.Visible)RevealLandscape();
    }
    List<Target> Available=>bridge.Targets.Where(t=>bridge.Count(t.Profile!)>0).Concat(apps).ToList();
    List<Target> Chosen=>Available.Where(t=>selected.Contains(t.Key)).ToList();
    bool SelectionChanged(List<Target> items)=>db.HasProfile &&
        !items.Select(t=>t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(db.Profiles[db.Current]);
    void Workspace()
    {
        activePage=0;
        var active=db.Pending;
        if(active==null){
            Mode.Text="Running now";TitleLine.Text="Choose your apps";
            Description.Text="Save these choices as a workspace or take a snapshot to restore later.";
        }else{
            Mode.Text="Gaming mode active";
            TitleLine.Text=active.Name;
            TitleLine.ToolTip=active.Name;
            Description.Text=CheckSummary(active);
            var details=ButtonFor("View saved items","history",()=>Render(4));
            details.ToolTip="Check what closed, end gaming mode or quit to play";
            HeroActions.Children.Add(details);
            var end=ButtonFor("End mode","pause",EndMode);
            end.Margin=new Thickness(0,8,0,0);
            HeroActions.Children.Add(end);
        }
        string title=!db.HasProfile?"No workspace":db.Current.Length>14?db.Current[..13]+"…":db.Current;
        var profile=ButtonFor(title,db.HasProfile?ProfileSymbol(db.Current):"layers",()=>Render(2));
        profile.ToolTip=db.HasProfile?"Switch workspace · "+db.Current:"Choose a workspace";
        Add(Tools,profile);
        Add(Tools,SmallAction("New workspace","plus",()=>ProfileEditor(null)));
        var refresh=ButtonFor("Refresh","refresh-cw",async ()=>await RefreshApps());
        Add(Tools,refresh);
        var input=new TextBox{Width=148,Text=search,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(30,4,8,4)};
        var hint=Label("Search apps",13,Muted);
        hint.Margin=new Thickness(33,0,0,0);hint.IsHitTestVisible=false;
        hint.Visibility=search==""?Visibility.Visible:Visibility.Collapsed;
        input.TextChanged+=(_,_)=>{search=input.Text;hint.Visibility=search==""?Visibility.Visible:Visibility.Collapsed;ShowApps();};
        AutomationProperties.SetName(input,"Search apps");
        var box=new Grid();box.Children.Add(input);box.Children.Add(hint);
        var icon=Label("\uE721",13,Muted);
        icon.FontFamily=Glyphs;icon.Margin=new Thickness(11,0,0,0);icon.IsHitTestVisible=false;
        box.Children.Add(icon);
        Add(BarRight,new Border{Child=box,CornerRadius=new CornerRadius(7),Background=Paint("#20212B")});
        void ActionButton(string title,string hint,Action action,bool primary=false){
            var b=ButtonFor(title,primary?(active==null?"gamepad-2":"rotate-ccw"):"",action,primary);
            b.ToolTip=hint;b.Padding=new Thickness(12,11,12,11);
            Add(Actions,b);
        }
        if(db.HasProfile)ActionButton("Update workspace","Remember the checked items in "+db.Current,UpdateProfile);
        else ActionButton("Save workspace","Remember the checked items for next time",()=>ProfileEditor(null));
        ActionButton("Save snapshot","Save a snapshot and keep everything open",()=>Save(false));
        if(active==null)ActionButton("Start gaming","Save a snapshot first, then close the checked items",()=>Save(true),true);
        else ActionButton("Restore workspace","Reopen the active gaming session",()=>Restore(active),true);
        ShowApps();
    }
    void ShowApps()
    {
        Rows.Children.Clear();Filters.Children.Clear();
        var all=Available;
        var visible=all.Where(t=>(filter==0||filter==1&&t.Kind is "App" or "Browser"||filter==2&&t.Kind=="Background"||filter==3&&t.Folder!=null)
            && t.Name.Contains(search.Trim(),StringComparison.OrdinalIgnoreCase)).ToList();
        string[] options={"All  "+all.Count,"Apps","Background","Folders"};
        for(int i=0;i<options.Length;i++){
            int id=i;
            var b=ButtonFor(options[i],"",()=>{filter=id;Scroller.ScrollToTop();ShowApps();},quiet:i!=filter);
            b.Padding=new Thickness(11,6,11,6);
            b.Foreground=Paint(i==filter?Light:Muted);
            Add(Filters,b,2);
        }
        if(filter is 0 or 1 && search==""&&!bridge.Targets.Any()){
            var link=ButtonFor("Connect a browser to save tabs and groups    ›","\uE774",()=>Render(3),quiet:true);
            link.Foreground=Paint("#C1B2F6");link.HorizontalContentAlignment=HorizontalAlignment.Left;
            Rows.Children.Add(link);
        }
        if(visible.Count==0)Paragraph("No matches",search!=""?"Try another search.":"Refresh after opening a supported app or folder.");
        foreach(var t in visible){
            var row=new CheckBox{Content=Row(t,false),IsChecked=selected.Contains(t.Key),ToolTip=t.Browser?"Regular windows in this connected profile":t.Folder??t.Path,Margin=new Thickness(0,1,0,1)};
            AutomationProperties.SetName(row,t.Name);
            row.Checked+=(_,_)=>{selected.Add(t.Key);Totals();};
            row.Unchecked+=(_,_)=>{selected.Remove(t.Key);Totals();};
            Rows.Children.Add(row);
            if(t!=visible.Last())Rows.Children.Add(new Border{Height=1,Background=Paint("#23242E"),Margin=new Thickness(14,0,14,0)});
        }
        Totals();
    }
    void Totals(){
        var chosen=Chosen;
        Summary.Text=chosen.Count==0?"No apps selected":$"{chosen.Count} selected";
        var bytes=chosen.Sum(i=>i.Bytes);
        Note.Text=chosen.Count==0?"Select from running apps.":bytes>0?SizeOf(bytes)+" in use":"Ready to save locally";
        if(chosen.Count>0 && SelectionChanged(chosen))Note.Text+=" · Unsaved changes";
        for(int i=0;i<Actions.Children.Count;i++)
            Actions.Children[i].IsEnabled=chosen.Count>0 || (i==Actions.Children.Count-1 && db.Pending!=null);

    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfoNative {
        public nint Icon; public int Index,Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Type;
    }
    [DllImport("shell32",CharSet=CharSet.Unicode)] static extern nint SHGetFileInfo(string path,uint attrs,out FileInfoNative info,uint size,uint flags);
    [DllImport("user32")]static extern bool DestroyIcon(nint icon);
    readonly Dictionary<string,ImageSource> icons=new();
    FrameworkElement IconFor(Target t)
    {
        if(t.Browser||t.Folder!=null){
            var glyph=Label(t.Browser?"\uE774":"\uE8B7",23,t.Browser?"#B9A8F7":"#FBC26A");
            glyph.FontFamily=Glyphs;glyph.Width=28;return glyph;
        }
        if(!icons.TryGetValue(t.Path,out var source)&&SHGetFileInfo(t.Path,0,out var info,(uint)Marshal.SizeOf<FileInfoNative>(),0x100)!=0){
            try{
                source=Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();icons[t.Path]=source;
            }finally{DestroyIcon(info.Icon);}
        }
        var image=new Image{Source=source,Width=28,Height=28};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }
    DockPanel Row(Target t,bool saved)
    {
        var panel=new DockPanel();
        string statusColor=t.Status switch{
            BackgroundCheck.Verified or "Closed" or "Tabs parked"=>"#80E4BF",
            BackgroundCheck.Visible or BackgroundCheck.Running=>"#FFAD7D",
            BackgroundCheck.Unknown or BackgroundCheck.Changed=>"#F5CA78",
            _=>"#CAC5DB"
        };
        var end=Label(saved?t.Status:t.Bytes==0?"—":SizeOf(t.Bytes),13.5,saved?statusColor:Light);
        end.Width=saved?215:94;end.TextAlignment=TextAlignment.Right;end.ToolTip=end.Text;
        DockPanel.SetDock(end,Dock.Right);panel.Children.Add(end);
        var detail=t.Browser?$"{(saved?t.Tabs:bridge.Count(t.Profile!))} tabs":t.Folder!=null?"Folder":t.Kind=="Background"?"Background":t.Windows.Count==1?"1 window":t.Windows.Count+" windows";
        if(t.Startup)detail+=" · Startup";
        var category=Label(detail,13,Muted);
        category.Width=saved?108:161;
        DockPanel.SetDock(category,Dock.Right);panel.Children.Add(category);
        Add(panel,IconFor(t),0);Add(panel,Label(t.Name,14.5,Light,true),13);
        return panel;
    }
}
