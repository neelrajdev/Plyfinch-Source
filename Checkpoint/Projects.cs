using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

namespace Checkpoint;

public partial class MainWindow
{
    string projectParent="";
    void OpenProjects(string name){
        projectParent=name;
        Render(17);
    }
    void BackToGroup(string name){
        if(db.Parents.TryGetValue(name,out var parent))OpenProjects(parent);
        else OpenProjects(name);
    }
    string Contents(string name){
        var labels=(db.ProfileLabels.GetValueOrDefault(name)??[]).Select(a=>a.Name);
        var extras=(db.Extras.GetValueOrDefault(name)??[]).Select(t=>t.ProjectPath!=null?t.Name+" · "+System.IO.Path.GetFileName(t.ProjectPath):t.Name);
        var names=extras.Concat(labels).ToList();
        if(names.Count==0)return db.Profiles[name].Count==0?"No items yet":ItemCount(db.Profiles[name].Count);
        return string.Join(", ",names.Take(3))+(names.Count>3?$"  +{names.Count-3}":"");
    }
    LaunchStyle StyleFor(string name)=>db.LaunchStyles.GetValueOrDefault(name) ??
        new("Launch","arrow-right",db.Covers.GetValueOrDefault(name,Symbols.ColorOf(ProfileSymbol(name))));
    void CustomizeLaunch(string name){
        var style=StyleFor(name);
        var prompt=new Prompt("Launch button","Name this action and choose an icon with its matching color.","Save button","palette")
            .WithInput("Button label",style.Label,value=>value.Length>18?"Use 18 characters or fewer.":null)
            .WithIcons(style.Icon=="arrow-right"?ProfileSymbol(name):style.Icon,null);
        if(!Ask(prompt))return;
        if(EditLibrary(next=>next.LaunchStyles[name]=new(prompt.Value,prompt.Symbol,Symbols.ColorOf(prompt.Symbol))))Render(11);
    }
    Button LaunchButton(string name){
        var style=StyleFor(name);
        bool empty=db.Profiles[name].Count+(db.Extras.GetValueOrDefault(name)?.Count??0)==0;
        var b=ButtonFor(empty?"Add apps":style.Label,empty?"plus":style.Icon,()=>{
            if(empty){launchWorkspace=name;Render(10);}
            else LaunchOnly(name);
        });
        b.ToolTip=empty?"Choose apps for "+name:"Open "+db.Breadcrumb(name)+" without closing anything";
        if(db.WorkspaceKeys.TryGetValue(name,out var chord))b.ToolTip+="\n"+chord+(inactiveKeys.Contains(name)?" (unavailable)":"");
        b.IsEnabled=empty || db.Pending==null;
        if(!b.IsEnabled){b.ToolTip="End gaming mode first.";ToolTipService.SetShowOnDisabled(b,true);}
        b.Padding=new Thickness(7,8,7,8);
        b.Foreground=Symbols.Tint(style.Color);
        b.Background=Symbols.Tint(style.Color,32);
        b.HorizontalContentAlignment=HorizontalAlignment.Center;
        var text=(TextBlock)((StackPanel)b.Content).Children[1];
        text.TextTrimming=TextTrimming.CharacterEllipsis;
        b.SizeChanged+=(_,_)=>text.MaxWidth=Math.Max(0,b.ActualWidth-48);
        return b;
    }
    static async Task<List<string>> LaunchTargets(List<Target> requested,Guid id,Bridge bridge){
            var issues=new List<string>();
            
            // Each project is independent. Never call Save, Close, or Switch here.
            foreach(var batch in requested.Where(t=>!t.Browser).Chunk(4)){
                var results=await Task.WhenAll(batch.Select(item=>Task.Run(async ()=>{
                    try{
                        string result=await Desktop.Open(item);
                        return result is "App missing" or "Launch failed" or "Folder unavailable" or "Check Explorer"
                            ?item.Name+" — "+result:null;
                    }catch(Exception e){return item.Name+" — "+e.Message;}
                })));
                issues.AddRange(results.OfType<string>());
            }
            foreach(var browser in requested.Where(t=>t.Browser)){
                if(browser.Snapshot!=null && bridge.Count(browser.Profile!)>0)
                    browser.Snapshot=System.Text.Json.JsonSerializer.SerializeToElement(new{partial=true,windows=browser.Snapshot.Value.GetProperty("windows")});
                try{
                    if(browser.Snapshot==null)throw new System.IO.IOException("Save a snapshot with this browser connected first.");
                    await bridge.Send(browser,"restore",id);
                }catch(Exception e){issues.Add(browser.Name+" — "+e.Message);}
            }
            return issues;
    }
    void LaunchOnly(string name){
        if(db.Pending!=null || !db.Profiles.ContainsKey(name))return;
        _=Run("Launching "+name,async ()=>{
            ShowProgress("Opening "+name,"Your other apps will stay open.");
            var requested=Requested(name).DistinctBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).Select(t=>t with {}).ToList();
            if(requested.Count==0){launchWorkspace=name;Render(10);return;}
            var issues=await LaunchTargets(requested,Latest(name)?.Id??Guid.NewGuid(),bridge);
            notice=db.Breadcrumb(name)+$"   ·   {requested.Count-issues.Count} of {requested.Count} requested";
            deferLiveScan=true;
            Render(page);
            HideProgress();
            if(issues.Count>0)Alert("Some items need attention.\n\n"+string.Join("\n",issues));
        });
    }

    void Projects(){
        string name=projectParent;
        if(!db.Profiles.ContainsKey(name)){Render(2);return;}
        Add(Tools,ButtonFor("Workspaces","layers",()=>Render(2)));
        Add(Tools,ButtonFor("New project","plus",()=>ProfileEditor(null,parent:name),true));
        var content=new DockPanel{Margin=new Thickness(0,0,0,8)};
        var launch=LaunchButton(name);
        launch.MinWidth=124;launch.MaxWidth=215;launch.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(launch,Dock.Right);content.Children.Add(launch);
        var settings=SmallAction("Workspace details","settings-2",()=>Details(name));
        settings.Margin=new Thickness(0,0,12,0);
        DockPanel.SetDock(settings,Dock.Right);content.Children.Add(settings);
        var icon=ProfileSymbol(name);
        content.Children.Add(Symbols.Tile(icon,Symbols.ColorOf(icon),47));
        var intro=new StackPanel{Margin=new Thickness(14,0,14,0)};
        var title=Label(name,20,Light,true);title.ToolTip=name;intro.Children.Add(title);
        var summary=Label(Contents(name),13,Muted);summary.Margin=new Thickness(0,5,0,0);summary.ToolTip=summary.Text;
        intro.Children.Add(summary);content.Children.Add(intro);
        Rows.Children.Add(new Border{Child=content,Padding=new Thickness(18,18,18,10),CornerRadius=new CornerRadius(14),
            Background=Paint(Panel),BorderThickness=new Thickness(1),BorderBrush=Palette.Get("Line")});
        SectionBar("Projects","Edit main apps  ›",()=>{launchWorkspace=name;Render(10);});
        var hint=Label("Each project opens its own apps and folders. Launching the main workspace leaves projects closed.",13,Muted);
        hint.TextWrapping=TextWrapping.Wrap;
        hint.Margin=new Thickness(0,0,0,18);Rows.Children.Add(hint);
        var grid=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
        Rows.Children.Add(grid);
        foreach(string project in db.ChildrenOf(name))grid.Children.Add(HomeCard(project));
        var create=ButtonFor("Add project","plus",()=>ProfileEditor(null,parent:name));
        create.Margin=new Thickness(5,0,5,10);create.MinHeight=145;
        create.Foreground=Paint(Accent);create.Background=Paint(Panel);
        create.BorderBrush=Palette.Get("Line");
        grid.Children.Add(create);
        if(notice!="" && notice!=discoveryReport)Card("Workspace activity",notice,SmallAction("Dismiss","x",()=>{notice="";Render(17);}));
    }
}
