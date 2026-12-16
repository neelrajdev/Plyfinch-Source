using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace Checkpoint;
public partial class MainWindow
{
    void Paragraph(string title,string body)
    {
        var top=Label(title,17,Light,true);
        top.Margin=new Thickness(0,12,0,5);Rows.Children.Add(top);
        var p=Label(body,14,Muted);p.TextWrapping=TextWrapping.Wrap;p.LineHeight=22;
        p.Margin=new Thickness(0,0,16,17);
        Rows.Children.Add(p);
    }
    void Card(string name,string detail,params Button[] buttons)
    {
        var panel=new DockPanel();
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var b in buttons)Add(controls,b);
        DockPanel.SetDock(controls,Dock.Right);panel.Children.Add(controls);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)};
        text.Children.Add(Label(name,15,Light,true));
        var line=Label(detail,13,Muted);line.Margin=new Thickness(0,4,0,0);
        if(page is 8 or 13 or 14 or 6 or 3 or 15 or 16 or 17){line.TextWrapping=TextWrapping.Wrap;line.LineHeight=19;}
        if(line.TextWrapping==TextWrapping.NoWrap)line.ToolTip=detail;
        text.Children.Add(line);panel.Children.Add(text);
        Rows.Children.Add(new Border{Child=panel,Background=Paint(Panel),BorderBrush=Paint("#2B2C37"),BorderThickness=new Thickness(1),Padding=new Thickness(17,14,17,14),
            Margin=new Thickness(0,0,0,10),CornerRadius=new CornerRadius(10)});
    }
    void Save(bool close)
    {
        if(close && db.Pending!=null)return;
        var items=Chosen.Select(t=>t with {Status="Saved"}).ToList();
        if(items.Count==0){Alert("Select at least one app, folder or browser first.");return;}
        var names=string.Join(", ",items.Select(t=>t.Name));
        bool changed=SelectionChanged(items);
        var message=close?"Save your work first. Plyfinch will save a snapshot, then ask these apps to close. Tray apps may stay open."+
            (items.Any(t=>t.Browser)?" Selected browser windows will close. Unsaved web forms and downloads may be lost.":"")
            :"Save a copy of these apps and tabs in History. Everything stays open.";
        if(!db.HasProfile)message+=" You can make a workspace from this snapshot later.";
        else if(!changed)message+=" This snapshot will appear in the “"+db.Current+"” workspace.";
        else message+=" Updating the workspace replaces its saved selection.";
        var prompt=new Prompt(close?"Start gaming mode?":"Save snapshot",message+"\n\n"+names,
            close?"Start gaming":"Save snapshot",close?"gamepad-2":"bookmark-plus");
        string suggested=db.HasProfile?db.Current:"Running apps";
        if(!close)prompt.WithInput("Snapshot name",suggested);
        if(changed){
            var running=Available.Select(t=>t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            prompt.WithOption($"Update “{db.Current}” to match these checked items",
                db.Profiles[db.Current].All(running.Contains));
        }
        if(!Ask(prompt))return;
        _=Run("Saving your workspace…",async ()=>{
            if(close)ShowProgress("Saving your snapshot","Your selected apps stay open until the save completes.");
            var link=changed&&!prompt.ReplaceSelection?"":db.Current;
            var session=new Session{Name=close?(link==""?"Gaming session":link):prompt.Value,Profile=link,Items=items,Note=db.Notes.GetValueOrDefault(link,"")};
            if(!close && link!="")session.Items=db.IncludePins(link,items);
            foreach(var t in items.Where(t=>t.Browser))
                t.Snapshot=await bridge.Send(t,"capture",session.Id);
            if(!EditLibrary(next=>{
                next.Sessions.Insert(0,session);
                if(close)next.Active=session.Id;
                if(link!="")next.SetSelection(link,items);
            })){Render(0);return;}
            historyPage=0;
            if(link!=""){selected.Clear();selected.UnionWith(db.Profiles[link]);}
            if(!close){Render(1);return;}
            Summary.Text="Closing selected windows…";
            ShowProgress("Closing selected apps","Check for save prompts. Apps may keep running in the system tray.");
            async Task CloseOne(Target t){
                try {t.Status=t.Browser?(await bridge.Send(t,"pause",session.Id)).GetString()!:await Task.Run(()=>Desktop.Close(t));}
                catch(Exception ex){t.Status="Check app · "+ex.Message;}
            }
            foreach(var batch in items.Chunk(8))await Task.WhenAll(batch.Select(CloseOne));
            var pending=db.Pending!;
            for(int i=0;i<items.Count;i++)pending.Items[i].Status=items[i].Status;
            filter=0;search="";selected.Clear();
            apps.Clear();
            icons.Clear();
            await VerifyAndRefresh(pending);
            Render(0);
        });
    }
    async Task VerifyAndRefresh(Session session)
    {
        if(session.Items.Any(BackgroundCheck.Applies)){
            ShowProgress("Checking background apps","PowerShell and Plyfinch are checking which apps are still running.");
            await Task.Run(()=>BackgroundCheck.Verify(session.Items));
        }
        await Task.Run(()=>vault.Write(db));
        apps=await Task.Run(Desktop.Scan);
    }
    static string CheckSummary(Session session)
    {
        var apps=session.Items.Where(BackgroundCheck.Applies).ToList();
        int verified=apps.Count(t=>t.Status==BackgroundCheck.Verified);
        int running=apps.Count(t=>t.Status is BackgroundCheck.Running or BackgroundCheck.Visible);
        int other=session.Items.Count(t=>!BackgroundCheck.Applies(t) && t.Status is not ("Closed" or "Tabs parked"));
        if(running>0){
            var first=apps.First(t=>t.Status is BackgroundCheck.Running or BackgroundCheck.Visible).Name;
            return running==1 && first.Length<26?$"{first} is still running. Check the app or its tray menu, then use View saved items."
                :$"{running} still running. Quit tray apps manually, then check again under View saved items.";
        }
        if(verified!=apps.Count || other!=0)return "Some items need a second look. Open View saved items to check their status.";
        return verified>0?$"{verified} app{(verified==1?"":"s")} verified closed. Running apps are listed below."
            :$"{session.Items.Count} saved at {session.Created:t}. Running apps are listed below.";
    }
    int activePage;
    void Active(Session session)
    {
        Mode.Text="Gaming mode";
        TitleLine.Text=session.Name;
        TitleLine.ToolTip=session.Name;
        Description.Text=$"{session.Items.Count} saved at {session.Created:t}. Restore when you’re done.";
        HeroActions.Children.Add(ButtonFor("Back to workspace","layout-dashboard",()=>Render(0)));
        Filters.Children.Add(Label("Saved workspace",17,Light,true));
        Add(Tools,ButtonFor("Quit to play","\uE7E8",()=>QuitToPlay(session)));
        if(System.IO.File.Exists(Bridge.Helper))
            Add(Tools,ButtonFor("Minimize to tray","\uE921",MinimizeToTray));
        const int pageSize=20;
        int pages=Math.Max(1,(session.Items.Count+pageSize-1)/pageSize);
        activePage=Math.Clamp(activePage,0,pages-1);
        if(pages>1){
            var prev=ButtonFor("Previous","",()=>{activePage--;Render(4);});
            var next=ButtonFor("Next","",()=>{activePage++;Render(4);});
            prev.IsEnabled=activePage>0;next.IsEnabled=activePage+1<pages;
            Add(BarRight,prev);Add(BarRight,Label($"{activePage+1} / {pages}"));Add(BarRight,next);
        }
        if(session.Items.Any(BackgroundCheck.Applies))
            Add(BarRight,ButtonFor("Check again","refresh-cw",()=>_=Run("Checking background apps…",async ()=>{
                await VerifyAndRefresh(session);
                Render(4);
            })));
        foreach(var t in session.Items.Skip(activePage*pageSize).Take(pageSize))
            Rows.Children.Add(new Border{Child=Row(t,true),Padding=new Thickness(15,11,15,11),Background=Paint(Panel),Margin=new Thickness(0,0,0,3),CornerRadius=new CornerRadius(6)});
        Summary.Text="Gaming mode active";
        Note.Text=session.Items.Any(t=>t.Status==BackgroundCheck.Unknown)
            ?"Verification unavailable. Check Task Manager or try again."
            :session.Items.Any(t=>t.Status is BackgroundCheck.Running or BackgroundCheck.Visible or BackgroundCheck.Changed)
            ?"Check app prompts and tray menus, then check again."
            :"Minimize to free memory. Click the Plyfinch icon in the tray to return.";
        Add(Actions,ButtonFor("End mode","",EndMode));
        Add(Actions,ButtonFor("Restore workspace","\uE777",()=>Restore(session),true));
    }
    void EndMode(){
        if(!Ask(new Prompt("End gaming mode?","Keep the saved snapshot in History without reopening anything.","End mode","pause")))return;
        if(EditLibrary(next=>next.Active=null)){
            Render(0);
            _=RefreshApps();
        }
    }
    async void QuitToPlay(Session session)
    {
        var profiles=session.Items.Where(t=>t.Browser).ToArray();
        if(!Ask(new Prompt("Quit to play?", "Your workspace will stay on disk. Open Plyfinch again to restore it."+
            (profiles.Length==0?"":"\n\nPlyfinch will also close its temporary browser tabs. Reopen the matching browser profiles and click the extension before restoring."),"Quit to play","power")))return;
        bool verified=false;
        await Run("Checking your saved workspace…",async ()=>{
            if(vault.Read().Active!=session.Id)throw new System.IO.IOException("No saved gaming session found.");
            vault.Load(session);
            var connected=bridge.Targets.Select(t=>t.Profile).ToHashSet();
            foreach(var t in profiles.Where(t=>connected.Contains(t.Profile))){
                try{await bridge.Send(t,"release",session.Id);}
                catch(System.IO.IOException) when(!bridge.Targets.Any(p=>p.Profile==t.Profile)){
                    // Closing the last Chrome window can disconnect the host before its reply.
                }
            }
            verified=true;
        });
        if(verified)Close();
    }
    void Restore(Session session)
    {
        if(db.Pending!=null&&session.Id!=db.Active){Alert("Restore or end your active gaming session first.");return;}
        _=Run("Restoring workspace…",async ()=>{
            var issues=new List<string>();
            var snapshot=vault.Load(session);
            foreach(var t in snapshot.Items){
                try {
                    t.Status=t.Browser?(await bridge.Send(t,"restore",session.Id)).GetString()!:await Desktop.Open(t);
                    if(t.Status is "App missing" or "Launch failed" or "Folder unavailable" or "Check Explorer" or "Launch requested" or "Window requested")
                        issues.Add(t.Name+" — "+t.Status);
                }catch(Exception ex){
                    t.Status=t.Browser?"Reconnect browser":"Could not open";
                    issues.Add(t.Name+" — "+ex.Message);
                }
            }
            if(issues.Count==0){
                db.Active=null;
                if(db.Interrupted==session.Id)db.Interrupted=null;
                if(db.UndoSwitch==session.Id)db.UndoSwitch=null;
                if(!string.IsNullOrEmpty(session.Profile)&&db.Profiles.TryGetValue(session.Profile,out var keys)){
                    db.Current=session.Profile;
                    selected.Clear();selected.UnionWith(keys);
                }
            }
            else if(session.Id==db.Active)
                for(int i=0;i<session.Items.Count;i++)session.Items[i].Status=snapshot.Items[i].Status;
            vault.Write(db);
            apps=await Task.Run(Desktop.Scan);
            filter=0;search="";
            Render(issues.Count>0 && db.Pending!=null?4:0);
            if(issues.Count>0) Alert("Check these items before retrying. Your snapshot is still saved.\n\n"+string.Join("\n",issues));
            else if(db.Pending==null){Summary.Text="Workspace restored";Note.Text="Your snapshot is still available in History.";}
        });
    }
}
