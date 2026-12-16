using System.IO;
using System.Windows;
namespace Checkpoint;

public record SwitchPlan(List<Target> Save,List<Target> Leave,List<Target> Close,List<Target> Open)
{
    public static SwitchPlan Build(IEnumerable<Target> running,IEnumerable<string> selection,IEnumerable<Target> requested,bool same){
        var live=running.DistinctBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).ToList();
        var keys=selection.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var goal=requested.DistinctBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).ToList();
        var destination=goal.Select(t=>t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var present=live.Select(t=>t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var save=live.Where(t=>keys.Contains(t.Key)).Select(t=>t with {Status="Saved"}).ToList();
        return new(same?[]:save,live.Where(t=>destination.Contains(t.Key)).ToList(),
            same?[]:save.Where(t=>!destination.Contains(t.Key)).ToList(),
            goal.Where(t=>!present.Contains(t.Key) || t.Browser&&t.Snapshot!=null).ToList());
    }
}
public partial class MainWindow
{
    List<Target> Requested(string name)=>Requested(db,vault,name);
    static List<Target> Requested(Library db,Vault vault,string name){
        var keys=db.Profiles[name];
        var labels=db.ProfileLabels.GetValueOrDefault(name);
        var latest=db.Sessions.FirstOrDefault(s=>s.Profile==name);
        var saved=latest==null?[]:vault.Load(latest).Items;
        var result=new List<Target>();
        for(int i=0;i<keys.Count;i++){
            var key=keys[i];
            var record=saved.FirstOrDefault(t=>string.Equals(t.Key,key,StringComparison.OrdinalIgnoreCase));
            if(record!=null){result.Add(record);continue;}
            var label=labels?.Length==keys.Count?labels[i]:null;
            string kind=label?.Kind??(Guid.TryParse(key,out _)?"Browser":key.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?"App":"Folder");
            result.Add(new Target(label?.Name??Path.GetFileName(key),kind=="Browser"?"":key,kind,0,[],
                kind=="Browser"?key:null,kind=="Folder"?key:null){AppId=label?.AppId});
        }
        result.AddRange(db.Extras.GetValueOrDefault(name)??[]);
        return result;
    }
    async Task<List<string>> OpenItems(IEnumerable<Target> items,Guid id){
        var issues=new List<string>();
        foreach(var item in items){
            try{
                if(item.Browser && item.Snapshot==null)throw new IOException("Save a snapshot with this browser connected first.");
                item.Status=item.Browser?(await bridge.Send(item,"restore",id)).GetString()!:await Desktop.Open(item);
                if(item.Status is "App missing" or "Launch failed" or "Folder unavailable" or "Check Explorer" or "Launch requested" or "Window requested")
                    issues.Add(item.Name+" — "+item.Status);
            }catch(Exception e){issues.Add(item.Name+" — "+e.Message);}
        }
        return issues;
    }
    void SwitchWorkspace(string name){
        if(db.Pending!=null){Alert("Restore or end gaming mode first.");return;}
        if(!db.Profiles.ContainsKey(name))return;
        _=Run("Preparing your switch…",async ()=>{
            var live=await Task.Run(Desktop.Scan);
            var requested=Requested(name);
            if(requested.Count==0){ApplyProfile(name);return;}
            var goal=Latest(name);
            var plan=SwitchPlan.Build(bridge.Targets.Where(t=>bridge.Count(t.Profile!)>0).Concat(live),selected,requested,db.Current==name);
            var message=plan.Close.Count>0?"Save your documents and web forms first. Unchecked apps will stay open."
                :"Your open apps will stay available.";
            var dialog=new Prompt("Switch to "+name+"?",message,"Switch","arrow-right").WithSwitch(plan);
            if(plan.Close.Count>0)dialog.WithOption("Close outgoing items after saving",true);
            if(!Ask(dialog)){Render(page);return;}
            var missing=plan.Open.Where(t=>t.Browser&&(t.Snapshot==null || !bridge.Targets.Any(b=>b.Key==t.Key)))
                .Select(t=>t.Name+" needs a connected browser and a saved snapshot.").ToList();
            foreach(var t in plan.Open.Where(t=>!t.Browser)){
                if(t.LaunchKind!=null){
                    if(Desktop.LaunchUnavailable(t) is {} reason)missing.Add(t.Name+" — "+reason);
                }else if(t.Folder!=null?!Directory.Exists(t.Folder):t.AppId==null&&!File.Exists(t.Path))
                    missing.Add(t.Name+" is unavailable.");
            }
            if(missing.Count>0){Alert("Nothing was closed.\n\n"+string.Join("\n",missing));Render(page);return;}
            var issues=new List<string>();
            if(plan.Save.Count>0){
                ShowProgress("Saving your place","Checking the recovery copy before any apps close.");
                var snapshot=new Session{Name=db.HasProfile?db.Current:"Before "+name,Profile=db.Current,
                    Items=db.IncludePins(db.Current,plan.Save),Note=db.Notes.GetValueOrDefault(db.Current,"")};
                foreach(var t in snapshot.Items.Where(t=>t.Browser))t.Snapshot=await bridge.Send(t,"capture",snapshot.Id);
                if(!EditLibrary(next=>{
                    next.Sessions.Insert(0,snapshot);
                    next.UndoSwitch=next.Interrupted=snapshot.Id;
                })){Render(page);return;}
                vault.Load(snapshot);
                historyPage=0;
                if(dialog.ReplaceSelection){
                    ShowProgress("Switching workspaces","Closing outgoing items. Shared apps stay open.");
                    foreach(var t in plan.Close){
                        try{t.Status=t.Browser?(await bridge.Send(t,"pause",snapshot.Id)).GetString()!:await Task.Run(()=>Desktop.Close(t));}
                        catch(Exception e){t.Status=e.Message;}
                    }
                    await Task.Run(()=>BackgroundCheck.Verify(plan.Close));
                    issues.AddRange(plan.Close.Where(t=>t.Status is not (BackgroundCheck.Verified or "Closed" or "Tabs parked")).Select(t=>t.Name+" — "+t.Status));
                }
            }
            ShowProgress("Opening "+name,"Launching missing items and refreshing your desktop.");
            foreach(var shared in plan.Open.Where(t=>t.Browser && t.Snapshot!=null && plan.Leave.Any(l=>l.Key==t.Key))){
                shared.Snapshot=System.Text.Json.JsonSerializer.SerializeToElement(new{partial=true,windows=shared.Snapshot!.Value.GetProperty("windows")});
            }
            issues.AddRange(await OpenItems(plan.Open,goal?.Id??Guid.NewGuid()));
            apps=await Task.Run(Desktop.Scan);
            if(EditLibrary(next=>{next.Current=name;next.Interrupted=null;})){
                selected.Clear();selected.UnionWith(db.Profiles[name]);
                filter=0;search="";
            }
            notice=$"{name}   ·   {plan.Open.Count} requested   ·   {plan.Leave.Count} kept open";
            Render(5);
            HideProgress();
            if(issues.Count>0)Alert("Check these items. Your snapshot remains available in History.\n\n"+string.Join("\n",issues));
        });
    }
}
