using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Checkpoint;

static class DialogTests
{
    public static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    public static IEnumerable<Button> Buttons(DependencyObject root){
        if(root is Button b)yield return b;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            foreach(var child in Buttons(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    public static Button Get(Window w,string name){
        w.UpdateLayout();
        return Buttons(w).First(b=>AutomationProperties.GetName(b)==name && b.IsVisible);
    }
    public static TextBox Entry(Prompt prompt)=>(TextBox)prompt.FindName("Entry");
    public static void Capture(Window w,string file,double scale=1){
        w.UpdateLayout();
        var view=(FrameworkElement)w.Content;
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(scale*view.ActualWidth),(int)Math.Ceiling(scale*view.ActualHeight),96*scale,96*scale,PixelFormats.Pbgra32);
        bmp.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
        using var stream=File.Create(".test/"+file+".png");png.Save(stream);
    }
    public static void Act(Button trigger,string title,Action<Prompt> inspect,bool accept=true){
        Exception? error=null;
        bool found=false;
        var dispatch=trigger.Dispatcher;
        dispatch.InvokeAsync(()=>{
            var p=Application.Current.Windows.OfType<Prompt>().SingleOrDefault();
            if(p==null)return;
            try{
                found=true;
                Require(p.Title==title,"Expected "+title+" got "+p.Title);
                inspect(p);
                var action=(Button)p.FindName(accept?"Submit":"Cancel");
                Require(action.IsEnabled,"Expected an enabled action");
                if(accept)Click(action);else p.DialogResult=false;
            }catch(Exception ex){error=ex;p.Close();}
        },DispatcherPriority.ApplicationIdle);
        Click(trigger);
        if(error!=null)throw error;
        Require(found,"Missing dialog "+title);
    }
    static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
    [DllImport("user32")]static extern int GetWindowRgn(nint window,nint region);
    [DllImport("gdi32")]static extern nint CreateRectRgn(int x1,int y1,int x2,int y2);
    [DllImport("gdi32")]static extern bool PtInRegion(nint region,int x,int y);
    [DllImport("gdi32")]static extern bool DeleteObject(nint handle);
    [DllImport("dwmapi")]static extern int DwmGetWindowAttribute(nint hwnd,int attribute,out int value,int size);
    public static void CheckCorners(MainWindow window){
        var hwnd=new WindowInteropHelper(window).Handle;
        nint region=CreateRectRgn(0,0,0,0);
        try {
            var kind=GetWindowRgn(hwnd,region);
            if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)){
                Require(kind==0,"A hard-edged window region prevents corner smoothing");
                Require(DwmGetWindowAttribute(hwnd,33,out int preference,sizeof(int))==0 && preference==2,
                    "Expected compositor-rounded window corners");
            }else{
                Require(kind==3 && !PtInRegion(region,0,0) && PtInRegion(region,25,25),"Expected rounded fallback window region");
            }
        } finally {DeleteObject(region);}
        Console.WriteLine("PASS rounded window frame");
    }
    static void CheckGrid(MainWindow w,Vault vault){
        Click(Get(w,"Grid view"));
        Require(vault.Read().GridProfiles,"Layout preference not persisted");
        foreach(var width in new[]{1100,880}){
            w.Width=width;
            w.UpdateLayout();
            var cards=Buttons(w).Where(b=>AutomationProperties.GetName(b).StartsWith("View workspace ")).ToArray();
            Require(cards.Length==3 && cards.Select(b=>b.TranslatePoint(new Point(),w).Y).Distinct().Count()==1,"Expected 3 across at "+width);
            foreach(var b in cards){
                var hit=w.InputHitTest(b.TranslatePoint(new Point(35,35),w)) as DependencyObject;
                while(hit!=null && hit!=b)hit=VisualTreeHelper.GetParent(hit);
                Require(hit==b,"Workspace icon hit area");
            }
            Capture(w,width==880?"grid-small":"grid",1.25);
        }
        w.Width=1100;
        Click(Get(w,"View workspace Weekend"));
        Require(Get(w,"New project").IsEnabled,"Grid must open project page");
        Click(Get(w,"Workspaces"));
        Click(Get(w,"Preview Weekend"));
        Require(((Border)w.FindName("Shade")).Child is ProfilePanel,"Grid must open details");
        Click(Get(w,"Close details"));
        Click(Get(w,"List view"));
        Require(!vault.Read().GridProfiles,"List preference not saved");
        Click(Get(w,"Grid view"));
        Console.WriteLine("PASS three-column grid, compact width, workspace popup and saved layout");
    }
    static void CheckLastProfile(MainWindow w,Vault vault){
        Click(Get(w,"Workspaces"));
        while(vault.Read().Profiles.Count>1)Act(Get(w,"Delete workspace"),"Delete workspace?",_=>{});
        if(!vault.Read().Profiles.ContainsKey("Default"))
            Act(Get(w,"Edit workspace"),"Edit workspace",p=>Entry(p).Text="Default");
        Act(Get(w,"Delete workspace"),"Delete workspace?",p=>{
            var left=(Button)p.FindName("Cancel");
            var right=(Button)p.FindName("Submit");
            Require(left.ActualHeight==right.ActualHeight && left.TranslatePoint(new Point(),p).Y==right.TranslatePoint(new Point(),p).Y,
                "Dialog footer misaligned");
            Require(left.FocusVisualStyle==null,"Unexpected dotted focus visual");
            Capture(p,"delete-default",1.25);
        });
        var db=vault.Read();
        Require(!db.HasProfile && db.Profiles.Count==0 && db.Sessions.Count==2 && db.GridProfiles,"Last workspace recreated or snapshots deleted");
        Capture(w,"empty-workspaces");
        Click(Get(w,"Running apps"));
        var row=((StackPanel)w.FindName("Rows")).Children.OfType<CheckBox>().First();
        row.IsChecked=true;
        Act(Get(w,"Save snapshot"),"Save snapshot",p=>Entry(p).Text="Without a workspace");
        db=vault.Read();
        Require(db.Profiles.Count==0 && db.Sessions.Count==3 && db.Sessions[0].Profile=="","Profile-free save failed");
        Act(Get(w,"Make workspace"),"New workspace",p=>Entry(p).Text="New start");
        var linked=vault.Read();
        Require(linked.Current=="New start" && linked.Profiles.Count==1 && linked.Sessions.Count==3 &&
            linked.Sessions[0].Profile==linked.Current && linked.Profiles[linked.Current].Single()==vault.Load(db.Sessions[0]).Items[0].Key,
            "Make workspace must reuse the original saved items");
        Console.WriteLine("PASS button alignment, last workspace deletion, empty state, save without workspace, new workspace");
    }
    public static void EmptyDefault(MainWindow w,Vault vault){
        Click(Get(w,"Workspaces"));
        Act(Get(w,"Delete workspace"),"Delete workspace?",p=>Capture(p,"delete-empty-default",1.25));
        var empty=vault.Read();
        Require(empty.Profiles.Count==0 && empty.Current=="" && empty.Sessions.Count==0,"Empty Default recreated");
        Click(Get(w,"Home"));Capture(w,"new-start");
        Click(Get(w,"Running apps"));
        Require(Get(w,"No workspace").IsEnabled,"Missing no-profile workspace");
        Click(Get(w,"Workspaces"));
        Act(Get(w,"New workspace"),"New workspace",p=>Entry(p).Text="Default");
        Click(Get(w,"Running apps"));
        Console.WriteLine("PASS deleting the sole empty Default workspace and reusing its name");
    }
    public static void CheckFlow(MainWindow w,Vault vault){
        Act(Get(w,"Rename snapshot"),"Rename snapshot",p=>Entry(p).Text="Design sprint");
        Require(vault.Load(vault.Read().Sessions.Single()).Name=="Design sprint","Session rename failed");
        Act(Get(w,"Delete snapshot"),"Delete snapshot?",p=>{
            Require(!((Button)p.FindName("Submit")).IsDefault,"Delete cannot be default");
            Capture(p,"delete");
        },false);
        Require(vault.Read().Sessions.Count==1,"Cancel deleted a snapshot");
        Click(Get(w,"Workspaces"));
        Act(Get(w,"New workspace"),"New workspace",p=>{
            var field=Entry(p);
            field.Text="  ";
            Require(!((Button)p.FindName("Submit")).IsEnabled,"Blank name");
            field.Text="dEfAult";
            Require(!((Button)p.FindName("Submit")).IsEnabled,"Duplicate name");
            field.Text="Coding";
            Click(Get(p,"Code"));
            Capture(p,"create");
        });
        var lib=vault.Read();
        Require(lib.ProfileIcons["Coding"]=="braces" && lib.Profiles.Count==2 && lib.Profiles["Coding"].Count==1 && lib.Sessions.Count==1,"Profile creation must only save a selection");
        Click(Get(w,"Apply"));
        Act(Get(w,"Save snapshot"),"Save snapshot",_=>{});
        Click(Get(w,"Workspaces"));
        Act(Get(w,"Edit workspace"),"Edit workspace",p=>Entry(p).Text="Development");
        lib=vault.Read();
        Require(lib.Current=="Development" && lib.Sessions[0].Profile==lib.Current && lib.Sessions[0].Name=="Coding","Rename relink failed");
        Click(Get(w,"History"));
        Act(Get(w,"Restore"),"Restore snapshot?",p=>Capture(p,"restore"),false);
        Click(Get(w,"Workspaces"));
        Act(Get(w,"New workspace"),"New workspace",p=>{Entry(p).Text="Weekend";Click(Get(p,"Gaming"));});
        Click(Get(w,"Apply"));
        Act(Get(w,"Save snapshot"),"Save snapshot",_=>{});
        Click(Get(w,"Workspaces"));
        Capture(w,"workspaces");
        w.Width=880;
        Capture(w,"workspaces-narrow");
        w.Width=1100;
        CheckGrid(w,vault);
        WorkspaceTests.Screens(w,vault);
        Act(Get(w,"Delete workspace"),"Delete workspace?",p=>Capture(p,"delete-profile"));
        lib=vault.Read();
        Require(!lib.Profiles.ContainsKey("Weekend") && lib.Sessions.Count==3 && lib.Sessions[0].Profile=="","Delete workspace removed history");
        Click(Get(w,"History"));
        Capture(w,"sessions");
        Act(Get(w,"Delete snapshot"),"Delete snapshot?",p=>{});
        Require(vault.Read().Sessions.Count==2,"Session delete failed");
        CheckLastProfile(w,vault);
        Console.WriteLine("PASS naming, icons, validation, snapshot/profile rename, linked restore, cancel, delete, retained history");
    }
    public static async Task GamingFlow(MainWindow w,Vault vault){
        using var game=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!,"fixture"){UseShellExecute=false})!;
        for(int i=0;i<80 && game.MainWindowHandle==0;i++){await Task.Delay(100);game.Refresh();}
        var fixture=(await Task.Run(Desktop.Scan)).Single(t=>t.Path==Environment.ProcessPath);
        Require(fixture.Windows.Count==1 && fixture.Windows[0].Pid==game.Id,"Test target must be isolated");
        async Task Idle(){
            var frame=(Grid)w.Content;
            for(int i=0;i<150 && !frame.IsEnabled;i++)await Task.Delay(100);
            Require(frame.IsEnabled,"Dashboard still busy");
        }
        Click(Get(w,"Running apps"));
        Click(Get(w,"Refresh"));await Idle();
        IEnumerable<CheckBox> Live()=>((StackPanel)w.FindName("Rows")).Children.OfType<CheckBox>();
        foreach(var row in Live()){
            row.IsChecked=Equals(row.ToolTip,fixture.Path);
        }
        Require(Equals(Live().Single(b=>b.IsChecked==true).ToolTip,fixture.Path),"Only the test window may be selected");
        var original=vault.Read();
        Act(Get(w,"Save snapshot"),"Save snapshot",p=>{
            ((CheckBox)p.FindName("Replace")).IsChecked=false;
            Entry(p).Text="Just a snapshot";
        });
        var separate=vault.Read();
        Require(separate.Sessions[0].Profile=="" && separate.Profiles[original.Current].SequenceEqual(original.Profiles[original.Current]),
            "Standalone save changed workspace");
        Click(Get(w,"Workspaces"));
        Capture(w,"profile-changes");
        Act(Get(w,"Update workspace"),"Update workspace?",_=>{});
        var updated=vault.Read();
        Require(updated.Profiles[updated.Current].Single()==fixture.Key && updated.Sessions.Count==separate.Sessions.Count,"Update should only change workspace items");
        Click(Get(w,"Apply"));
        w.Width=880;
        Capture(w,"live-narrow");
        Act(Get(w,"Start gaming"),"Start gaming mode?",p=>{
            Require(!Entry(p).IsVisible,"Gaming should not require naming");
            Require(((TextBlock)p.FindName("Description")).Text.EndsWith("\n\n"+fixture.Name),"Unexpected apps in close prompt");
            Capture(p,"start-gaming");
        });
        var progress=(Border)w.FindName("ProgressShade");
        Require(progress.IsVisible,"Missing close progress");
        for(int i=0;i<200 && !((TextBlock)w.FindName("ProgressDetail")).Text.Contains("PowerShell");i++)await Task.Delay(15);
        Require(progress.IsVisible && ((TextBlock)w.FindName("ProgressDetail")).Text.Contains("PowerShell"),"Missing verification stage");
        await Task.Delay(320);
        Capture(w,"background-check");
        await Idle();
        Require(!progress.IsVisible,"Verification overlay was retained");
        await game.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));
        var active=vault.Read().Pending!;
        Require(active.Items.Single().Key==fixture.Key && active.Profile==updated.Current && active.Items[0].Status==BackgroundCheck.Verified,"Gaming session not linked or verified");
        Require(Live().Any() && Live().All(b=>!Equals(b.ToolTip,fixture.Path)),"Live list must show remaining apps");
        Capture(w,"gaming-live");
        var another=Live().First();
        another.IsChecked=true;
        Act(Get(w,"Save snapshot"),"Save snapshot",p=>{
            Require(!p.ReplaceSelection,"Protect offline workspace items by default");
            Entry(p).Text="Other running apps";
        });
        var extra=vault.Read();
        Require(extra.Active==active.Id && extra.Pending!.Items.Single().Key==fixture.Key &&
            extra.Sessions[0].Profile=="" && extra.Profiles[extra.Current].Single()==fixture.Key,"Second save lost active workspace or offline workspace");
        Click(Get(w,"Running apps"));
        Click(Get(w,"View saved items"));
        Click(Get(w,"Check again"));await Idle();
        Require(vault.Read().Pending!.Items.Single().Status==BackgroundCheck.Verified,"Recheck did not persist");
        Require(((StackPanel)w.FindName("Rows")).Children.Count==1,"Wrong status list");
        Capture(w,"gaming-saved");
        Click(Get(w,"Back to workspace"));
        w.WindowState=WindowState.Minimized;
        await Task.Delay(200);
        w.WindowState=WindowState.Normal;
        await Task.Delay(1600);
        Require(w.IsVisible && Get(w,"View saved items").IsEnabled,"Quick restore lost dashboard");
        Click(Get(w,"Workspaces"));
        Click(Get(w,"Preview "+updated.Current));
        var panel=(ProfilePanel)((Border)w.FindName("Shade")).Child;
        Require(((ListBox)panel.FindName("Results")).Items.Count==1,"Profile lost closed app");
        Click(Get(w,"Close details"));
        Require(Get(w,"Apply").IsEnabled,"Profile must be accessible while gaming");
        Click(Get(w,"Apply"));
        Click(Get(w,"Refresh"));await Idle();
        Require(Live().Any() && vault.Read().Active==active.Id,"Refresh lost live apps or active snapshot");
        Environment.SetEnvironmentVariable("CHECKPOINT_SMOKE_CHILD","1");
        try{Click(Get(w,"Restore workspace"));await Idle();}
        finally{Environment.SetEnvironmentVariable("CHECKPOINT_SMOKE_CHILD",null);}
        Require(vault.Read().Active==null && Live().Any(b=>Equals(b.ToolTip,fixture.Path)),"Gaming restore did not return the test app");
        var restored=(await Task.Run(Desktop.Scan)).Single(t=>t.Path==fixture.Path);
        await Desktop.Close(restored);
        w.Width=1100;
        Console.WriteLine("PASS standalone save, workspace update, isolated gaming close, live list, saved details, workspace contents, refresh and restore");
    }
}
