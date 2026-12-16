using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Checkpoint;

public record WorkspaceKey(uint Modifiers,uint Key)
{
    public bool Valid=>Modifiers is 3 or 6 or 7 && Key is >=48 and <=57 or >=65 and <=90;
    public override string ToString()=>"Ctrl + "+((Modifiers&1)!=0?"Alt + ":"")+((Modifiers&4)!=0?"Shift + ":"")+(char)Key;
    public static WorkspaceKey? From(Key key,ModifierKeys mods){
        if(mods.HasFlag(ModifierKeys.Windows))return null;
        var result=new WorkspaceKey((uint)mods,(uint)KeyInterop.VirtualKeyFromKey(key));
        return result.Valid?result:null;
    }
}

public partial class MainWindow
{
    readonly Dictionary<int,string> assignedKeys=[];
    readonly HashSet<string> inactiveKeys=[];
    bool keysReady;

    void ReleaseWorkspaceKeys(nint window){
        foreach(int id in assignedKeys.Keys)UnregisterHotKey(window,id);
        assignedKeys.Clear();
        inactiveKeys.Clear();
    }

    public static async Task<bool> LaunchFromTray(Vault storage,ushort chord){
        var key=new WorkspaceKey((uint)chord>>8,(uint)chord&255);
        if(!key.Valid)return false;
        var state=storage.Read();
        if(!state.SetupComplete || state.Active!=null || state.Interrupted!=null)return false;
        var name=state.WorkspaceKeys.FirstOrDefault(p=>p.Value==key).Key;
        if(name==null || !state.Profiles.ContainsKey(name))return false;
        var items=Requested(state,storage,name).DistinctBy(t=>t.Key,StringComparer.OrdinalIgnoreCase).ToList();
        if(items.Count==0)return false;
        var connection=new Bridge();
        var browsers=items.Where(t=>t.Browser && t.Snapshot!=null).ToList();
        using var wake=browsers.Count>0 && EventWaitHandle.TryOpenExisting(@"Local\Checkpoint.Wake.02",out var signal)?signal:null;
        try{
            if(wake!=null){
                _=connection.Listen();
                wake.Set();
                for(int i=0;i<30 && browsers.Any(t=>!connection.Targets.Any(p=>p.Profile==t.Profile));i++)
                    await Task.Delay(100);
            }
            var id=state.Sessions.FirstOrDefault(s=>s.Profile==name)?.Id??Guid.NewGuid();
            return (await LaunchTargets(items,id,connection)).Count==0;
        }finally{wake?.Reset();}
    }

    // Only modifiers and virtual key codes leave the encrypted library.
    bool SyncTrayKeys(){
        var path=Path.Combine(vault.StorageFolder,"workspace.keys");
        try{
            var bytes=db.WorkspaceKeys.Where(p=>p.Value.Valid && db.Profiles.ContainsKey(p.Key))
                .Select(p=>p.Value).Distinct().SelectMany(k=>new[]{(byte)k.Modifiers,(byte)k.Key}).ToArray();
            if(bytes.Length==0){File.Delete(path);return true;}
            Directory.CreateDirectory(vault.StorageFolder);
            File.WriteAllBytes(path+".tmp",bytes);
            File.Move(path+".tmp",path,true);
            return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }

    bool trayKeysReady=true;
    void RefreshWorkspaceKeys(){
        if(!keysReady || !ShowInTaskbar)return;
        trayKeysReady=SyncTrayKeys();
        var window=new WindowInteropHelper(this).Handle;
        ReleaseWorkspaceKeys(window);
        int id=0x510;
        foreach(var (name,chord) in db.WorkspaceKeys){
            if(!db.Profiles.ContainsKey(name))continue;
            if(chord.Valid && id<0xbfff && RegisterHotKey(window,id,0x4000u|chord.Modifiers,chord.Key))
                assignedKeys.Add(id++,name);
            else inactiveKeys.Add(name);
        }
    }

    void RunWorkspaceKey(string name){
        if(busy || onboarding || !IsEnabled || Shade.IsVisible || OwnedWindows.Count!=0 ||
            db.Pending!=null || db.Interrupted!=null || !db.Profiles.ContainsKey(name))return;
        if(db.Profiles[name].Count==0 && (db.Extras.GetValueOrDefault(name)?.Count??0)==0){
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Activate();launchWorkspace=name;Render(10);return;
        }
        LaunchOnly(name);
    }
    void AssignKey(string name){
        var original=db.WorkspaceKeys.GetValueOrDefault(name);
        WorkspaceKey? captured=null;
        string? invalid=null;
        var prompt=new Prompt("Launch shortcut","Press Ctrl + Alt or Ctrl + Shift with a letter or number. Include all three modifiers if you prefer. Escape cancels.",
            "Save shortcut","arrow-up-right").WithInput(db.Breadcrumb(name),"",_=>invalid);
        var entry=(TextBox)prompt.FindName("Entry");
        ((TextBlock)prompt.FindName("Error")).Visibility=Visibility.Collapsed;
        entry.IsReadOnly=true;
        entry.IsReadOnlyCaretVisible=true;
        entry.PreviewKeyDown+=(_,e)=>{
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(key is Key.Tab or Key.Escape or Key.Enter)return;
            e.Handled=true;
            if(e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt)return;
            captured=WorkspaceKey.From(key,Keyboard.Modifiers);
            invalid=captured==null?"Use Ctrl + Alt or Ctrl + Shift with A–Z or 0–9.":null;
            if(captured!=null){
                var other=db.WorkspaceKeys.FirstOrDefault(p=>p.Key!=name && p.Value==captured).Key;
                if(other!=null)invalid="Already used by "+db.Breadcrumb(other)+".";
                else if(ShowInTaskbar && (original!=captured || inactiveKeys.Contains(name))){
                    var hwnd=new WindowInteropHelper(this).Handle;
                    if(RegisterHotKey(hwnd,0x50f,captured.Modifiers|0x4000u,captured.Key))UnregisterHotKey(hwnd,0x50f);
                    else invalid="Windows or another app is using this shortcut. Try another.";
                }
            }
            entry.Text="";
            entry.Text=captured?.ToString()??key.ToString();
        };
        if(!Ask(prompt) || captured==null || invalid!=null)return;
        if(EditLibrary(next=>next.WorkspaceKeys[name]=captured))Render(11);
    }

    void KeyCard(string name){
        var current=db.WorkspaceKeys.GetValueOrDefault(name);
        var actions=new List<Button>();
        if(current!=null)actions.Add(SmallAction("Remove shortcut","x",()=>{
            if(EditLibrary(next=>next.WorkspaceKeys.Remove(name)))Render(11);
        }));
        actions.Add(ButtonFor(current==null?"Set shortcut":"Change shortcut","",()=>AssignKey(name)));
        Card(current?.ToString()??"Launch shortcut",inactiveKeys.Contains(name)?"Unavailable. Try another combination.":
            "Works in the dashboard and sign-in tray. Paused in gaming mode.",actions.ToArray());
    }
}
