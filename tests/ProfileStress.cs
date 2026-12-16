using Checkpoint;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using static DialogTests;

static class ProfileStress
{
    public static async Task Run(MainWindow window)
    {
        using var p=Process.GetCurrentProcess();
        bool previews=Environment.GetEnvironmentVariable("CHECKPOINT_PREVIEWS")=="1";
        void Sample(string stage){
            p.Refresh();
            Console.WriteLine($"{stage}: working set {p.WorkingSet64/1048576d:F1} MiB, private {p.PrivateMemorySize64/1048576d:F1} MiB, peak {p.PeakWorkingSet64/1048576d:F1} MiB, managed {GC.GetTotalMemory(false)/1048576d:F1} MiB");
        }
        void Require(bool valid,string test){if(!valid)throw new Exception(test);}
        var shade=(Border)window.FindName("Shade");
        Click(Get(window,"Workspaces"));
        await Task.Delay(400);
        var trigger=Get(window,"View workspace Creative studio");
        var point=trigger.TranslatePoint(new Point(55,40),window);
        var hit=window.InputHitTest(point) as DependencyObject;
        while(hit!=null && hit!=trigger)hit=VisualTreeHelper.GetParent(hit);
        Require(hit==trigger,"Workspace icon must activate card");
        trigger=Get(window,"Preview Creative studio");
        Sample("Before details");
        var refs=new List<WeakReference>();
        var watch=Stopwatch.StartNew();
        var cpu=p.TotalProcessorTime;
        double idleCpu=0;
        for(int i=0;i<20;i++){
            Click(trigger);
            var panel=(ProfilePanel)shade.Child!;
            refs.Add(new WeakReference(panel));
            var list=(ListBox)panel.FindName("Results");
            var stage=(Grid)panel.FindName("Stage");
            if(i==0){
                Require(stage.Children.Count==4 || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast,"Expected 3D intro");
                Console.WriteLine("3D intro present: "+(stage.Children.Count==4));
                await Task.Delay(70);
                if(previews)Capture(window,"profile-intro");
            }
            await Task.Delay(440);
            Require(stage.Children.Count==1,"Depth layers should be released");
            if(i==0){
                Sample("Details open");
                if(previews)Capture(window,"profile-contents");
            }
            void Category(string name,int count){
                Click(Get(window,name));window.UpdateLayout();
                Require(list.Items.Count==count,$"{name} count {list.Items.Count}");
            }
            Category("Applications",40);
            Category("Folders",15);
            Category("Background",10);
            Click(Get(window,"Latest snapshot"));
            Category("Browsers",1000);
            list.ScrollIntoView(list.Items[999]);window.UpdateLayout();
            Require(list.ItemContainerGenerator.ContainerFromIndex(500)==null,"Virtualization disabled");
            if(i==0){
                await Task.Delay(200);
                Sample("1,000 tabs");
                if(previews)Capture(window,"profile-tabs");
            }
            if(i==9){
                await Task.Delay(1500);
                p.Refresh();
                var before=p.TotalProcessorTime;
                await Task.Delay(5000);
                p.Refresh();
                idleCpu=(p.TotalProcessorTime-before).TotalMilliseconds;
                Console.WriteLine($"Popup idle CPU {idleCpu:F1} ms in 5 seconds");
            }
            var search=(TextBox)panel.FindName("Search");
            search.Text="Research 49";
            Require(list.Items.Count==20,"Group filter");
            search.Text="work/0/999/";
            Require(list.Items.Count==1,"URL filter");
            Click(Get(window,"Close details"));
            Require(shade.Child==null,"Popup not removed");
            if(i==0||i==9||i==19)Sample("After close "+(i+1));
        }
        var busy=(p.TotalProcessorTime-cpu).TotalMilliseconds-idleCpu;
        Console.WriteLine($"20 mixed interactions: {watch.Elapsed.TotalSeconds-5:F2} sec, {busy:F0} ms CPU, {busy/20:F1} ms CPU per loop");
        await Task.Delay(1200);
        Sample("Settled after close");
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        int retained=refs.Count(r=>r.IsAlive);
        Console.WriteLine("Popup references alive after diagnostic GC: "+retained);
        Require(retained<=1,"Closed popups retained");
        Click(Get(window,"Preview Default"));
        await Task.Delay(450);
        if(previews)Capture(window,"profile-empty");
        Click(Get(window,"Close details"));
        Console.WriteLine("PASS category counts, empty workspace, search, virtual scrolling and popup lifetime");
    }
}
