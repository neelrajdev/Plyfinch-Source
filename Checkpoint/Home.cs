using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Checkpoint;

public partial class MainWindow
{
    string launchWorkspace="";
    string notice="";
    void Templates(){
        Add(Tools,ButtonFor("Workspaces","layers",()=>Render(2)));
        Paragraph("Start with a routine","Review the suggested running apps before creating a workspace. Add specific launch items and projects from its details.");
        foreach(var (title,icon,help,patterns) in new[]{
            ("Development","braces","Open a code project, terminal and documentation.","Code.exe|devenv.exe|idea64.exe|studio64.exe"),
            ("Study","book-open","Combine textbooks, lecture tabs and course notes.","AcroRd32.exe|Acrobat.exe|Obsidian.exe|Notion.exe"),
            ("Gaming","gamepad-2","Pin your game and keep your voice chat open.","Discord.exe|Steam.exe|EpicGamesLauncher.exe"),
            ("Creative","sparkles","Gather project assets and design tools.","Figma.exe|Photoshop.exe|Illustrator.exe|blender.exe"),
            ("Office","briefcase-business","Group email, documents and team chat.","outlook.exe|olk.exe|WINWORD.EXE|EXCEL.EXE|ms-teams.exe|slack.exe"),
            ("Entertainment","headphones","Bring music, video and chat together.","Spotify.exe|vlc.exe|Discord.exe"),
            ("Meeting","monitor","Prepare the call and your slides.","Zoom.exe|ms-teams.exe|POWERPNT.EXE"),
            ("End of day","flag","Collect your running apps and add a note for tomorrow.","*")
        }){
            Card(title,help,ButtonFor("Use",icon,()=>{
                var matches=Available.Where(t=>patterns=="*"||patterns.Split('|').Contains(System.IO.Path.GetFileName(t.Path),StringComparer.OrdinalIgnoreCase)).ToList();
                var copy=matches.Count==0?"No matching apps are currently open. Add launch items after creating the workspace.":
                    "Keep these items in the workspace. Nothing will be launched or closed.\n\n"+string.Join(", ",matches.Select(t=>t.Name));
                var prompt=new Prompt("Create workspace",copy,"Create","layers").WithInput("Workspace name",title,
                    value=>db.Profiles.Keys.Contains(value,StringComparer.OrdinalIgnoreCase)?"Choose a unique workspace name.":null);
                if(matches.Count>0)prompt.WithOption("Use the suggested apps",true);
                if(!Ask(prompt))return;
                if(EditLibrary(next=>{
                    next.SetSelection(prompt.Value,prompt.ReplaceSelection?matches:[]);
                    next.ProfileIcons[prompt.Value]=icon;
                }))Details(prompt.Value);
            }));
        }
    }
    Session? Latest(string name)=>db.Sessions.FirstOrDefault(s=>s.Profile==name);
    void Details(string name){launchWorkspace=name;Render(11);}
    void SectionBar(string label,string action,Action click){
        var bar=new DockPanel{Margin=new Thickness(0,15,0,9)};
        var b=ButtonFor(action,"",click,quiet:true);
        b.Padding=new Thickness(9,6,9,6);
        b.Foreground=Paint(Accent);
        DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);
        bar.Children.Add(Label(label,17,Light,true));
        Rows.Children.Add(bar);
    }
    void Home(){
        var recent=db.Pending??db.Sessions.FirstOrDefault(s=>s.Id==db.Interrupted)??db.Sessions.FirstOrDefault();
        Add(Tools,ButtonFor("Quick actions","search",Launcher));
        Add(Tools,ButtonFor("Save desktop","bookmark-plus",SaveDesktop,true));
        Mode.Text=db.Pending!=null?"Gaming mode active":recent==null?"Your first workspace":
            db.Interrupted==recent.Id?"Recovery available":"Last saved   ·   "+Stamp(recent);
        TitleLine.Text=recent?.Name??"Start your day";
        TitleLine.ToolTip=TitleLine.Text;
        string desc=recent==null?"Choose apps, folders and tabs to save your first workspace.":
            recent.Note!=""?"Next up   "+recent.Note:recent.Preview;
        Description.Text=desc.Length>75?desc[..72]+"…":desc;
        Description.ToolTip=desc;
        HeroActions.Children.Add(recent==null?ButtonFor("Choose apps","plus",()=>Render(0),true)
            :ButtonFor("Resume","rotate-ccw",()=>ConfirmRestore(recent),true));
        if(recent!=null){
            var browse=ButtonFor(db.Pending!=null?"View saved items":"Choose items","",()=>{
                if(db.Pending!=null)Render(4);else InspectSnapshot(recent);
            });
            browse.Margin=new Thickness(0,8,0,0);
            HeroActions.Children.Add(browse);
        }
        if(notice.Length>0)Card("Workspace activity",notice,SmallAction("Dismiss","x",()=>{notice="";Render(5);}));
        if(db.Pending==null && db.Sessions.FirstOrDefault(s=>s.Id==db.UndoSwitch) is {} last && recent?.Id!=last.Id)
            Card("Before your switch",last.Name+"  ·  "+Stamp(last),ButtonFor("Reopen","rotate-ccw",()=>ConfirmRestore(last)));
        SectionBar("Your workspaces","View all  ›",()=>Render(2));
        var cards=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
        Rows.Children.Add(cards);
        var mains=db.ChildrenOf(null).Take(6).ToList();
        foreach(var name in mains)cards.Children.Add(HomeCard(name));
        if(mains.Count==0){
            foreach(var shortcut in new (string title,string icon,string sub,Action action)[]{
                ("New workspace","plus","Start with your own apps",()=>ProfileEditor(null)),
                ("Use a template","layers","Explore eight routines",()=>Render(12)),
                ("Setup guide","book-open","Learn how to switch",()=>OpenGuide(0))}){
                var b=ButtonFor("","",shortcut.action);AutomationProperties.SetName(b,shortcut.title);
                var body=new StackPanel();
                var tile=Symbols.Tile(shortcut.icon,Accent,31);tile.HorizontalAlignment=HorizontalAlignment.Left;
                body.Children.Add(tile);var heading=Label(shortcut.title,14,Light,true);
                heading.Margin=new Thickness(0,11,0,4);body.Children.Add(heading);
                body.Children.Add(Label(shortcut.sub,12,Muted));
                b.Content=body;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                b.Background=Paint(Panel);b.BorderBrush=Palette.Get("Line");b.Margin=new Thickness(5,0,5,10);b.Padding=new Thickness(14);
                cards.Children.Add(b);
            }
        }else if(mains.Count<3 || mains.Count is 4 or 5){
            var create=ButtonFor("New workspace","plus",()=>ProfileEditor(null));
            create.Margin=new Thickness(5,0,5,10);create.MinHeight=116;
            create.Foreground=Paint("#BCBED1");create.Background=Paint(Panel);
            cards.Children.Add(create);
        }
        SectionBar("Recent snapshots","History  ›",()=>Render(1));
        foreach(var s in db.Sessions.Take(3))
            Card(s.Name,Stamp(s)+"  ·  "+(s.Note==""?s.Preview:s.Note),ButtonFor("Review","",()=>InspectSnapshot(s)));
        if(db.Sessions.Count==0)Card("Your history starts here","Save a desktop snapshot to return to it later.");
    }

    Border HomeCard(string name){
        var symbol=ProfileSymbol(name);
        var accent=Symbols.ColorOf(symbol);
        var color=db.Covers.GetValueOrDefault(name,accent);
        var root=new Grid();
        bool project=db.Parents.ContainsKey(name);
        var open=ButtonFor("","",()=>{if(project)Details(name);else OpenProjects(name);},quiet:true);
        AutomationProperties.SetName(open,(project?"Project details ":"Projects in ")+name);
        open.ToolTip=project?"View project details":"View projects in "+name;
        root.Children.Add(open);
        var body=new StackPanel{Margin=new Thickness(14,12,14,12)};
        var top=new DockPanel{LastChildFill=false};
        if(project){
            var remove=SmallAction("Delete project","trash-2",()=>RemoveProfile(name),true);
            DockPanel.SetDock(remove,Dock.Right);top.Children.Add(remove);
        }
        var gear=SmallAction(project?"Edit project apps":"Customize "+name,"pencil",()=>{
            if(project){launchWorkspace=name;Render(10);}else Details(name);
        });
        DockPanel.SetDock(gear,Dock.Right);top.Children.Add(gear);
        var icon=Symbols.Tile(symbol,color,33);
        icon.IsHitTestVisible=false;top.Children.Add(icon);
        if(!project && db.Current==name){
            var active=Label("Current",11.5,"#8BE1C8",true);
            active.IsHitTestVisible=false;
            Add(top,active,8);
        }
        body.Children.Add(top);
        var title=Label(name,16,Light,true);title.ToolTip=name;
        title.IsHitTestVisible=false;title.Margin=new Thickness(0,9,0,3);
        body.Children.Add(title);
        int count=db.Profiles[name].Count+(db.Extras.GetValueOrDefault(name)?.Count??0);
        var children=db.ChildrenOf(name).Count();
        string line=project?Contents(name):children>0?children+(children==1?" project":" projects")+"  ·  "+ItemCount(count):db.Notes.GetValueOrDefault(name,"");
        if(line=="")line=count==0?"Choose apps to begin":count+" saved item"+(count==1?"":"s");
        var sub=Label(line,12.6,"#B6B7CB");sub.IsHitTestVisible=false;body.Children.Add(sub);
        open.ToolTip+="\n"+line;
        var start=LaunchButton(name);
        start.Padding=new Thickness(5,6,5,6);
        start.Margin=new Thickness(0,13,0,0);

        body.Children.Add(start);
        root.Children.Add(body);
        var card=new Border{Child=root,Background=new LinearGradientBrush(Palette.Mix(Paint(Panel).Color,Paint(color).Color,.105),Paint(Panel).Color,115),
            BorderThickness=new Thickness(1),BorderBrush=Symbols.Tint(color,83),CornerRadius=new CornerRadius(14),
            Margin=new Thickness(5,0,5,10)};
        EnableOrdering(card,name);
        return card;
    }

    void EnableOrdering(FrameworkElement element,string name){
        const string format="Checkpoint.Workspace.Name";
        Point? down=null;
        element.AllowDrop=true;
        element.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(element);
        element.PreviewMouseMove+=(_,e)=>{
            if(down==null || e.LeftButton!=MouseButtonState.Pressed || (e.GetPosition(element)-down.Value).Length<9)return;
            down=null;
            DragDrop.DoDragDrop(element,new DataObject(format,name),DragDropEffects.Move);
        };
        element.Drop+=(_,e)=>{
            if(e.Data.GetData(format) is not string from || from==name || !db.Order.Contains(from))return;
            e.Handled=true;
            if(EditLibrary(next=>{
                int index=next.Order.IndexOf(name);
                next.Order.Remove(from);next.Order.Insert(index,from);
            }))Render(page);
        };
    }

    void WorkspaceDetails(){
        var name=launchWorkspace;
        Add(Tools,ButtonFor("Projects","layers",()=>BackToGroup(name)));
        Add(Tools,ButtonFor("Edit","pencil",()=>ProfileEditor(name)));
        Paragraph(db.Breadcrumb(name),"Launch opens only this setup. Switch lets you save and optionally close outgoing apps.");
        Card("Launch button","Choose a label, icon and matching color.",
            SmallAction("Customize launch button","palette",()=>CustomizeLaunch(name)),LaunchButton(name));
        if(notice!="" && notice!=discoveryReport)Card("Workspace activity",notice,SmallAction("Dismiss","x",()=>{notice="";Render(11);}));
        KeyCard(name);
        var note=db.Notes.GetValueOrDefault(name,"");
        Card("Next up",note==""?"Leave a note for your future self.":note,
            ButtonFor("Write note","pencil",()=>{
                var prompt=new Prompt("Next up","This note will be saved with future snapshots.","Save note","bookmark")
                    .OptionalText("Resume note",note);
                if(Ask(prompt)&&EditLibrary(next=>next.Notes[name]=prompt.Value))Render(11);
            }));
        var extra=db.Extras.GetValueOrDefault(name)?.Count??0;
        Card("Launch items",extra==0?"Add apps, files and project shortcuts.":Contents(name),ButtonFor("Manage","plus",()=>Render(10)));
        Card("Running selection",ItemCount(db.Profiles[name].Count)+" saved",ButtonFor("Browse","layers",()=>InspectProfile(name)),
            ButtonFor("Apply","",()=>ApplyProfile(name)));
        Paragraph("Workspace color","Pick a color for your workspace cover. Drag cards on Home to rearrange them.");
        var palette=new WrapPanel();
        foreach(var choice in Symbols.Choices){
            var b=SmallAction("Use "+choice.Label+" color",db.Covers.GetValueOrDefault(name,Symbols.ColorOf(ProfileSymbol(name)))==choice.Color?"check":"flag",()=>{
                if(EditLibrary(next=>next.Covers[name]=choice.Color))Render(11);
            });
            b.Background=Symbols.Tint(choice.Color,43);b.Foreground=Symbols.Tint(choice.Color);
            b.Margin=new Thickness(0,0,10,15);palette.Children.Add(b);
        }
        Rows.Children.Add(palette);
        var launch=ButtonFor("Switch workspace","arrow-right",()=>SwitchWorkspace(name),true);
        launch.IsEnabled=db.Pending==null;
        Rows.Children.Add(launch);
    }
    void SaveDesktop(){
        if(db.Pending!=null){Render(0);return;}
        _=Run("Checking your desktop…",async ()=>{
            apps=await Task.Run(Desktop.Scan);
            filter=0;search="";
            selected.Clear();selected.UnionWith(Available.Select(t=>t.Key));
            Render(0);
            Summary.Text="Review your desktop";
            Note.Text="Uncheck private items, then save a snapshot.";
        });
    }
    static string ItemCount(int count)=>count==1?"1 item":count+" items";
}
