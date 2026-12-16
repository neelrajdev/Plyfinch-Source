using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Checkpoint;

public static class AppDiscovery
{
    static readonly (string Name,string Icon,string Programs)[] Groups=[
        ("Development","braces","code|code - insiders|cursor|windsurf|devenv|idea64|pycharm64|rider64|studio64|githubdesktop|docker desktop|webstorm64"),
        ("Design","sparkles","figma|photoshop|illustrator|blender|inkscape|affinityphoto|adobe xd"),
        ("Gaming","gamepad-2","steam|epicgameslauncher|discord|battle.net|gog galaxy|galaxyclient"),
        ("Study","book-open","acrord32|acrobat|obsidian|notion|onenote|zotero"),
        ("Productivity","briefcase-business","winword|excel|powerpnt|outlook|olk|slack|ms-teams|zoom|teams"),
        ("Video editing","monitor","adobe premiere pro|afterfx|resolve|capcut|kdenlive"),
        ("Music","headphones","spotify|musicbee|itunes|foobar2000")
    ];
    static string Executable(AppChoice app)=>app.AppId switch{
        null=>Path.GetFileNameWithoutExtension(app.Path).ToLowerInvariant(),
        var id when id.StartsWith("SpotifyAB.SpotifyMusic_",StringComparison.OrdinalIgnoreCase)=>"spotify",
        _=>""
    };

    public static int Suggest(Library db,List<AppChoice> found)
    {
        db.Catalog=found.DistinctBy(a=>a.Identity,StringComparer.OrdinalIgnoreCase).OrderBy(a=>a.Name).ToList();
        int count=0;
        foreach(var (name,icon,programs) in Groups){
            if(db.Profiles.Keys.Contains(name,StringComparer.OrdinalIgnoreCase))continue;
            var matches=programs.Split('|').Select(program=>db.Catalog.FirstOrDefault(a=>a.Check!="Check path" && Executable(a)==program))
                .OfType<AppChoice>().Select(a=>Desktop.AppItem(a)).ToList();
            if(matches.Count==0)continue;
            db.SetSelection(name,[]);
            db.Extras[name]=matches;
            db.ProfileIcons[name]=icon;
            if(!db.HasProfile)db.Current=name;
            count++;
        }
        return count;
    }

    public static bool PackageId(string? id)=>id is {Length:>3 and <256} &&
        Regex.IsMatch(id,@"\A[A-Za-z0-9._-]+_[A-Za-z0-9]+![A-Za-z0-9._-]+\z");

    public static List<AppChoice> Read()
    {
        var choices=new Dictionary<string,AppChoice>(StringComparer.OrdinalIgnoreCase);
        void Add(string? path,string? label=null){
            path=path?.Trim().Trim('"');
            if(path==null || !Path.IsPathFullyQualified(path) || !char.IsAsciiLetter(path[0]) ||
                !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))return;
            var stem=Path.GetFileNameWithoutExtension(path);
            if(Regex.IsMatch(stem,@"^(?:unins|uninstall|setup|update|plyfinch|installshield|maintenance|repair|msiexec|rundll32)",RegexOptions.IgnoreCase))return;
            if(!File.Exists(path))return;
            try{
                var clean=Desktop.CreateLaunchItem("App",path);
                var name=stem.Equals("Code",StringComparison.OrdinalIgnoreCase)?"VS Code":
                    string.IsNullOrWhiteSpace(label)?stem:label;
                choices.TryAdd(clean.Path,new(name,clean.Path));
            }catch(ArgumentException){}
        }
        // Only application shortcut metadata. Never execute shortcuts or copy their arguments.
        object? shell=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            foreach(var root in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
                string folder=Environment.GetFolderPath(root);
                if(!Directory.Exists(folder))continue;
                foreach(string link in Directory.EnumerateFiles(folder,"*.lnk",new EnumerationOptions{
                    RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint,MaxRecursionDepth=6})){
                    object? shortcut=null;
                    try{
                        shortcut=((dynamic)shell!).CreateShortcut(link);
                        if(string.IsNullOrWhiteSpace((string)((dynamic)shortcut!).Arguments))
                            Add((string)((dynamic)shortcut).TargetPath,Path.GetFileNameWithoutExtension(link));
                    }catch(COMException){}
                    finally{if(shortcut!=null)Marshal.ReleaseComObject(shortcut);}
                }
            }
        }catch(Exception e) when(e is COMException or IOException or UnauthorizedAccessException){}
        finally{if(shell!=null)Marshal.ReleaseComObject(shell);}
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            try{
                using var registry=RegistryKey.OpenBaseKey(hive,view);
                using var paths=registry.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths");
                if(paths==null)continue;
                foreach(string key in paths.GetSubKeyNames()){
                    try{
                        using var entry=paths.OpenSubKey(key);
                        Add(entry?.GetValue("") as string);
                    }catch(UnauthorizedAccessException){}
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        }
        // Packaged apps such as the Microsoft Store version of Spotify have no ordinary shortcut.
        object? explorer=null,apps=null,items=null;
        try{
            explorer=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);
            apps=((dynamic)explorer!).Namespace("shell:AppsFolder");
            if(apps!=null){
                items=((dynamic)apps).Items();
                foreach(object item in (dynamic)items!){
                    try{
                        string id=((dynamic)item).Path;
                        if(PackageId(id))choices.TryAdd(id,new((string)((dynamic)item).Name,id,id));
                    }catch(COMException){}
                    finally{Marshal.ReleaseComObject(item);}
                }
            }
        }catch(COMException){}
        finally{foreach(var obj in new[]{items,apps,explorer})if(obj!=null)Marshal.ReleaseComObject(obj);}
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Add(Path.Combine(local,@"Programs\Microsoft VS Code\Code.exe"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Microsoft VS Code\Code.exe"));
        Add(Path.Combine(local,@"Microsoft\WindowsApps\wt.exe"),"Windows Terminal");
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Spotify\Spotify.exe"));
        return choices.Values.ToList();
    }
}
