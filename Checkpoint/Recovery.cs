using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Checkpoint;

public static class TabSelection
{
    public static JsonElement Filter(JsonElement snapshot,HashSet<(int Window,int Group)> chosen)
    {
        var result=new JsonArray();
        int i=0;
        foreach(var original in snapshot.GetProperty("windows").EnumerateArray()){
            var window=JsonNode.Parse(original.GetRawText())!.AsObject();
            var tabs=window["tabs"]!.AsArray();
            var groups=window["groups"]?.AsArray();
            for(int j=tabs.Count-1;j>=0;j--){
                int id=tabs[j]!["group"]?.GetValue<int>()??-1;
                if(!chosen.Contains((i,id)))tabs.RemoveAt(j);
            }
            if(groups!=null)for(int j=groups.Count-1;j>=0;j--)
                if(!tabs.Any(t=>t!["group"]?.GetValue<int>()==groups[j]!["id"]!.GetValue<int>()))groups.RemoveAt(j);
            if(tabs.Count>0)result.Add(window);
            i++;
        }
        return JsonSerializer.SerializeToElement(new{partial=true,windows=result});
    }
}
public partial class MainWindow
{
    Session? inspected;
    void InspectSnapshot(Session header){
        try{inspected=vault.Load(header);Render(9);}
        catch(Exception e){Alert("Could not read this snapshot.\n"+e.Message);}
    }
    void Recovery(){
        var snapshot=inspected!;
        Add(Tools,ButtonFor("History","history",()=>Render(1)));
        var choices=new List<(Target Item,int Index,int Group,CheckBox Box)>();
        void Option(Target item,string title,int window=-1,int group=-1){
            var check=new CheckBox{Content=Label(title,14,Light,true),ToolTip=title};
            AutomationProperties.SetName(check,title);
            Rows.Children.Add(check);
            choices.Add((item,window,group,check));
        }
        void Recover(){
            var items=new List<Target>();
            foreach(var item in snapshot.Items){
                var pick=choices.Where(c=>ReferenceEquals(c.Item,item)&&c.Box.IsChecked==true).ToList();
                if(pick.Count==0)continue;
                var copy=item with {};
                if(item.Snapshot is {} data)copy.Snapshot=TabSelection.Filter(data,pick.Select(c=>(c.Index,c.Group)).ToHashSet());
                items.Add(copy);
            }
            if(items.Count==0){Alert("Check at least one item to restore.");return;}
            if(!Ask(new Prompt("Restore selected items?","Reopen only the checked items. The original snapshot stays intact.\n\n"+
                string.Join(", ",items.Select(i=>i.Name).Distinct()),"Restore","rotate-ccw")))return;
            _=Run("Restoring items…",async ()=>{
                ShowProgress("Restoring items","Opening your selection. The rest of the snapshot stays saved.");
                var issues=await OpenItems(items,Guid.NewGuid());
                apps=await Task.Run(Desktop.Scan);
                notice=$"Requested {items.Count} items from {snapshot.Name}";
                Render(5);HideProgress();
                if(issues.Count>0)Alert(string.Join("\n",issues));
            });
        }
        var restore=ButtonFor("Restore selected","rotate-ccw",Recover,true);
        restore.IsEnabled=db.Pending==null || db.Active==snapshot.Id;
        restore.ToolTip="Choosing part of a gaming snapshot keeps gaming mode active.";
        Add(Tools,restore);
        Paragraph(snapshot.Name,Stamp(snapshot)+"   ·   "+ItemCount(snapshot.Items.Count));
        LayoutPreview(snapshot);
        var note=snapshot.Note;
        Card("Next up",note==""?"Add a reminder for when you return.":note,ButtonFor("Note","pencil",()=>{
            var dialog=new Prompt("Resume note","Save a reminder with this snapshot.","Save note","bookmark").OptionalText("Next up",note);
            if(Ask(dialog)&&EditLibrary(next=>next.Sessions.First(s=>s.Id==snapshot.Id).Note=dialog.Value)){
                snapshot.Note=dialog.Value;Render(9);
            }
        }));
        var options=new StackPanel{Orientation=Orientation.Horizontal};
        Add(options,ButtonFor("Select all","check",()=>choices.ForEach(c=>c.Box.IsChecked=true)));
        Add(options,ButtonFor("Clear","",()=>choices.ForEach(c=>c.Box.IsChecked=false)));
        Rows.Children.Add(options);
        foreach(var item in snapshot.Items){
            if(!item.Browser || item.Snapshot is not {} data){
                Option(item,item.Name+"    ·    "+(item.Folder??item.Path));continue;
            }
            int index=0;
            foreach(var win in data.GetProperty("windows").EnumerateArray()){
                var heading=Label(item.Name+"   /   Window "+(index+1),15,Accent,true);
                heading.Margin=new Thickness(0,13,0,4);Rows.Children.Add(heading);
                var names=new Dictionary<int,string>();
                if(win.TryGetProperty("groups",out var list))
                    foreach(var group in list.EnumerateArray())names[group.GetProperty("id").GetInt32()]=group.TryGetProperty("title",out var t)?t.GetString()??"":"";
                var sets=win.GetProperty("tabs").EnumerateArray().GroupBy(t=>t.TryGetProperty("group",out var id)?id.GetInt32():-1);
                var window=index++;
                var select=ButtonFor("Select window","",()=>choices.Where(c=>c.Item==item&&c.Index==window).ToList().ForEach(c=>c.Box.IsChecked=true),quiet:true);
                Rows.Children.Add(select);
                foreach(var set in sets){
                    var title=names.GetValueOrDefault(set.Key,"");
                    if(title=="")title=set.Key<0?"Ungrouped":"Group "+set.Key;
                    Option(item,title+"   ·   "+set.Count()+(set.Count()==1?" tab":" tabs"),window,set.Key);
                }
            }
        }
    }
}
