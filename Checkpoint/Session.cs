using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Checkpoint;

public record Position(int X, int Y, int Width, int Height, int State, DisplayArea? Display=null);
public record WindowRef(long Handle, int Pid, long Started, Position? Bounds);
public partial record Target(string Name, string Path, string Kind, long Bytes, List<WindowRef> Windows,
    string? Profile = null, string? Folder = null, bool Startup = false)
{
    public string? ProjectPath {get;init;}
    public string? LaunchKind {get;init;}
    public string? Resource {get;init;}
    [JsonIgnore] public string Key => Resource ?? Profile ?? Folder ?? Path;
    [JsonIgnore] public bool Browser => Profile != null;
    public JsonElement? Snapshot { get; set; }
    public string? AppId { get; init; }
    public string Status {get;set;} = "Saved";
    public int SavedTabs {get;init;}
    [JsonIgnore] public int Tabs => Snapshot?.GetProperty("windows").EnumerateArray().Sum(w=>w.GetProperty("tabs").GetArrayLength()) ?? SavedTabs;
}
public record Session
{
    public string Note {get;set;}="";
    public bool Automatic {get;init;}
    public int ItemCount {get;set;}
    public int TabCount {get;set;}
    public Guid Id {get;set;} = Guid.NewGuid();
    public DateTime Created {get;set;} = DateTime.Now;
    public string Name {get;set;} = "";
    public string Preview {get;set;} = "";
    public string? Profile {get;set;}
    public List<Target> Items {get;set;} = [];
}
public record ProfileLabel(string Name,string Kind,bool Startup,string? AppId=null);
public record LaunchStyle(string Label,string Icon,string Color);
public record AppChoice(string Name,string Path,string? AppId=null)
{
    public string? Check {get;init;}
    [JsonIgnore] public string Identity=>AppId??Path;
    public override string ToString()=>Name;
}
public record Library
{
    public bool AutoUpdates {get;set;}
    public DateTime? LastCheckedUtc {get;set;}
    public bool SetupComplete {get;set;}
    public List<AppChoice> Catalog {get;set;}=[];
    public List<AppChoice> ManualApps {get;set;}=[];
    public Dictionary<string,string> Parents {get;set;}=new();
    public Dictionary<string,WorkspaceKey> WorkspaceKeys {get;set;}=new();
    public Dictionary<string,LaunchStyle> LaunchStyles {get;set;}=new();
    public IEnumerable<string> ChildrenOf(string? parent)=>Order.Where(n=>Parents.GetValueOrDefault(n)==parent);
    public string Breadcrumb(string name)=>Parents.TryGetValue(name,out var parent)?parent+"  /  "+name:name;
    public void MoveProjectLinks(string oldName,string? replacement){
        if(Parents.Remove(oldName,out var parent) && replacement!=null)Parents[replacement]=parent;
        if(WorkspaceKeys.Remove(oldName,out var key) && replacement!=null)WorkspaceKeys[replacement]=key;
        if(LaunchStyles.Remove(oldName,out var style) && replacement!=null)LaunchStyles[replacement]=style;
        foreach(var child in Parents.Where(pair=>pair.Value==oldName).Select(pair=>pair.Key).ToList()){
            if(replacement==null)Parents.Remove(child);
            else Parents[child]=replacement;
        }
    }
    public List<AutomationRule> Rules {get;set;}=[];
    public Dictionary<string,List<Target>> Extras {get;set;}=new();
    public Dictionary<string,string> Notes {get;set;}=new();
    public Dictionary<string,string> Covers {get;set;}=new();
    public List<string> Order {get;set;}=[];
    public int IntervalMinutes {get;set;}
    public int Retain {get;set;}=10;
    public string Shortcut {get;set;}="Ctrl + Shift + Space";
    public bool FloatingSidebar {get;set;}=true;
    public bool Compact {get;set;}
    public string Theme {get;set;}="";
    public List<ThemePreset> ImportedThemes {get;set;}=[];
    public bool LightTheme {get;set;}
    public bool ReduceMotion {get;set;}
    public bool Summaries {get;set;}
    public bool SaveOnExit {get;set;}
    public Guid? UndoSwitch {get;set;}
    public Guid? Interrupted {get;set;}
    public Guid? Active {get;set;}
    public List<Session> Sessions {get;set;} = [];
    public Dictionary<string,List<string>> Profiles {get;set;} = new() { ["Default"] = [] };
    public string Current {get;set;} = "Default";
    public bool GridProfiles {get;set;}
    [JsonIgnore] public bool HasProfile=>Profiles.ContainsKey(Current);
    public Dictionary<string,string> ProfileIcons {get;set;} = new();
    // Keep enough information to identify offline selections without loading tab data.
    public Dictionary<string,ProfileLabel[]> ProfileLabels {get;set;} = new();
    public void SetSelection(string name,List<Target> items)
    {
        Profiles[name]=items.Select(t=>t.Key).ToList();
        ProfileLabels[name]=items.Select(t=>new ProfileLabel(t.Name,t.Kind,t.Startup,t.AppId)).ToArray();
    }
    public List<Target> IncludePins(string workspace,List<Target> items)=>
        items.Concat(Extras.GetValueOrDefault(workspace)??[]).DistinctBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).ToList();
    public void LinkLegacySessions()
    {
        foreach(var child in Parents.Keys.ToList())
            if(!Profiles.ContainsKey(child) || !Profiles.ContainsKey(Parents[child]) || Parents.ContainsKey(Parents[child]))Parents.Remove(child);
        if(!HasProfile)Current=Profiles.Keys.FirstOrDefault()??"";
        Order=Order.Where(Profiles.ContainsKey).Concat(Profiles.Keys).Distinct().ToList();
        foreach(var session in Sessions)
            session.Profile ??= Profiles.ContainsKey(session.Name)?session.Name:"";
    }
    [JsonIgnore] public Session? Pending => Sessions.FirstOrDefault(s=>s.Id==Active);
}
public class Vault(string directory)
{
    public static string Home => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Checkpoint");
    public string StorageFolder=>directory;
    readonly string path = Path.Combine(directory,"library.bin");
    string Body(Guid id)=>Path.Combine(directory,"sessions",id.ToString("N")+".bin");
    const int Format=2;
    record Index(int Version,Library Library);
    static byte[] Decrypt(string file)=>ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
    public Library Read()
    {
        if(!File.Exists(path)) return new();
        byte[] data=Decrypt(path);
        var index=JsonSerializer.Deserialize<Index>(data) ?? throw new InvalidDataException();
        if(index.Version==Format && index.Library!=null){
            index.Library.LinkLegacySessions();
            return index.Library;
        }
        if(index.Version!=0)throw new InvalidDataException("Unknown session format.");
        // Upgrade v1 only after all encrypted session files have been flushed.
        var old=JsonSerializer.Deserialize<Library>(data) ?? throw new InvalidDataException();
        Write(old);
        return old;
    }
    public Session Load(Session header)
    {
        var body=JsonSerializer.Deserialize<Session>(Decrypt(Body(header.Id)));
        if(body==null || body.Id!=header.Id || body.Items.Count==0)throw new InvalidDataException("Invalid saved workspace.");
        return body with {Name=header.Name,Profile=header.Profile,Note=header.Note};
    }
    static void Commit<T>(string file,T value)
    {
        var bytes=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(value),null,DataProtectionScope.CurrentUser);
        using(var f=new FileStream(file+".tmp", FileMode.Create, FileAccess.Write,FileShare.None))
        {
            f.Write(bytes);
            f.Flush(true);
        }
        File.Move(file+".tmp",file,true);
    }
    public void Write(Library library)
    {
        Directory.CreateDirectory(Path.Combine(directory,"sessions"));
        library.LinkLegacySessions();
        var compact=library with {Sessions=[]};
        foreach(var session in library.Sessions)
        {
            string preview=session.Preview;
            if(preview.Length==0){
                if(session.Items.Count==0)throw new InvalidDataException("Empty workspace.");
                Commit(Body(session.Id),session);
                session.ItemCount=session.Items.Count;
                session.TabCount=session.Items.Sum(t=>t.Tabs);
                preview=string.Join(", ",session.Items.Take(12).Select(t=>t.Name+(t.Browser?" ("+t.Tabs+" tabs)":"")));
                if(session.Items.Count>12)preview+=" and "+(session.Items.Count-12)+" more";
            }
            // Only the active session needs rows for the status screen. URLs stay on disk.
            var items=session.Id==library.Active
                ?session.Items.Select(t=>t with {SavedTabs=t.Tabs,Snapshot=null}).ToList():[];
            compact.Sessions.Add(session with {Preview=preview,Items=items});
        }
        Commit(path,new Index(Format,compact));
        library.Sessions=compact.Sessions;
    }
    public int ClearHistory(Library library)
    {
        if(library.Active!=null || library.Interrupted!=null)
            throw new InvalidOperationException("Finish recovery or end gaming mode before clearing history.");
        var deleted=library.Sessions.Select(s=>s.Id).Distinct().ToArray();
        var next=library with {Sessions=[],UndoSwitch=null};
        Write(next);
        library.Sessions=next.Sessions;
        library.UndoSwitch=null;
        int failed=0;
        foreach(var id in deleted){
            try { File.Delete(Body(id)); }
            catch(IOException){failed++;}
            catch(UnauthorizedAccessException){failed++;}
        }
        return failed;
    }
    public void Delete(Library library,Session session)
    {
        if(library.Active==session.Id || library.Interrupted==session.Id)throw new InvalidOperationException("Finish recovery or end gaming mode first.");
        int i=library.Sessions.IndexOf(session);
        if(i<0)return;
        var undo=library.UndoSwitch;
        if(undo==session.Id)library.UndoSwitch=null;
        library.Sessions.RemoveAt(i);
        try {Write(library);} catch {library.Sessions.Insert(i,session);library.UndoSwitch=undo;throw;}
        File.Delete(Body(session.Id));
    }
    public void WriteAutomatic(Library next){
        var expired=next.Sessions.Where(s=>s.Automatic && s.Id!=next.Active && s.Id!=next.UndoSwitch && s.Id!=next.Interrupted)
            .Skip(Math.Max(1,next.Retain)).ToList();
        next.Sessions.RemoveAll(s=>expired.Contains(s));
        Write(next);
        foreach(var old in expired){
            try{File.Delete(Body(old.Id));}
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        }
    }
}
