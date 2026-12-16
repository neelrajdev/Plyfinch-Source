using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Text.Json;
using Checkpoint;
using static DialogTests;

static class WorkspaceTests
{
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    public static void Run(){
        Target Item(string key)=>new(key,key,"App",0,[]);
        Target a=Item("A"),b=Item("B"),other=Item("Other"),next=Item("Next");
        var plan=SwitchPlan.Build([a,b,other],["a","B"],[b,next],false);
        Check(plan.Save.Count==2&&plan.Close.Single().Key=="A"&&plan.Leave.Single().Key=="B"&&plan.Open.Single().Key=="Next","Unsafe switch diff");
        Check(!SwitchPlan.Build([a],["A"],[next],true).Close.Any(),"Reopening the current workspace closed apps");
        var data=JsonSerializer.SerializeToElement(new{windows=new[]{
            new{id=1,tabs=new[]{new{group=2},new{group=3}},groups=new[]{new{id=2},new{id=3}}},
            new{id=2,tabs=new[]{new{group=-1}},groups=new[]{new{id=8}}}
        }});
        var filtered=TabSelection.Filter(data,[(0,3)]);
        Check(filtered.GetProperty("partial").GetBoolean() && filtered.GetProperty("windows").GetArrayLength()==1 &&
            filtered.GetProperty("windows")[0].GetProperty("tabs").GetArrayLength()==1 &&
            filtered.GetProperty("windows")[0].GetProperty("groups")[0].GetProperty("id").GetInt32()==3 &&
            data.GetProperty("windows")[0].GetProperty("tabs").GetArrayLength()==2,"Selective recovery mutated a snapshot");
        string root=Directory.CreateTempSubdirectory("Checkpoint-daily-").FullName;
        try{
            var vault=new Vault(root);
            var manual=new Session{Name="Manual",Items=[a]};
            var db=new Library{Sessions=[manual],Retain=2,Notes=new(){["Default"]="Resume me"}};
            db.Extras["Default"]=[next];
            vault.Write(db);
            for(int i=0;i<4;i++){
                db.Sessions.Insert(0,new Session{Name="Auto",Automatic=true,Items=[b]});
                vault.WriteAutomatic(db);
            }
            var saved=vault.Read();
            Check(saved.Sessions.Count==3 && saved.Notes["Default"]=="Resume me" && saved.Extras["Default"].Count==1 &&
                vault.Load(saved.Sessions.Last()).Name=="Manual" && Directory.GetFiles(Path.Combine(root,"sessions")).Length==3,"Retention lost data");
            foreach(var preset in ThemePreset.BuiltIns)Check(preset.Valid(),"Invalid theme "+preset.Name);
            ThemePreset ReadTheme(string raw)=>ThemePreset.Import(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(raw)));
            var valid=ReadTheme("""{"version":1,"name":"Cove","accent":"#8FE6CF","background":"#0F1924"}""");
            foreach(var bad in new[]{"""{"name":"Cove","background":"#000000","accent":"#111111"}""",
                """{"name":"Cove","background":"#FFFFFF","accent":"#000000","script":"test"}""",new string('X',9000)}){
                try{ReadTheme(bad);throw new Exception("Invalid theme accepted");}
                catch(InvalidDataException){}catch(JsonException){}
            }
            saved.ImportedThemes.Add(valid);
            saved.Active=saved.Sessions[0].Id;
            try{vault.ClearHistory(saved);throw new Exception("Cleared protected history");}catch(InvalidOperationException){}
            saved.Interrupted=saved.Active;saved.Active=null;
            try{vault.ClearHistory(saved);throw new Exception("Cleared recovery");}catch(InvalidOperationException){}
            saved.UndoSwitch=saved.Interrupted;saved.Interrupted=null;
            Check(vault.ClearHistory(saved)==0 && vault.Read().Sessions.Count==0 && !vault.Read().UndoSwitch.HasValue &&
                vault.Read().Profiles.Count==1 && vault.Read().ImportedThemes.Single()==valid &&
                Directory.GetFiles(Path.Combine(root,"sessions")).Length==0,"Bulk deletion failure");
            Console.WriteLine("PASS theme validation, persistence, deletion and recovery protection");
            string old=Path.Combine(Vault.Home,"library.bin");
            if(File.Exists(old)){
                File.Copy(old,Path.Combine(root,"library.bin"),true);
                var loaded=vault.Read();
                foreach(var h in loaded.Sessions){
                    string path=Path.Combine("sessions",h.Id.ToString("N")+".bin");
                    File.Copy(Path.Combine(Vault.Home,path),Path.Combine(root,path),true);
                    Check(vault.Load(h).Items.Count>0,"Legacy body lost");
                }
                vault.Write(loaded);
                var reread=vault.Read();
                Check(loaded.Sessions.Select(s=>s.Id).SequenceEqual(reread.Sessions.Select(s=>s.Id)) &&
                    reread.Profiles.Keys.SequenceEqual(loaded.Profiles.Keys),"Legacy index changed");
                Console.WriteLine($"PASS copied legacy library with {loaded.Sessions.Count} snapshots and {loaded.Profiles.Count} workspaces");
            }
        }finally{Directory.Delete(root,true);}
        Console.WriteLine("PASS workspace switch sets, selective recovery and automatic retention");
    }

    public static void Screens(MainWindow w,Vault vault){
        Click(Get(w,"Home"));
        Capture(w,"daily-home");
        w.Width=880;w.Height=610;
        Capture(w,"daily-compact");
        Click(Get(w,"Quick actions"));Capture(w,"daily-launcher");Click(Get(w,"Close quick actions"));
        Click(Get(w,"Choose items"));
        Capture(w,"daily-recovery");
        Act(Get(w,"Note"),"Resume note",p=>Entry(p).Text="Continue the design");
        Check(vault.Read().Sessions.First().Note=="Continue the design","Note not persisted");
        Click(Get(w,"Workspaces"));Click(Get(w,"View workspace "+vault.Read().Current));Click(Get(w,"Workspace details"));
        Capture(w,"daily-details");Click(Get(w,"Manage"));Capture(w,"daily-pins");
        Click(Get(w,"Workspaces"));Click(Get(w,"Templates"));Capture(w,"daily-templates");
        Act(Get(w,"Use"),"Create workspace",_=>{},false);
        Click(Get(w,"Automations"));Click(Get(w,"New rule"));Capture(w,"daily-rule");
        Click(Get(w,"Save rule"));
        Check(vault.Read().Rules.Count==1,"Automation did not persist");
        Act(Get(w,"Delete rule"),"Delete rule?",_=>{});
        Check(vault.Read().Rules.Count==0,"Automation delete failed");
        Click(Get(w,"Settings"));
        Capture(w,"daily-settings");
        var scroll=(ScrollViewer)w.FindName("Scroller");
        scroll.ScrollToBottom();w.UpdateLayout();
        double y=scroll.VerticalOffset;
        Click(Get(w,"Local summaries"));Click(Get(w,"Keep automatic snapshots"));w.UpdateLayout();
        Check(y>100 && Math.Abs(y-scroll.VerticalOffset)<1 && vault.Read().Summaries && vault.Read().Retain==25,"Settings jumped after change");
        Capture(w,"new-settings-end");
        Click(Get(w,"Choose theme"));Capture(w,"new-themes");
        using(var example=File.OpenRead("docs/Glacier.plyfinch-theme.json")){
            var trigger=new Button();
            trigger.Click+=(_,_)=>typeof(MainWindow).GetMethod("InstallTheme",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(w,[example]);
            Act(trigger,"Restart Plyfinch?",p=>Capture(p,"new-restart"),false);
            Check(vault.Read().Theme=="Glacier" && vault.Read().ImportedThemes.Count==1 && Get(w,"Restart now").IsEnabled,"Pending theme was lost");
            Click(Get(w,"Use Glacier"));Capture(w,"new-custom");
            Console.WriteLine("PASS settings scroll, import, later restart and custom palette");
        }
        Click(Get(w,"Use Porcelain"));
        Check(vault.Read().LightTheme,"Light mode missing");
        Click(Get(w,"Home"));Capture(w,"daily-light");
        Click(Get(w,"Settings"));Click(Get(w,"Choose theme"));Click(Get(w,"Use Harbor"));
        Click(Get(w,"Automations"));Click(Get(w,"How rules work"));Capture(w,"new-guide");
        Click(Get(w,"Settings"));
        Click(Get(w,"Manage"));Capture(w,"daily-browsers");
        w.Width=1100;w.Height=770;
        Click(Get(w,"Workspaces"));
        Console.WriteLine("PASS Home, launcher, history notes, workspace details, launch items, settings and automation editor");
    }
}
