using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Diagnostics;
using Checkpoint;
using static DialogTests;

static class SwitchTests {
    public static async Task Run(){
        using var a=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"fixture"){UseShellExecute=false})!;
        var second=Path.Combine(AppContext.BaseDirectory,"Switch"+Guid.NewGuid().ToString("N")[..8]+".exe");
        File.Copy(Environment.ProcessPath!,second);
        using var b=Process.Start(new ProcessStartInfo(second,"fixture"){UseShellExecute=false})!;
        for(int i=0;i<60 && (a.MainWindowHandle==0 || b.MainWindowHandle==0);i++){await Task.Delay(100);a.Refresh();b.Refresh();}
        var live=await Task.Run(Desktop.Scan);
        var first=live.Single(t=>t.Path==Environment.ProcessPath);
        var keep=live.Single(t=>t.Path==second);
        if(first.Windows.Single().Pid!=a.Id || keep.Windows.Single().Pid!=b.Id)throw new Exception("Switch test fixtures not isolated");
        var root=Directory.CreateTempSubdirectory("Switch-smoke-").FullName;
        var vault=new Vault(root);
        var db=new Library{Profiles=[],Current="Work"};
        db.SetSelection("Work",[first,keep]);db.SetSelection("Study",[keep]);vault.Write(db);
        var w=new MainWindow(vault,showWelcome:false){WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false};
        w.Show();
        try{
            await Task.Delay(950);
            Click(Get(w,"Customize Study"));
            async Task Preview(bool accept){
                Click(Get(w,"Switch workspace"));
                for(int i=0;i<250;i++){
                    await Task.Delay(35);
                    if(Application.Current.Windows.OfType<Prompt>().FirstOrDefault() is not {} p)continue;
                    if(p.Title!="Switch to Study?"){p.Close();throw new Exception("Unexpected switch prompt "+p.Title);}
                    Capture(p,"daily-switch");
                    Click((Button)p.FindName(accept?"Submit":"Cancel"));return;
                }
                throw new Exception("Switch preview missing");
            }
            await Preview(false);await Task.Delay(150);
            if(a.HasExited||b.HasExited||vault.Read().Sessions.Count!=0)throw new Exception("Cancel caused side effects");
            await Preview(true);
            for(int i=0;i<200&&!((Grid)w.Content).IsEnabled;i++){
                await Task.Delay(75);
                if(Application.Current.Windows.OfType<Prompt>().FirstOrDefault() is {} issue){
                    var msg=((TextBlock)issue.FindName("Description")).Text;issue.Close();throw new Exception(msg);
                }
            }
            var saved=vault.Read();
            if(!a.HasExited||b.HasExited||saved.Current!="Study"||saved.Interrupted!=null||saved.UndoSwitch!=saved.Sessions.Single().Id||
                vault.Load(saved.Sessions[0]).Items.Count!=2)throw new Exception("Workspace handoff did not protect shared app");
            Click(Get(w,"Choose items"));Click(Get(w,"Preview layout"));Capture(w,"daily-layout");
            Console.WriteLine("PASS switch cancellation, verified checkpoint, shared process preserved and monitor preview");
        }finally{
            w.Close();
            if(!a.HasExited)a.CloseMainWindow();
            if(!b.HasExited)b.CloseMainWindow();
            await b.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            File.Delete(second);
            Directory.Delete(root,true);
        }
    }
}
