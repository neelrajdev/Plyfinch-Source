using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Checkpoint;
using System.Windows.Threading;

class Smoke
{
    static int exit=1;
    static void Check(bool good,string label){
        if(!good)throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }
    [STAThread]
    static int Main(string[] args)
    {
        if(args.FirstOrDefault() is "seed" or "memory" or "resume" or "check" or "quit" or "inspect")return MemoryTest.Run(args[0],args[1]);
        if(args.FirstOrDefault()==Bridge.Origin){Task.Run(Bridge.Relay).GetAwaiter().GetResult();return 0;}
        if(Environment.GetEnvironmentVariable("PLYFINCH_PROJECT_LOG") is string log &&
            Path.GetFileName(Environment.ProcessPath) is "Code.exe" or "Spotify.exe"){
            File.WriteAllLines(Path.Combine(log,Path.GetFileName(Environment.ProcessPath)+".log"),args);
            return 0;
        }
        if(args.FirstOrDefault() is "ci" or "verify-release"){
            if(args[0]=="ci"){LaunchTests.Run();RulesTests.Run();WorkspaceTests.Run();}
            UpdateTests.Run(args[0]=="verify-release").GetAwaiter().GetResult();
            return 0;
        }
        var app=new Application();
        if(args.FirstOrDefault() is "fixture" or "background" || Environment.GetEnvironmentVariable("CHECKPOINT_SMOKE_CHILD")=="1"){
            var fixture=new Window{Title="Checkpoint test",Width=285,Height=150,WindowState=WindowState.Minimized,ShowActivated=false};
            if(args.FirstOrDefault()=="background"){
                fixture.Loaded+=(_,_)=>{fixture.Hide();Console.WriteLine("Hidden");};
            }
            var autoExit=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
            autoExit.Tick+=(_,_)=>app.Shutdown();autoExit.Start();
            app.Run(fixture);return 0;
        }
        var dir=Path.Combine(Path.GetTempPath(),"Checkpoint-test-"+Guid.NewGuid());
        var vault=new Vault(dir);
        app.Startup+=async (_,_)=>{
          try {
            if(args is ["settings-update",var expected]){
                await UpdateTests.Settings(vault,new Version(expected));
                exit=0;return;
            }
            if(args.FirstOrDefault()=="projects"){
                await ProjectTests.Run(vault,dir);
                exit=0;return;
            }
            if(args.FirstOrDefault()=="appearance"){
                var preview=new MainWindow(vault,showWelcome:false){WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false};
                preview.Show();
                await Task.Delay(2000);
                await AppearanceTests.Run(preview,true);
                exit=0;return;
            }
            LaunchTests.Run();RulesTests.Run();WorkspaceTests.Run();
            var fixture=new ProcessStartInfo(Environment.ProcessPath!,"fixture"){UseShellExecute=false};
            using var proc=Process.Start(fixture)!;
            for(int i=0;i<100;i++){
                proc.Refresh();
                if(proc.MainWindowHandle!=0)break;
                await Task.Delay(100);
            }
            var apps=await Task.Run(Desktop.Scan);
            Console.WriteLine("Apps "+string.Join(", ",apps.Select(i=>i.Kind=="Folder"?"Folder":i.Name)));
            var target=apps.First(i=>i.Windows.Any(w=>w.Pid==proc.Id));
            Check(target.Windows.All(w=>w.Pid==proc.Id),"test window isolated");
            var session=new Session{Name="Secret-test-name",Items=[target]};
            vault.Write(new Library{Active=session.Id,Sessions=[session]});
            Check(!File.ReadAllText(Path.Combine(dir,"library.bin")).Contains(session.Name),"encrypted snapshot");
            var restored=vault.Read().Pending!;
            Check(restored.Name==session.Name,"saved snapshot reload");
            Check(await Desktop.Close(target)=="Closed","normal close");
            await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
            var probe=target with {};
            var special=target with {Path=Path.Combine(dir,"100% & (試験) 'app'.exe")};
            var folder=target with {Folder=dir,Status="Folder unchanged"};
            var browser=target with {Profile="browser",Status="Tabs parked"};
            await BackgroundCheck.Verify([probe,special,folder,browser]);
            Check(probe.Status==BackgroundCheck.Verified && special.Status==BackgroundCheck.Verified &&
                folder.Status=="Folder unchanged" && browser.Status=="Tabs parked","PowerShell batch, literal paths, folder and Chrome exclusions");
            // The host opens a fixture instead of the runner on a plain launch.
            Environment.SetEnvironmentVariable("CHECKPOINT_SMOKE_CHILD","1");
            var status=await Desktop.Open(restored.Items[0]);
            Environment.SetEnvironmentVariable("CHECKPOINT_SMOKE_CHILD",null);
            Check(status=="Reopened","relaunch");
            var child=(await Task.Run(Desktop.Scan)).First(t=>t.Path==target.Path);
            Check(await Desktop.Open(child)=="Already open","duplicate guard");
            await Desktop.Close(child);

            var pipe=new Bridge();
            _=Task.Run(pipe.Listen);
            var start=new ProcessStartInfo(Environment.ProcessPath!,Bridge.Origin){RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true};
            using(var peer=Process.Start(start)!){
                string id=Guid.NewGuid().ToString();
                using var bin=new BinaryWriter(peer.StandardInput.BaseStream);
                void Send(object payload){var data=JsonSerializer.SerializeToUtf8Bytes(payload);bin.Write(data.Length);bin.Write(data);bin.Flush();}
                Send(new{profile=id,name="Test",count=8});
                for(int i=0;i<50 && pipe.Count(id)!=8;i++)await Task.Delay(100);
                Check(pipe.Count(id)==8,"native host handshake");
                var capture=pipe.Send(pipe.Targets.Single(),"capture",Guid.NewGuid());
                var header=new byte[4];await peer.StandardOutput.BaseStream.ReadExactlyAsync(header).AsTask().WaitAsync(TimeSpan.FromSeconds(4));
                var frame=new byte[BitConverter.ToInt32(header)];await peer.StandardOutput.BaseStream.ReadExactlyAsync(frame);
                var request=JsonSerializer.Deserialize<JsonElement>(frame).GetProperty("request");
                Send(new{request,result="OK"});
                Check((await capture).GetString()=="OK","native host reply");
            }
            vault.Write(new Library());
            Directory.CreateDirectory(".test");
            var window=new MainWindow(vault,showWelcome:false) {WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000,ShowInTaskbar=false,ShowActivated=false};
            window.Show();
            await Task.Delay(2100);
            DialogTests.CheckCorners(window);
            await AppearanceTests.Run(window);
            DialogTests.Capture(window,"daily-empty");
            var root=(Grid)window.Content;
            Check(((StackPanel)window.FindName("Rows")).Children.Count>0,"dashboard render");
            DialogTests.EmptyDefault(window,vault);
            var row=((StackPanel)window.FindName("Rows")).Children.OfType<CheckBox>().FirstOrDefault();
            if(row!=null)row.IsChecked=true;
            window.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create(".test/preview.png"))png.Save(stream);
            if(row!=null){
                DialogTests.Act(DialogTests.Get(window,"Save snapshot"),"Save snapshot",prompt=>{
                    DialogTests.Entry(prompt).Text="Research notes";
                    Check(prompt.ReplaceSelection,"empty workspace can remember checked items");
                    DialogTests.Capture(prompt,"save-session");
                });
                var saved=vault.Read();
                Check(vault.Load(saved.Sessions.Single()).Items.Count==1 && saved.Active==null && saved.Sessions.Single().Name=="Research notes" && saved.Profiles[saved.Current].Count==1,"Save snapshot control");
                DialogTests.CheckFlow(window,vault);
                await DialogTests.GamingFlow(window,vault);
                await SwitchTests.Run();
                using var hidden=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"background"){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true})!;
                Check(await hidden.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(6))=="Hidden","background fixture");
                await BackgroundCheck.Verify([probe]);
                Check(probe.Status==BackgroundCheck.Running && !hidden.HasExited,"background app detected with no visible window");
            }
            var nav=(StackPanel)window.FindName("Nav");
            foreach(Button b in nav.Children){
                b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.UpdateLayout();
                Check(((StackPanel)window.FindName("Rows")).Children.Count>0,((TextBlock)window.FindName("Heading")).Text);
            }
            DialogTests.Click(DialogTests.Get(window,"History"));
            DialogTests.Capture(window,"new-history");
            int countBefore=vault.Read().Sessions.Count;
            DialogTests.Act(DialogTests.Get(window,"Delete all"),"Delete all history?",p=>DialogTests.Capture(p,"new-delete"),false);
            Check(countBefore>0 && vault.Read().Sessions.Count==countBefore,"cancel bulk deletion");
            DialogTests.Act(DialogTests.Get(window,"Delete all"),"Delete all history?",_=>{});
            Check(vault.Read().Sessions.Count==0,"confirmed bulk deletion");
            exit=0;
          } catch(Exception ex){Console.WriteLine(ex);}
          finally{app.Shutdown();}
        };
        app.Run();
        return exit;
    }
}
