using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace Checkpoint;

public static partial class Desktop
{
    static string ExplorerPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    static readonly string[] DocumentExtensions=[
        ".pdf",".docx",".xlsx",".pptx",".odt",".ods",".odp",".txt",".rtf",".md",".csv",
        ".psd",".psb",".ai",".indd",".prproj",".aep",".xd",".png",".jpg",".jpeg",".tif",".tiff"];
    public static string DocumentFilter=>"Documents, designs and images|"+string.Join(';',DocumentExtensions.Select(ext=>"*"+ext));

    // Only paths from a local file or folder picker. No saved commands, URLs,
    // interpreter arguments, shortcuts, alternate streams or network shares.
    public static Target CreateLaunchItem(string kind,string path)
    {
        if(string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            !char.IsAsciiLetter(path[0]) || path[1]!=':' || path[2]!='\\' ||
            path[3..].Split('\\').Any(s=>s.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || s.EndsWith(' ') || s.EndsWith('.')))
            throw new ArgumentException("Choose a file or folder on a local drive.");
        path=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var name=Path.GetFileName(path);
        if(name=="")name=path;
        var ext=Path.GetExtension(path);
        switch(kind){
            case "Document" when DocumentExtensions.Contains(ext,StringComparer.OrdinalIgnoreCase):
                return new Target(name,path,"Document",0,[]){LaunchKind=kind,Resource=kind+":"+path};
            case "App" when ext.Equals(".exe",StringComparison.OrdinalIgnoreCase):
                return new Target(name,path,"App",0,[]){LaunchKind=kind};
            case "Folder":
                return new Target(name,ExplorerPath,"Folder",0,[],Folder:path){LaunchKind=kind};
            case "Terminal" when path.Contains(';'):
                throw new ArgumentException("Windows Terminal treats semicolons as command separators. Choose another folder.");
            case "Terminal":
            case "Code":
                var app=kind=="Code"?"VS Code":"Terminal";
                return new Target(app+" · "+name,path,"Project",0,[]){LaunchKind=kind,Resource=kind+":"+path};
            default:throw new ArgumentException("Choose a supported file type.");
        }
    }

    public static bool SupportsProject(AppChoice app)=>app.AppId==null && Path.GetFileName(app.Path).ToLowerInvariant() is
        "code.exe" or "code - insiders.exe" or "cursor.exe" or "windsurf.exe" or "idea64.exe" or "pycharm64.exe" or "webstorm64.exe" or "rider64.exe" or "wt.exe";
    public static Target AppItem(AppChoice app,string? project=null){
        if(app.AppId!=null){
            if(!AppDiscovery.PackageId(app.AppId) || project!=null)throw new ArgumentException("Choose a valid Windows app.");
            return new Target(app.Name,app.AppId,"App",0,[]){AppId=app.AppId,LaunchKind="Package"};
        }
        var item=CreateLaunchItem("App",app.Path) with {Name=app.Name};
        if(project==null)return item;
        if(!SupportsProject(app))throw new ArgumentException("This app does not support project folders.");
        bool terminal=Path.GetFileName(app.Path).Equals("wt.exe",StringComparison.OrdinalIgnoreCase);
        var folder=CreateLaunchItem(terminal?"Terminal":"Folder",project);
        var path=folder.Folder??folder.Path;
        return item with {Kind="Project",LaunchKind="Editor",ProjectPath=path,Resource="Editor:"+item.Path+"|"+path};
    }

    static string? CodePath(){
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string[] dirs=[Path.Combine(local,"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];
        return dirs.Where(Path.IsPathFullyQualified).Select(d=>Path.Combine(d,"Microsoft VS Code","Code.exe")).FirstOrDefault(File.Exists);
    }
    static string TerminalPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Microsoft","WindowsApps","wt.exe");

    public static string? LaunchUnavailable(Target t)
    {
        if(t.LaunchKind==null)return null;
        // A saved item must still match the original picker constraints.
        try{
            if(t.LaunchKind is "Editor" or "Package"){
                var expected=AppItem(new(t.Name,t.Path,t.AppId),t.ProjectPath);
                if(t.Browser || t.Folder!=null || t.Kind!=expected.Kind || t.Resource!=expected.Resource ||
                    t.Path!=expected.Path || t.ProjectPath!=expected.ProjectPath || t.LaunchKind!=expected.LaunchKind)
                    return "Select the app again.";
                if(t.LaunchKind=="Package")return null;
                if(!Directory.Exists(t.ProjectPath))return "Project folder unavailable.";
                return File.Exists(t.Path)?null:"Editor unavailable.";
            }
            var canonical=CreateLaunchItem(t.LaunchKind,t.Folder??t.Path);
            if(t.Browser || t.AppId!=null || t.Path!=canonical.Path || t.Resource!=canonical.Resource ||
                t.Folder!=canonical.Folder || t.Kind!=canonical.Kind)return "Remove this entry and select the item again.";
        }catch(ArgumentException e){return e.Message;}
        switch(t.LaunchKind){
            case "Terminal":
                if(!Directory.Exists(t.Path))return "Terminal folder unavailable.";
                if(!File.Exists(TerminalPath))return "Install Windows Terminal or enable its wt.exe app execution alias.";
                break;
            case "Code":
                if(!Directory.Exists(t.Path) && !(t.Path.EndsWith(".code-workspace",StringComparison.OrdinalIgnoreCase) && File.Exists(t.Path)))
                    return "Choose an existing VS Code folder or .code-workspace file.";
                if(CodePath()==null)return "VS Code was not found in its standard Windows installation folders.";
                break;
            case "Folder":if(!Directory.Exists(t.Folder))return "Folder unavailable.";break;
            default:if(!File.Exists(t.Path))return "The selected file is unavailable.";break;
        }
        return null;
    }

    static string OpenResource(Target item)
    {
        // Windows opens allowlisted documents via the user's default file
        // association. Project tools receive a single literal path argument.
        var info=item.LaunchKind switch{
            "Package"=>new ProcessStartInfo(ExplorerPath){ArgumentList={@"shell:AppsFolder\"+item.AppId}},
            "Editor" when Path.GetFileName(item.Path).Equals("wt.exe",StringComparison.OrdinalIgnoreCase)=>
                new ProcessStartInfo(item.Path){ArgumentList={"-d",item.ProjectPath!}},
            "Editor"=>new ProcessStartInfo(item.Path){ArgumentList={item.ProjectPath!}},
            "Document"=>new ProcessStartInfo(item.Path){UseShellExecute=true,Verb="open"},
            "Code"=>new ProcessStartInfo(CodePath()??throw new FileNotFoundException("VS Code is missing.")){
                UseShellExecute=false,ArgumentList={item.Path}},
            "Terminal"=>new ProcessStartInfo(TerminalPath){UseShellExecute=false,ArgumentList={"-d",item.Path}},
            _=>throw new InvalidOperationException("Unsupported launch item.")
        };
        Process.Start(info)?.Dispose();
        return "Open requested";
    }
}

public partial class MainWindow
{
    void ManageLaunchItems(string name)
    {
        if(!db.Profiles.ContainsKey(name)){Render(2);return;}
        Add(Tools,ButtonFor("Projects","layers",()=>BackToGroup(name)));
        Add(Tools,ButtonFor("Details","settings-2",()=>Render(11)));
        Paragraph(db.Breadcrumb(name),"Pick an available app or browse for an executable. For supported editors, choose a project folder to open.");
        AppPicker(name);
        if(notice!="" && discoveryReport==notice)Card("App discovery",notice,SmallAction("Dismiss","x",()=>{notice="";Render(10);}));
        var buttons=new UniformGrid{Columns=3,Margin=new Thickness(-4,0,-4,11)};
        foreach(var (kind,label,icon) in new[]{
            ("Folder","Explorer folder","folder-open"),("Document","Document","book-open"),
            ("Scan","Discover apps","search"),
            ("Code","VS Code folder","braces"),("CodeFile","Code workspace","panels-top-left"),("Terminal","Terminal folder","layout-dashboard")
        }){
            var button=ButtonFor(label,icon,()=>{if(kind=="Scan")Discover(false);else PickLaunchItem(name,kind,label);});
            button.Margin=new Thickness(4,4,4,4);
            button.Padding=new Thickness(5,12,5,12);
            buttons.Children.Add(button);
        }
        Rows.Children.Add(buttons);
        var items=db.Extras.GetValueOrDefault(name)??[];
        if(items.Count==0){
            Paragraph("No pinned items yet","Add a trusted app or a saved document such as a PDF, Office file or Adobe project. Terminal opens the selected folder with its default profile.");
            return;
        }
        foreach(var item in items){
            var remove=SmallAction("Remove "+item.Name,"trash-2",()=>{
                if(!Ask(new Prompt("Remove item?","This removes the item from this workspace. Your files and running apps stay untouched.",
                    "Remove","trash-2",danger:true).WithSubject(item.Name,item.Folder??item.Path,"bookmark","#FF9968")))return;
                if(EditLibrary(next=>{
                    var remaining=items.Where(t=>!t.Key.Equals(item.Key,StringComparison.OrdinalIgnoreCase)).ToList();
                    if(remaining.Count==0)next.Extras.Remove(name);
                    else next.Extras[name]=remaining;
                }))Render(10);
            },true);
            var app=new AppChoice(item.Name,item.Path,item.AppId);
            var actions=new List<Button>();
            if(item.LaunchKind is "App" or "Editor" && Desktop.SupportsProject(app)){
                actions.Add(ButtonFor(item.ProjectPath==null?"Set folder":"Change folder","folder-open",()=>ChooseProject(name,app,item)));
                if(item.ProjectPath!=null)actions.Add(SmallAction("Clear project folder","x",()=>SaveItem(name,Desktop.AppItem(app),item)));
            }
            actions.Add(remove);
            Card(item.Name,item.ProjectPath??item.Folder??item.Path,actions.ToArray());
        }
    }

    void PickLaunchItem(string workspace,string kind,string label)
    {
        try{
            string path;
            if(kind is "Code" or "Terminal" or "Folder"){
                var folder=new OpenFolderDialog{Title="Choose "+label};
                if(folder.ShowDialog(this)!=true)return;
                path=folder.FolderName;
            }else{
                var dialog=new OpenFileDialog{
                    Title="Choose "+label,CheckFileExists=true,DereferenceLinks=false,
                    Filter=kind switch{"App"=>"Applications|*.exe","CodeFile"=>"VS Code workspace|*.code-workspace",_=>Desktop.DocumentFilter}
                };
                if(dialog.ShowDialog(this)!=true)return;
                path=dialog.FileName;
            }
            var item=Desktop.CreateLaunchItem(kind=="CodeFile"?"Code":kind,path);
            if(kind=="App")item=item with {Name=Path.GetFileNameWithoutExtension(item.Path)};
            SaveItem(workspace,item,remember:kind=="App");
        }catch(Exception e){Alert("Could not add this launch item.\n"+e.Message);}
    }
}
