using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Checkpoint;

public partial class MainWindow
{
    int historyPage;
    string ProfileSymbol(string? name)
    {
        var icon=db.ProfileIcons.GetValueOrDefault(name??"");
        return Symbols.Choices.Any(c=>c.Icon==icon)?icon!:"gamepad-2";
    }
    static Button SmallAction(string title,string symbol,Action click,bool danger=false)
    {
        var b=ButtonFor("",symbol,click,quiet:true);
        b.ToolTip=title;
        b.Foreground=Paint(danger?"#F5989E":"#C1C3D5");
        b.Padding=new Thickness(8);
        b.Width=36; b.Height=36;
        AutomationProperties.SetName(b,title);
        return b;
    }
    Button ProfileOpener(string name)
    {
        var open=ButtonFor("","",()=>OpenProjects(name),quiet:true);
        open.Padding=new Thickness(0);
        open.ToolTip="View "+name;
        AutomationProperties.SetName(open,"View workspace "+name);
        return open;
    }
    void LibraryRow(string name,string detail,string extra,string icon,bool active,params Button[] actions)
    {
        var color=Symbols.ColorOf(icon);
        var panel=new DockPanel();
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var button in actions)Add(buttons,button,4);
        DockPanel.SetDock(buttons,Dock.Right);
        panel.Children.Add(buttons);
        var tile=Symbols.Tile(icon,color,46);
        tile.IsHitTestVisible=false;
        panel.Children.Add(tile);
        var info=new StackPanel{Margin=new Thickness(14,0,10,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        var heading=new DockPanel{HorizontalAlignment=HorizontalAlignment.Left};
        if(active){
            var tag=new Border{Background=Symbols.Tint("#77DCC0",24),Padding=new Thickness(7,2,7,2),
                Margin=new Thickness(9,0,0,0),CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Center,
                Child=Label(page==1?"Active":"Current",12,"#89E3C8",true)};
            DockPanel.SetDock(tag,Dock.Right);
            heading.Children.Add(tag);
        }
        var title=Label(name,16,Light,true);
        title.ToolTip=name;
        heading.Children.Add(title);
        info.Children.Add(heading);
        var line=Label(detail,13,Muted);
        line.ToolTip=detail;line.Margin=new Thickness(0,4,0,0);
        info.Children.Add(line);
        if(extra!=""){
            var list=Label(extra,13,"#C3C3D4");
            list.Margin=new Thickness(0,3,0,0);list.ToolTip=extra;
            info.Children.Add(list);
        }
        panel.Children.Add(info);
        var content=new Grid();
        if(page==2){
            content.Children.Add(ProfileOpener(name));
            var arrow=Symbols.Draw("arrow-right",15,Muted);
            arrow.Margin=new Thickness(10,1,0,0);
            DockPanel.SetDock(arrow,Dock.Right);
            heading.Children.Insert(0,arrow);
        }
        panel.Margin=page==1?new Thickness(15,11,12,11):new Thickness(16,15,14,15);
        content.Children.Add(panel);
        var row=new Border{Child=content,Margin=new Thickness(0,0,0,10),
            CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1),
            Background=Paint(Panel),BorderBrush=active?Symbols.Tint(color,110):Paint("#2B2C37")};
        AutomationProperties.SetName(row,name);
        Rows.Children.Add(row);
    }
    bool EditLibrary(Action<Library> change)
    {
        // Leave the current screen and the on-disk index intact if persistence fails.
        var next=db with {WorkspaceKeys=new(db.WorkspaceKeys),Parents=new(db.Parents),LaunchStyles=new(db.LaunchStyles),ManualApps=[..db.ManualApps],Profiles=new(db.Profiles),ProfileIcons=new(db.ProfileIcons),ProfileLabels=new(db.ProfileLabels),
            Rules=[..db.Rules],Extras=db.Extras.ToDictionary(p=>p.Key,p=>p.Value.ToList()),Notes=new(db.Notes),Covers=new(db.Covers),Order=[..db.Order],
            Sessions=db.Sessions.Select(s=>s with {}).ToList()};
        try {
            change(next);
            vault.Write(next);
            bool keysChanged=!db.WorkspaceKeys.SequenceEqual(next.WorkspaceKeys);
            db=next;
            if(keysChanged)RefreshWorkspaceKeys();
            return true;
        } catch(Exception ex){Alert("Changes could not be saved.\n"+ex.Message);return false;}
    }
    void UpdateProfile()
    {
        var items=Chosen;
        if(!db.HasProfile || items.Count==0)return;
        var name=db.Current;
        var prompt=new Prompt("Update workspace?","Replace the saved selection with these items. Existing snapshots stay unchanged.\n\n"+
            string.Join(", ",items.Select(t=>t.Name)),"Update workspace","layers")
            .WithSubject(name,$"{db.Profiles[name].Count} saved  →  {items.Count} selected",ProfileSymbol(name),Symbols.ColorOf(ProfileSymbol(name)));
        if(Ask(prompt) && EditLibrary(next=>next.SetSelection(name,items))){
            selected.Clear();selected.UnionWith(db.Profiles[name]);
            Render(2);
        }
    }
    void ProfileEditor(string? previous,Session? source=null,string? parent=null)
    {
        bool create=previous==null;
        if(previous!=null)parent=db.Parents.GetValueOrDefault(previous);
        bool project=parent!=null;
        var items=project?new List<Target>():Chosen;
        if(source!=null){
            try{items=vault.Load(source).Items;}
            catch(Exception ex){Alert("Could not read the saved snapshot.\n"+ex.Message);return;}
        }
        var text=project?(create?"Add an independent setup to "+parent+". Choose apps and folders next.":"Rename this project or change its icon.")
            :source!=null?"Reuse the saved items from “"+source.Name+"”. This links the original snapshot without reopening anything."
            :create?items.Count==0?"Choose a name and icon. Open the workspace to add apps, folders and projects."
            :"Remember these items for next time. Apps stay open and no snapshot is created."
            :"Change the name or icon. Existing snapshots stay linked to this workspace.";
        if(create && items.Count>0)text+="\n\n"+string.Join(", ",items.Select(t=>t.Name));
        string? ValidateName(string name)=>db.Profiles.Keys.Any(k=>k!=previous && k.Equals(name,StringComparison.OrdinalIgnoreCase))
            ?"A workspace with this name already exists.":null;
        var prompt=new Prompt(project?(create?"New project":"Edit project"):(create?"New workspace":"Edit workspace"),
            text,create?(project?"Create project":"Create workspace"):"Save changes",create?"layers":"pencil")
            .WithInput(project?"Project name":"Workspace name",previous??source?.Name??"",ValidateName)
            .WithIcons(create?Symbols.Choices[db.Profiles.Count%Symbols.Choices.Length].Icon:ProfileSymbol(previous),
                !create && items.Count>0?items.Count:null);
        if(!Ask(prompt))return;
        string name=prompt.Value;
        var previousKeys=create?null:db.Profiles[previous!];
        if(!EditLibrary(next=>{
            if(previous!=null){
                next.MoveProjectLinks(previous,name);
                next.Profiles.Remove(previous);
                if(next.Extras.Remove(previous,out var extras))next.Extras[name]=extras;
                if(next.Covers.Remove(previous,out var cover))next.Covers[name]=cover;
                if(next.Notes.Remove(previous,out var note))next.Notes[name]=note;
                next.Order=next.Order.Select(n=>n==previous?name:n).ToList();
                next.Rules=next.Rules.Select(r=>r.Workspace==previous?r with {Workspace=name}:r).ToList();
                next.ProfileIcons.Remove(previous);
                if(next.ProfileLabels.Remove(previous,out var labels))next.ProfileLabels[name]=labels;
                foreach(var session in next.Sessions.Where(s=>s.Profile==previous))session.Profile=name;
            }
            if(source!=null){
                next.SetSelection(name,items.Where(t=>t.LaunchKind==null).ToList());
                next.Extras[name]=items.Where(t=>t.LaunchKind!=null).ToList();
                next.Notes[name]=source.Note;
            }
            else if(previousKeys==null||prompt.ReplaceSelection)next.SetSelection(name,items);
            else next.Profiles[name]=previousKeys;
            if(parent!=null)next.Parents[name]=parent;
            next.ProfileIcons[name]=prompt.Symbol;
            if(create && !project || next.Current==previous)next.Current=name;
            if(source!=null)next.Sessions.First(s=>s.Id==source.Id).Profile=name;
        }))return;
        if(create && !project || db.Current==name && prompt.ReplaceSelection){
            selected.Clear();selected.UnionWith(db.Profiles[name]);
        }
        if(project && create){launchWorkspace=name;Render(10);}
        else if(project)OpenProjects(parent!);
        else if(!create && page==11)Details(name);
        else Render(2);
    }
    void RemoveProfile(string name)
    {
        var icon=ProfileSymbol(name);
        int count=db.Sessions.Count(s=>s.Profile==name);
        string? parent=db.Parents.GetValueOrDefault(name);
        var question=new Prompt(parent==null?"Delete workspace?":"Delete project?","This removes the workspace, its shortcuts and rules. Your snapshots and open apps will stay untouched."+
            (db.ChildrenOf(name).Any()?" Its projects will become independent workspaces.":""),
            parent==null?"Delete workspace":"Delete project","trash-2",danger:true)
            .WithSubject(name,$"{db.Profiles[name].Count} selected  ·  {count} saved snapshot{(count==1?"":"s")}",icon,Symbols.ColorOf(icon));
        if(!Ask(question))return;
        bool current=db.Current==name;
        if(!EditLibrary(next=>{
            next.MoveProjectLinks(name,null);
            next.Profiles.Remove(name);
            next.Extras.Remove(name);
            next.Covers.Remove(name);
            next.Notes.Remove(name);
            next.Rules.RemoveAll(r=>r.Workspace==name);
            next.ProfileIcons.Remove(name);
            next.ProfileLabels.Remove(name);
            foreach(var s in next.Sessions.Where(s=>s.Profile==name))s.Profile="";
            if(current)next.Current=next.Profiles.Keys.FirstOrDefault()??"";
        }))return;
        if(current){selected.Clear();if(db.HasProfile)selected.UnionWith(db.Profiles[db.Current]);}
        if(parent!=null)OpenProjects(parent);else Render(2);
    }
    void ApplyProfile(string name)
    {
        if(!EditLibrary(next=>next.Current=name))return;
        selected.Clear();selected.UnionWith(db.Profiles[name]);
        filter=0;search="";
        Render(0);
    }
    void Profiles()
    {
        Add(Tools,LayoutSwitch());
        Add(Tools,ButtonFor("Templates","",()=>Render(12)));
        Add(Tools,ButtonFor("New workspace","plus",()=>ProfileEditor(null),true));
        if(db.Profiles.Count==0){
            var empty=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(12,70,12,0)};
            empty.Children.Add(Symbols.Tile("layers","#B9A5FF",60));
            var title=Label("No workspaces yet",21,Light,true);
            title.HorizontalAlignment=HorizontalAlignment.Center;
            title.Margin=new Thickness(0,18,0,8);
            empty.Children.Add(title);
            var help=Label("Create a workspace to reuse an app selection, or save a snapshot directly from Running apps.",14,Muted);
            help.TextAlignment=TextAlignment.Center;help.TextWrapping=TextWrapping.Wrap;help.MaxWidth=362;help.LineHeight=21;
            empty.Children.Add(help);
            Rows.Children.Add(empty);
            return;
        }
        Paragraph("Your setups","Open a workspace to see its projects. Launch opens its items. Apply selects running apps. The list icon previews saved items.");
        if(notice!="" && notice!=discoveryReport)Card("Workspace activity",notice,SmallAction("Dismiss","x",()=>{notice="";Render(2);}));
        var chosen=Chosen;
        if(chosen.Count>0 && SelectionChanged(chosen)){
            Card($"{chosen.Count} checked in Running apps",$"Your selection differs from “{db.Current}”.",
                ButtonFor("Update workspace","layers",UpdateProfile));
        }
        var running=Available.Select(t=>t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        UniformGrid? grid=null;
        if(db.GridProfiles){
            grid=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
            Rows.Children.Add(grid);
        }
        foreach(var name in db.ChildrenOf(null).OrderByDescending(n=>n==db.Current)){
            var keys=db.Profiles[name];
            var latest=db.Sessions.FirstOrDefault(s=>s.Profile==name);
            var remove=SmallAction("Delete workspace","trash-2",()=>RemoveProfile(name),true);
            var edit=SmallAction("Edit workspace","pencil",()=>ProfileEditor(name));
            var manage=SmallAction("Preview "+name,"list",()=>InspectProfile(name));
            var apply=ButtonFor("Apply","",()=>ApplyProfile(name));
            apply.ToolTip="Select matching apps in Running apps";
            var restore=LaunchButton(name);
            int extra=db.Extras.GetValueOrDefault(name)?.Count??0;
            if(grid==null){restore.MinWidth=106;restore.MaxWidth=145;}
            var summary=latest==null?"No saved snapshot":$"Latest snapshot · {latest.Name}  ·  {latest.Created:dd MMM, h:mm tt}";
            var detail=ItemCount(keys.Count+extra)+"  ·  "+keys.Concat(db.Extras.GetValueOrDefault(name)?.Select(t=>t.Key)??[]).Count(running.Contains)+" running";
            if(db.WorkspaceKeys.TryGetValue(name,out var shortcut))summary=shortcut+"   ·   "+summary;
            int projects=db.ChildrenOf(name).Count();
            if(projects>0)detail+="  ·  "+projects+(projects==1?" project":" projects");
            if(grid==null)LibraryRow(name,detail,summary,ProfileSymbol(name),db.Current==name,manage,edit,remove,apply,restore);
            else grid.Children.Add(ProfileCard(name,detail,latest,edit,remove,apply,restore,manage));
        }
    }
    Border LayoutSwitch()
    {
        var group=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(bool grid in new[]{false,true}){
            var title=grid?"Grid view":"List view";
            var button=SmallAction(title,grid?"grid-2x2":"list",()=>{
                if(db.GridProfiles==grid)return;
                if(EditLibrary(next=>next.GridProfiles=grid)){
                    Render(2);
                    var modes=(StackPanel)((Border)Tools.Children[0]).Child;
                    modes.Children[grid?1:0].Focus();
                }
            });
            bool selected=db.GridProfiles==grid;
            button.Width=40;button.Height=34;
            button.Background=selected?Paint("#3C2C2A"):Brushes.Transparent;
            button.Foreground=Paint(selected?Accent:Muted);
            AutomationProperties.SetItemStatus(button,selected?"Selected":"");
            group.Children.Add(button);
        }
        return new Border{Background=Paint(Panel),BorderBrush=Paint("#343540"),BorderThickness=new Thickness(1),
            Child=group,Padding=new Thickness(3),CornerRadius=new CornerRadius(11),VerticalAlignment=VerticalAlignment.Center};
    }
    Border ProfileCard(string name,string detail,Session? latest,Button edit,Button remove,Button apply,Button restore,Button manage)
    {
        string icon=ProfileSymbol(name),accent=Symbols.ColorOf(icon);
        bool current=db.Current==name;
        var surface=new Grid();
        surface.Children.Add(ProfileOpener(name));
        var stack=new StackPanel{Margin=new Thickness(13,13,13,14)};
        var header=new DockPanel();
        foreach(var action in new[]{remove,edit,manage}){
            action.Width=30;action.Height=32;action.Padding=new Thickness(5);
            DockPanel.SetDock(action,Dock.Right);
            header.Children.Add(action);
        }
        var tile=Symbols.Tile(icon,accent,38);tile.IsHitTestVisible=false;
        header.Children.Add(tile);
        var tag=Label(current?"Here":"",11,"#83E5C7",true);
        tag.IsHitTestVisible=false;
        tag.Margin=new Thickness(7,0,0,0);
        header.Children.Add(tag);
        stack.Children.Add(header);

        var details=new StackPanel{IsHitTestVisible=false,Margin=new Thickness(1,12,1,15)};
        var heading=new DockPanel();
        var arrow=Symbols.Draw("arrow-right",16,Muted);DockPanel.SetDock(arrow,Dock.Right);heading.Children.Add(arrow);
        heading.Children.Add(Label(name,17,Light,true));
        details.Children.Add(heading);
        var counts=Label(detail,13,"#C8C8D7");
        counts.Margin=new Thickness(0,4,0,5);
        details.Children.Add(counts);
        details.Children.Add(Label(latest==null?"No snapshots yet":latest.Created.ToString("dd MMM yyyy  ·  h:mm tt"),12.5,Muted));
        stack.Children.Add(details);

        var actions=new Grid{Height=36};
        actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
        actions.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
        apply.Padding=restore.Padding=new Thickness(2,0,2,0);
        apply.FontSize=restore.FontSize=13;
        apply.Margin=new Thickness(0,0,6,0);
        Grid.SetColumn(restore,1);
        actions.Children.Add(apply);actions.Children.Add(restore);
        stack.Children.Add(actions);
        surface.Children.Add(stack);
        var card=new Border{
            Child=surface,Margin=new Thickness(5,0,5,11),BorderThickness=new Thickness(1),
            Background=Paint(Panel),BorderBrush=current?Symbols.Tint(accent,145):Paint("#30313C"),CornerRadius=new CornerRadius(13)};
        AutomationProperties.SetName(card,name);
        EnableOrdering(card,name);
        return card;
    }
    static string Stamp(Session s)=>s.Created.ToString("dd MMM yyyy  ·  h:mm tt");
    static Prompt SessionPrompt(Session s,string title,string body,string action,string icon,bool danger=false)
        =>new Prompt(title,body,action,icon,danger).WithSubject(s.Name,Stamp(s),"history","#B9A5FF");
    void ConfirmRestore(Session s)
    {
        if(Ask(SessionPrompt(s,"Restore snapshot?","Reopen the saved apps and browser tabs?\n\n"+s.Preview,"Restore","rotate-ccw")))Restore(s);
    }
    void RenameSession(Session s)
    {
        var prompt=new Prompt("Rename snapshot","Choose a name you’ll recognize in your snapshot history.","Save changes","pencil")
            .WithInput("Snapshot name",s.Name);
        if(Ask(prompt) && EditLibrary(next=>next.Sessions.First(item=>item.Id==s.Id).Name=prompt.Value))Render(1);
    }
    void RemoveSession(Session s)
    {
        if(!Ask(SessionPrompt(s,"Delete snapshot?","This permanently deletes the saved snapshot. Your running apps and open tabs will stay open.",
            "Delete snapshot","trash-2",true)))return;
        try {vault.Delete(db,s);}catch(Exception ex){Alert(ex.Message);}
        Render(1);
    }
    void ClearHistory(){
        if(db.Sessions.Count==0 || db.Active!=null || db.Interrupted!=null)return;
        int count=db.Sessions.Count;
        var confirm=new Prompt("Delete all history?",
            $"Permanently remove {count} snapshot{(count==1?"":"s")} from every page, including manual saves, automatic saves and any undo snapshot? Your workspaces and running apps will stay as they are.",
            "Delete all","trash-2",danger:true);
        if(!Ask(confirm))return;
        try{
            int failed=vault.ClearHistory(db);
            historyPage=0;
            inspected=null;
            if(failed!=0)Alert($"History cleared. Windows could not remove {failed} encrypted files from storage.");
        }catch(Exception ex){Alert(ex.Message);}
        Render(1);
    }
    void History()
    {
        var clear=ButtonFor("Delete all","trash-2",ClearHistory);
        clear.Foreground=Paint("#F5989E");
        clear.IsEnabled=db.Sessions.Count>0 && db.Active==null && db.Interrupted==null;
        clear.ToolTip=db.Active!=null || db.Interrupted!=null?"Finish recovery or end gaming mode first.":"Delete all saved snapshots across every page";
        ToolTipService.SetShowOnDisabled(clear,true);
        Add(Tools,clear);
        if(db.Sessions.Count>0){
            int auto=db.Sessions.Count(s=>s.Automatic);
            var count=Label($"{db.Sessions.Count} saved   /   {db.Sessions.Count-auto} manual   /   {auto} automatic",13,Muted);
            count.Margin=new Thickness(0,0,0,16);Rows.Children.Add(count);
        }
        if(db.Sessions.Count==0)Paragraph("No snapshots yet","Select apps in Running apps and choose Save snapshot to keep everything open.");
        if(db.Pending!=null)Add(Tools,ButtonFor("Gaming session","gamepad-2",()=>Render(4)));
        const int pageSize=15;
        int pages=Math.Max(1,(db.Sessions.Count+pageSize-1)/pageSize);
        historyPage=Math.Clamp(historyPage,0,pages-1);
        if(pages>1){
            var prev=ButtonFor("Previous","",()=>{historyPage--;Render(1);});
            var next=ButtonFor("Next","",()=>{historyPage++;Render(1);});
            prev.IsEnabled=historyPage>0;next.IsEnabled=historyPage+1<pages;
            Add(Tools,prev);Add(Tools,Label($"{historyPage+1} / {pages}"));Add(Tools,next);
        }
        DateTime? day=null;
        foreach(var s in db.Sessions.Skip(historyPage*pageSize).Take(pageSize)){
            if(day!=s.Created.Date){
                day=s.Created.Date;
                var label=Label(day==DateTime.Today?"Today":day==DateTime.Today.AddDays(-1)?"Yesterday":s.Created.ToString("dddd, d MMMM yyyy"),15,Light,true);
                label.Margin=new Thickness(0,4,0,12);Rows.Children.Add(label);
            }
            var remove=SmallAction("Delete snapshot","trash-2",()=>RemoveSession(s),true);
            remove.IsEnabled=s.Id!=db.Active && s.Id!=db.Interrupted;
            var rename=SmallAction("Rename snapshot","pencil",()=>RenameSession(s));
            bool standalone=string.IsNullOrEmpty(s.Profile);
            var stamp=s.Created.ToString("h:mm tt")+(s.Automatic?"  ·  Auto":"")+(standalone?"  ·  No workspace":"  ·  "+s.Profile);
            var restore=ButtonFor("Restore","rotate-ccw",()=>ConfirmRestore(s));
            restore.Foreground=Paint(Accent);restore.Background=Paint("#382927");
            restore.IsEnabled=db.Active==null || db.Active==s.Id;
            if(!restore.IsEnabled){
                restore.ToolTip="End gaming mode or restore the active snapshot first.";
                ToolTipService.SetShowOnDisabled(restore,true);
            }
            var actions=new List<Button>{SmallAction("Choose items","list",()=>InspectSnapshot(s)),rename,remove};
            if(standalone)actions.Add(SmallAction("Make workspace","layers",()=>ProfileEditor(null,s)));
            actions.Add(restore);
            LibraryRow(s.Name,stamp,s.Note.Length==0?s.Preview:"Next up  ·  "+s.Note,string.IsNullOrEmpty(s.Profile)?"history":ProfileSymbol(s.Profile),s.Id==db.Active,
                actions.ToArray());
        }
    }
}
