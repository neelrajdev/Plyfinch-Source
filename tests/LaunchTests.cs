using System.Text.Json;
using Checkpoint;

static class LaunchTests
{
    public static void Run()
    {
        static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static void Reject(string kind,string path){
            try{Desktop.CreateLaunchItem(kind,path);}
            catch(ArgumentException){return;}
            throw new Exception("Unexpected launch accepted for "+kind+" "+path);
        }
        var project=Desktop.CreateLaunchItem("Code",@"C:\Work\A & B");
        var terminal=Desktop.CreateLaunchItem("Terminal",project.Path);
        var folder=Desktop.CreateLaunchItem("Folder",project.Path);
        Require(new[]{project.Key,terminal.Key,folder.Key}.Distinct().Count()==3,"Project key collision");
        Require(folder.Folder==project.Path && folder.Key==folder.Folder,"Folder duplicate guard");
        var code=Desktop.CreateLaunchItem("Code",@"C:\Work\Project.code-workspace");
        Require(code.LaunchKind=="Code","Workspace file support");
        var app=Desktop.CreateLaunchItem("App",@"C:\Program Files\Example\Game.exe");
        Require(app.Path==app.Key,"App duplicate guard");
        foreach(string ext in new[]{"DOCX","pdf","xlsx","pptx","ai","psd","indd","prproj"}){
            var doc=Desktop.CreateLaunchItem("Document",@"C:\Tests\Sample."+ext);
            var restored=JsonSerializer.Deserialize<Target>(JsonSerializer.Serialize(doc))!;
            Require(restored.Key==doc.Key && restored.LaunchKind=="Document","Launch item serialization");
        }
        foreach(string name in new[]{"file.lnk","work.pdf.cmd","script.ps1","bundle.bat","file.exe","script.ps1:stream.pdf","sheet.xlsm","image.svg"})
            Reject("Document",@"C:\Samples\"+name);
        Reject("App","relative.exe");
        Reject("App",@"\\server\share\game.exe");
        Reject("App","https://example.invalid/app.exe");
        Reject("App",@"C:\game.exe /flag");
        Reject("Terminal",@"C:\repo;new-tab");
        Reject("Command",@"C:\sample.exe");
        Require(Desktop.LaunchUnavailable(app with {Path=@"C:\bad.ps1"})!=null,"Recheck saved launch type");
        Require(Desktop.LaunchUnavailable(app with {Path=@"C:\bad\app.exe",AppId="x"})!=null,"Prevent app id override");
        Console.WriteLine("PASS launch item identity, document formats, path validation, round trip");

        var old=new DisplayArea("screen2",1920,0,1920,1080);
        var before=new Position(2400,270,960,540,3,old);
        var moved=new DisplayArea("screen2",-1280,0,1280,720);
        var main=new DisplayArea("primary",0,0,1920,1080);
        var mapped=Desktop.FitDisplay(before,[main,moved]);
        Require(mapped==new Position(-960,180,640,360,3,moved),"Monitor moved and resized");
        var unplugged=Desktop.FitDisplay(before,[main]);
        Require(unplugged==new Position(480,270,960,540,3,main),"Return to remaining screen");
        var legacy=Desktop.FitDisplay(new Position(-4000,3000,2400,1600,1),[main]);
        Require(legacy.X==0 && legacy.Y==0 && legacy.Width==1920 && legacy.Height==1080,"Offscreen legacy placement");
        Require(Desktop.FitDisplay(before,[main,old])==before,"Unchanged monitor layout");
        var spanning=new Position(1200,120,1024,760,1,main);
        Require(Desktop.FitDisplay(spanning,[main,old])==spanning,"Intentional spanning retained");
        Require(Desktop.FitDisplay(spanning,[main]).X==896,"Spanning corrected on disconnect");
        Require(Desktop.FitDisplay(before,[])==before,"No display information");
        Console.WriteLine("PASS unchanged, moved, unplugged, legacy and unavailable monitor mappings");
    }
}
