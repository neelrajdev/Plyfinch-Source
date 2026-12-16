using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Checkpoint;

public partial class MainWindow
{
    readonly DispatcherTimer autoTimer=new(DispatcherPriority.Background);
    string lastBackup="No automated save this run";
    bool registered;
    const int QuickKey=0x43B;
    [DllImport("user32")]static extern bool RegisterHotKey(nint hwnd,int id,uint modifiers,uint key);
    [DllImport("user32")]static extern bool UnregisterHotKey(nint hwnd,int id);
    void StartTools(){
        var hwnd=new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(hwnd)?.AddHook(ShortcutMessage);
        ConfigureShortcut();
        keysReady=true;
        RefreshWorkspaceKeys();
        if(ShowInTaskbar)StartUpdateSchedule();
        autoTimer.Tick+=async (_,_)=>await AutoCapture();
        Schedule();
        if(ShowInTaskbar)Application.Current.SessionEnding+=SessionEnding;
        Closed+=(_,_)=>{
            if(Application.Current!=null)Application.Current.SessionEnding-=SessionEnding;
            if(registered)UnregisterHotKey(hwnd,QuickKey);
            keysReady=false;ReleaseWorkspaceKeys(hwnd);
            updateSchedule?.Cancel();
            autoTimer.Stop();
            metricsTimer.Stop();
        };
    }
    void SessionEnding(object sender,SessionEndingCancelEventArgs e){
        // Windows gives closing apps a short deadline. Use the last scan, never
        // block shutdown waiting for browsers or replace a full browser save.
        if(!db.SaveOnExit||busy||capturing||db.Pending!=null||!IsEnabled||Shade.IsVisible)return;
        try{
            var items=apps.Where(t=>selected.Contains(t.Key)).ToList();
            if(items.Count==0)return;
            var session=new Session{Name="Before sign-out",Profile="",Automatic=true,Items=items};
            vault.WriteAutomatic(db with {Sessions=[session,..db.Sessions]});
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
    }
    void ConfigureShortcut(){
        var hwnd=new WindowInteropHelper(this).Handle;
        if(registered)UnregisterHotKey(hwnd,QuickKey);
        registered=ShowInTaskbar && db.Shortcut!="Off" && RegisterHotKey(hwnd,QuickKey,
            db.Shortcut=="Ctrl + Shift + Space"?0x4006u:0x4003u,0x20);
    }
    nint ShortcutMessage(nint hwnd,int msg,nint w,nint l,ref bool handled){
        if(msg==0x312 && assignedKeys.TryGetValue((int)w,out var name)){
            handled=true;
            Dispatcher.InvokeAsync(()=>RunWorkspaceKey(name));
        }else if(msg==0x312 && w==QuickKey){
            handled=true;
            Dispatcher.InvokeAsync(Launcher);
        }
        return 0;
    }
    void Launcher(){
        if(busy || !IsEnabled || Shade.IsVisible)return;
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        Activate();
        var focus=Keyboard.FocusedElement;
        var panel=new StackPanel{Width=465,MaxHeight=445};
        var searchBox=new TextBox{FontSize=17,Padding=new Thickness(12,10,12,10)};
        System.Windows.Automation.AutomationProperties.SetName(searchBox,"Find a command");
        var list=new StackPanel();
        var top=new DockPanel{Margin=new Thickness(1,0,0,11)};
        var close=SmallAction("Close quick actions","x",Dismiss);DockPanel.SetDock(close,Dock.Right);
        top.Children.Add(close);top.Children.Add(Label("Quick actions",19,Light,true));
        panel.Children.Add(top);
        searchBox.BorderThickness=new Thickness(0);
        panel.Children.Add(new Border{Child=searchBox,CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(1),BorderBrush=Paint("#80719E"),Padding=new Thickness(3),Background=Paint("#21222C")});
        panel.Children.Add(new ScrollViewer{Content=list,MaxHeight=315,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,10,0,0)});
        var commands=new List<(string Name,string Icon,Action Click)>{
            ("Save current desktop","bookmark-plus",SaveDesktop),("Choose running apps","monitor",()=>Render(0)),
            ("Browse history","history",()=>Render(1)),("Create workspace","plus",()=>ProfileEditor(null))};
        if(db.Pending is {} gaming)commands.Insert(0,("Check saved items","gamepad-2",()=>Render(4)));
        else{
            if(db.Sessions.FirstOrDefault() is {} last)commands.Insert(0,("Resume "+last.Name,"rotate-ccw",()=>ConfirmRestore(last)));
            foreach(var name in db.Order){
                commands.Add(("Launch "+db.Breadcrumb(name),ProfileSymbol(name),()=>LaunchOnly(name)));
                commands.Add(("Switch to "+db.Breadcrumb(name),ProfileSymbol(name),()=>SwitchWorkspace(name)));
            }
        }
        foreach(var s in db.Sessions.Take(30))commands.Add(("Review "+s.Name+" · "+Stamp(s),"history",()=>InspectSnapshot(s)));
        void Dismiss(){
            Shade.Child=null;Shade.Visibility=Visibility.Collapsed;
            if(focus!=null)Keyboard.Focus(focus);
        }
        void Results(){
            list.Children.Clear();
            foreach(var cmd in commands.Where(a=>a.Name.Contains(searchBox.Text.Trim(),StringComparison.OrdinalIgnoreCase))){
                var b=ButtonFor(cmd.Name.Length>50?cmd.Name[..49]+"…":cmd.Name,cmd.Icon,()=>{Dismiss();cmd.Click();},quiet:true);
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.ToolTip=cmd.Name;list.Children.Add(b);
            }
            if(list.Children.Count==0)list.Children.Add(Label("No matching actions",14,Muted));
        }
        panel.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;Dismiss();}
            if(e.Key==Key.Enter && searchBox.IsKeyboardFocused && list.Children[0] is Button first){
                e.Handled=true;first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            if(e.Key==Key.Down && searchBox.IsKeyboardFocused && list.Children[0] is Button result){e.Handled=true;result.Focus();}
        };
        searchBox.TextChanged+=(_,_)=>Results();
        Results();
        Shade.Child=new Border{Child=panel,Background=Paint(Panel),Padding=new Thickness(21),CornerRadius=new CornerRadius(18),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,BorderThickness=new Thickness(1),BorderBrush=Paint("#454756")};
        Shade.Visibility=Visibility.Visible;
        searchBox.Focus();
    }
    void Schedule(){
        autoTimer.Stop();
        if(db.IntervalMinutes>0){autoTimer.Interval=TimeSpan.FromMinutes(db.IntervalMinutes);autoTimer.Start();}
    }
    async Task AutoCapture(){
        if(busy||db.Pending!=null||!IsLoaded||!IsEnabled||Shade.IsVisible||OwnedWindows.Count>0)return;
        // Take a stable copy. Cancel if the selection or library changes during capture.
        var start=db;
        var keys=new HashSet<string>(selected,StringComparer.OrdinalIgnoreCase);
        if(keys.Count==0){lastBackup="Skipped · no checked items";return;}
        if(capturing)return;
        capturing=true;
        try{
            var running=await Task.Run(Desktop.Scan);
            var items=bridge.Targets.Where(t=>bridge.Count(t.Profile!)>0).Concat(running).Where(t=>keys.Contains(t.Key)).ToList();
            if(items.Count==0){lastBackup="Skipped · selected apps are closed";return;}
            var snapshot=new Session{Name=start.HasProfile?start.Current:"Desktop",Profile=start.Current,
                Items=start.IncludePins(start.Current,items),Automatic=true,Note=start.Notes.GetValueOrDefault(start.Current,"")};
            foreach(var browser in items.Where(t=>t.Browser))browser.Snapshot=await bridge.Send(browser,"capture",snapshot.Id);
            if(!IsLoaded||busy||!ReferenceEquals(db,start)||db.Pending!=null||Shade.IsVisible||!keys.SetEquals(selected))return;
            var next=db with {Sessions=[snapshot,..db.Sessions]};
            vault.WriteAutomatic(next);
            db=next;
            lastBackup="Saved "+Stamp(snapshot);
            if(page is 1 or 5 or 7)Render(page);
        }catch(Exception e){lastBackup="Skipped · "+e.Message;}
        finally{capturing=false;}
    }
    bool capturing;
    void Settings(){
        // Keep the actual button alive. Rebuilding the rows loses scroll position and keyboard focus.
        void Toggle(string label,string help,Func<bool> value,Action<Library> change){
            var toggle=new Button{Padding=new Thickness(6),Background=Brushes.Transparent,ToolTip=help};
            System.Windows.Automation.AutomationProperties.SetName(toggle,label);
            var rail=new Border{Width=40,Height=23,CornerRadius=new CornerRadius(12)};
            var knob=new Border{Height=17,Width=17,CornerRadius=new CornerRadius(9),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(3,0,0,0)};
            var move=new TranslateTransform();knob.RenderTransform=move;
            rail.Child=knob;toggle.Content=rail;
            void Update(bool animate){
                bool enabled=value();
                rail.Background=enabled?Palette.Get("Brand"):Palette.Get("Thumb");
                knob.Background=enabled?Palette.Get("OnBrand"):Palette.Get("Surface");
                double start=move.X;
                move.BeginAnimation(TranslateTransform.XProperty,null);
                move.X=enabled?17:0;
                if(animate && MotionEnabled)move.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(start,move.X,TimeSpan.FromMilliseconds(120)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
                System.Windows.Automation.AutomationProperties.SetItemStatus(toggle,enabled?"On":"Off");
            }
            toggle.Click+=(_,_)=>{if(EditLibrary(change)){if(label=="Check automatically")StartUpdateSchedule();Palette.Motion=MotionEnabled;if(!MotionEnabled)StopEffects();Update(true);}};
            Update(false);
            Card(label,help,toggle);
        }
        Button Cycle(string title,Func<string> caption,Action<Library> change,Action? after=null){
            var b=new Button{Content=caption(),ToolTip="Change "+title.ToLowerInvariant(),MinWidth=86};
            System.Windows.Automation.AutomationProperties.SetName(b,title);
            b.Click+=(_,_)=>{
                if(!EditLibrary(change))return;
                after?.Invoke();
                b.Content=caption();
            };
            return b;
        }
        DiscoverySettings();
        Paragraph("Software updates","Plyfinch "+AppRelease.Current+"   ·   Windows x64");
        Card("Stable releases",updateStatus,ButtonFor("Check for updates","",CheckUpdates));
        Toggle("Check automatically","Check GitHub once a day while the dashboard runs. Downloads always require your approval.",()=>db.AutoUpdates,n=>n.AutoUpdates=!n.AutoUpdates);
        Paragraph("Appearance","Adjust the colors, density and motion of the dashboard.");
        var changeLayout=ButtonFor("","",ToggleSidebar);
        changeLayout.Content=SidebarAction;
        System.Windows.Automation.AutomationProperties.SetName(changeLayout,"Switch sidebar layout");
        layoutChoice=changeLayout;
        Card("Sidebar","Switch between a floating dock and the full sidebar with Ctrl+B.",changeLayout);
        Card("Themes",Palette.Current.Name+"   ·   "+AllThemes.Count()+" landscapes available",ButtonFor("Choose theme","palette",()=>Render(14)));
        Toggle("Compact view","Shorter banners leave more space for lists.",()=>db.Compact,n=>n.Compact=!n.Compact);
        Toggle("Reduce motion","Stop landscape movement, animated meters and transitions.",()=>db.ReduceMotion,n=>n.ReduceMotion=!n.ReduceMotion);
        Paragraph("Connections and shortcuts","Set up browser profiles and quick access.");
        Card("Browser connections","Chrome, Edge and Firefox",ButtonFor("Manage","globe",()=>Render(3)));
        Card("Workspace shortcuts","Assign a launch key in workspace or project details. "+db.WorkspaceKeys.Count+" assigned. "+(trayKeysReady?"Works in the dashboard and sign-in tray.":"Could not save tray shortcuts."),
            ButtonFor("Workspaces","layers",()=>Render(2)));
        foreach(var (workspace,chord) in db.WorkspaceKeys)
            Card(db.Breadcrumb(workspace),chord+(inactiveKeys.Contains(workspace)?"  ·  Unavailable":""),ButtonFor("Manage key","",()=>Details(workspace)));
        Card("Quick actions","Cycle through two shortcuts or Off. Home always has a Quick actions button.",
            Cycle("Quick actions shortcut",()=>db.Shortcut=="Off" || registered ?db.Shortcut:db.Shortcut+" (unavailable)",
                n=>n.Shortcut=n.Shortcut switch{"Off"=>"Ctrl + Shift + Space","Ctrl + Shift + Space"=>"Ctrl + Alt + Space",_=>"Off"},ConfigureShortcut));
        Paragraph("Recovery and privacy","Automatic snapshots include checked items and their browser URLs. They pause during gaming.");
        Card("Automatic snapshots",lastBackup,Cycle("Automatic snapshots",()=>db.IntervalMinutes==0?"Off":db.IntervalMinutes+" min",
            n=>n.IntervalMinutes=n.IntervalMinutes switch{0=>15,15=>30,30=>60,_=>0},Schedule));
        Card("Keep automatic snapshots","Older automatic copies expire on the next save. Manual saves stay.",
            Cycle("Keep automatic snapshots",()=>"Last "+db.Retain,n=>n.Retain=n.Retain switch{10=>25,25=>50,_=>10}));
        Toggle("Save before Windows sign-out","Best effort for checked apps and folders from the last scan. Excludes tabs.",()=>db.SaveOnExit,n=>n.SaveOnExit=!n.SaveOnExit);
        Toggle("Local summaries","Show a short activity summary on Insights.",()=>db.Summaries,n=>n.Summaries=!n.Summaries);
        Card("Local storage","Encrypted for this Windows user. Keep the index and snapshots together.",
            ButtonFor("Open folder","folder-open",()=>{
                Directory.CreateDirectory(Vault.Home);
                Process.Start(new ProcessStartInfo(Vault.Home){UseShellExecute=true});
            }));
    }
    void Insights(){
        int today=db.Sessions.Count(s=>s.Created.Date==DateTime.Today);
        int automatic=db.Sessions.Count(s=>s.Automatic);
        var top=db.Sessions.Where(s=>!string.IsNullOrEmpty(s.Profile)).GroupBy(s=>s.Profile)
            .OrderByDescending(g=>g.Count()).FirstOrDefault();
        Paragraph("Activity on this PC","Counts come from your local history. Memory is the last scan’s working set and may include shared pages.");
        if(db.Summaries)Card("Your activity",$"{today} saves today. "+(top==null?"No linked saves yet.":$"Most saved workspace · {top.Key} ({top.Count()})"));
        Card("Saved snapshots",$"{db.Sessions.Count} in history   ·   {automatic} automatic   ·   {today} today",ButtonFor("Browse","history",()=>Render(1)));
        Card("Workspaces",$"{db.Profiles.Count} setups   ·   {db.Rules.Count(r=>r.Enabled)} rules enabled");
        Card("Selected memory",SizeOf(Chosen.Sum(t=>t.Bytes))+" across "+Chosen.Count+" checked items",ButtonFor("Rescan","refresh-cw",()=>_=Run("Scanning…",async ()=>{
            apps=await Task.Run(Desktop.Scan);Render(7);
        })));
        Paragraph("Largest running apps","Sorted by current memory use.");
        foreach(var t in apps.Where(t=>t.Bytes>0).Take(6))Card(t.Name,SizeOf(t.Bytes));
    }
    void Setup(){
        Add(Tools,ButtonFor("Setup guide","book-open",()=>OpenGuide(4)));
        Add(Tools,ButtonFor("Settings","",()=>Render(8)));
        Paragraph("Connect a browser","Enable its local host and load the extension. Click its icon while Plyfinch is open. Private windows are excluded. Save web forms separately.");
        foreach(string name in new[]{"Chrome","Edge","Firefox"}){
            bool enabled=Bridge.InstalledFor(name);
            string folder=Bridge.FolderFor(name);
            Card(name,enabled?"Local host enabled":"Local host disabled",
                ButtonFor("Open folder","folder-open",()=>Process.Start(new ProcessStartInfo(folder){UseShellExecute=true})),
                ButtonFor(enabled?"Disable":"Enable","",()=>{
                    try{Bridge.RegisterFor(name,!enabled);Render(3);}
                    catch(Exception e){Alert(e.Message);}
                },!enabled));
        }
        Paragraph("Chrome and Edge","Open chrome://extensions or edge://extensions. Enable Developer mode, choose Load unpacked and select the folder. Close the setup tab before saving.");
        Paragraph("Firefox","Open about:debugging#/runtime/this-firefox and select Load Temporary Add-on. Pick manifest.json in the Firefox folder. Repeat after restarting Firefox.");
        foreach(var item in bridge.Targets)Card(item.Name,bridge.Count(item.Profile!)+" tabs · Connected");
    }
}
