using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Checkpoint;
using static DialogTests;

static class AppearanceTests
{
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static IEnumerable<TextBlock> Labels(DependencyObject o){
        if(o is TextBlock text)yield return text;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
            foreach(var child in Labels(VisualTreeHelper.GetChild(o,i)))yield return child;
    }
    static async Task Sidebar(MainWindow w,bool previews){
        var slot=(Grid)w.FindName("SidebarSlot");
        var rail=(Border)w.FindName("Rail");
        var nav=(StackPanel)w.FindName("Nav");
        var vault=(Vault)typeof(MainWindow).GetField("vault",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(w)!;
        var heading=(TextBlock)w.FindName("Heading");
        var rows=(StackPanel)w.FindName("Rows");
        int count()=>Labels(nav).Count(l=>l.IsVisible && l.Text.Length>1);
        Click(Get(w,"Settings"));await Task.Delay(290);
        var first=rows.Children[0];
        Require(count()==0 && Get(w,"Expand sidebar").IsVisible && rail.ActualWidth<=61,"Expected a compact dock");
        var mark=(Image)w.FindName("AppMark");
        var meters=(StackPanel)w.FindName("UsagePanel");
        var indicator=(Border)w.FindName("NavIndicator");
        void CheckDock(){
            w.UpdateLayout();
            double Y(FrameworkElement e)=>e.TranslatePoint(new Point(),w).Y;
            Require(Y(mark)+mark.ActualHeight<Y(rail) && Y(rail)+rail.ActualHeight<Y(meters),"Floating dock overlaps the logo or meters");
            var current=nav.Children.OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetItemStatus(b)=="Selected");
            Require(Math.Abs(Y(indicator)-Y(current))<1.5,$"Highlight misses target {Y(indicator)} {Y(current)}");
            Require(nav.Children.OfType<Button>().All(b=>b.ActualWidth>=40 && b.ActualHeight>=40 && b.ToolTip!=null),"Compact dock icon size or tooltip missing");
        }
        CheckDock();
        if(previews)Capture(w,"dock-settings");
        Click(Get(w,"Expand sidebar"));await Task.Delay(300);
        if(previews)Capture(w,"sidebar-expanded");
        Require(!vault.Read().FloatingSidebar && count()==8 && Math.Abs(slot.ActualWidth-205)<1 && heading.Text=="Settings" && rows.Children[0]==first,$"Full sidebar state {vault.Read().FloatingSidebar} labels {count()} width {slot.ActualWidth} page {heading.Text} same {rows.Children[0]==first}");
        Click(Get(w,"Collapse sidebar"));await Task.Delay(300);
        Require(vault.Read().FloatingSidebar && count()==0 && Math.Abs(slot.ActualWidth-76)<1,"Expected a saved dock");
        Click(Get(w,"Reduce motion"));
        Click(Get(w,"Switch sidebar layout"));
        Require(slot.Width==205 && !vault.Read().FloatingSidebar,"Sidebar should change without animation");
        Click(Get(w,"Switch sidebar layout"));
        Require(slot.Width==76 && vault.Read().FloatingSidebar,"Dock should return without animation");
        Click(Get(w,"Reduce motion"));
        w.Width=880;w.Height=610;
        Click(Get(w,"Running apps"));await Task.Delay(260);w.UpdateLayout();
        var bottom=Get(w,"Expand sidebar");
        Require(bottom.TranslatePoint(new Point(0,bottom.ActualHeight),w).Y<605 && rail.ActualHeight<595,"Dock cropped in small window");
        CheckDock();
        if(previews)Capture(w,"dock-small");
        Click(Get(w,"Expand sidebar"));
        Click(Get(w,"Collapse sidebar"));
        await Task.Delay(320);
        Require(Math.Abs(slot.ActualWidth-76)<1 && count()==0 && vault.Read().FloatingSidebar,"Interrupted transition lost the final layout");
        Click(Get(w,"Guide"));Click(Get(w,"Insights"));Click(Get(w,"Home"));
        w.Width=1100;w.Height=770;
        await Task.Delay(290);
        CheckDock();
        Console.WriteLine("PASS dock, sidebar persistence, layout switch, reduced motion, small-window fit and navigation");
    }
    internal static async Task Run(MainWindow w,bool previews=false){
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var timer=(DispatcherTimer)typeof(MainWindow).GetField("metricsTimer",flags)!.GetValue(w)!;
        var update=typeof(MainWindow).GetMethod("UpdateUsage",flags)!;
        var shift=typeof(MainWindow).GetMethod("ShiftLandscape",flags)!;
        var cpu=(TextBlock)w.FindName("Cpu");
        var ram=(TextBlock)w.FindName("Ram");
        var detail=(TextBlock)w.FindName("TotalRam");
        var cpuFill=(ScaleTransform)w.FindName("CpuFill");
        var ramFill=(ScaleTransform)w.FindName("RamFill");
        void Sample(int c,int m,ulong free)=>update.Invoke(w,[c,m,free<<30,16UL<<30]);
        await Sidebar(w,previews);
        if(previews){
            Click(Get(w,"Home"));await Task.Delay(430);Capture(w,"vista-home");
            Click(Get(w,"Guide"));await Task.Delay(270);Capture(w,"vista-guide");
            Click(Get(w,"Home"));
            w.Width=880;w.Height=610;
            Click(Get(w,"Settings"));Click(Get(w,"Choose theme"));await Task.Delay(230);Capture(w,"vista-gallery");
            foreach(var theme in ThemePreset.BuiltIns){
                Click(Get(w,"Use "+theme.Name));
                Click(Get(w,"Home"));await Task.Delay(385);
                Capture(w,"vista-"+theme.Name);
                if(theme.Name=="Iris"){
                    w.Width=1100;w.Height=770;
                    Click(Get(w,"Settings"));await Task.Delay(265);Capture(w,"dock-iris");
                    Click(Get(w,"Expand sidebar"));await Task.Delay(305);Capture(w,"expanded-iris");
                    Click(Get(w,"Collapse sidebar"));await Task.Delay(305);
                    w.Width=880;w.Height=610;
                }
                Click(Get(w,"Settings"));Click(Get(w,"Choose theme"));
            }
            Click(Get(w,"Use Harbor"));Click(Get(w,"Home"));w.Width=1500;w.Height=820;
            await Task.Delay(460);Capture(w,"vista-wide");
            w.Width=1100;w.Height=770;
        }
        Click(Get(w,"Guide"));w.UpdateLayout();
        var rows=(StackPanel)w.FindName("Rows");
        var tabs=rows.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().Count();
        for(int i=0;i<tabs;i++){
            Click((Button)rows.Children.OfType<WrapPanel>().Single().Children[i]);w.UpdateLayout();
            var lines=Labels(rows).Where(t=>t.Text.Length>42).ToList();
            Require(lines.Count>0 && lines.All(t=>t.ToolTip==null),"Repeated tooltip in guide");
        }
        Click(Get(w,"Home"));timer.Stop();
        Sample(8,50,8);await Task.Delay(500);
        Sample(88,75,4);
        shift.Invoke(w,[.85,false]);
        bool motion=SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
        await Task.Delay(90);
        if(motion)Require(cpuFill.ScaleX>.08 && cpuFill.ScaleX<.88 && cpu.Text!="8%" && cpu.Text!="88%","Expected intermediate counter and bar");
        await Task.Delay(450);
        Require(cpu.Text=="88%" && ram.Text=="75%" && detail.Text.StartsWith(12d.ToString("0.0")) &&
            Math.Abs(cpuFill.ScaleX-.88)<.001 && Math.Abs(ramFill.ScaleX-.75)<.001,"Meter value drift");
        Click(Get(w,"Settings"));Click(Get(w,"Reduce motion"));
        Sample(0,100,0);
        Require(cpuFill.ScaleX==0 && ramFill.ScaleX==1 && cpu.Text=="0%" && ram.Text=="100%","Reduced motion meter");
        Require(((TranslateTransform)w.FindName("ShoreOffset")).X==0,"Reduced motion did not reset landscape");
        Click(Get(w,"Reduce motion"));Click(Get(w,"Home"));
        timer.Start();
        Console.WriteLine("PASS all Guide chapters without duplicate tips, interpolated meters, endpoints and reduced motion");
        if(previews){
            await Task.Delay(1100);
            var proc=Process.GetCurrentProcess();
            var cpuTime=proc.TotalProcessorTime;
            await Task.Delay(10000);proc.Refresh();
            Console.WriteLine($"Home with automatic meters, 10s offscreen sample: {(proc.TotalProcessorTime-cpuTime).TotalMilliseconds:F1} ms CPU, {proc.WorkingSet64/1048576d:F1} MiB working set");
        }
    }
}
