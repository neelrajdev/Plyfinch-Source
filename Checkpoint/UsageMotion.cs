using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Checkpoint;

public partial class MainWindow
{
    int lastCpu=-1,lastMemory=-1,lastUsed=-1;
    static readonly TimeSpan MeterTime=TimeSpan.FromMilliseconds(360);

    void Metrics(){
        var (cpu,memory,free,total)=Desktop.Usage();
        UpdateUsage(cpu,memory,free,total);
    }
    void UpdateUsage(int cpu,int memory,ulong free,ulong total){
        bool animate=MotionEnabled && IsLoaded && WindowState!=WindowState.Minimized;
        void Change(ScaleTransform fill,TextBlock number,int previous,int next){
            if(previous==next)return;
            double start=fill.ScaleX;
            fill.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            fill.ScaleX=next/100d;
            if(animate && previous>=0)
                fill.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(start,fill.ScaleX,MeterTime){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            Counter(number,previous,next,v=>v+"%",animate);
        }
        Change(CpuFill,Cpu,lastCpu,cpu);
        Change(RamFill,Ram,lastMemory,memory);
        int used=(int)Math.Round((total-free)/107374182.4);
        if(used!=lastUsed)
            Counter(TotalRam,lastUsed,used,v=>$"{v/10d:0.0} of {total/1073741824d:0.0} GB in use",animate);
        lastCpu=cpu;lastMemory=memory;lastUsed=used;
    }
    static void Counter(TextBlock text,int from,int to,Func<int,string> format,bool animate){
        text.BeginAnimation(TextBlock.TextProperty,null);
        text.Text=format(to);
        if(!animate || from<0)return;
        var frames=new StringAnimationUsingKeyFrames{Duration=MeterTime,FillBehavior=FillBehavior.Stop};
        int shown=-1;
        for(int i=0;i<=15;i++){
            double t=i/15d;
            int current=(int)Math.Round(to+(from-to)*Math.Pow(1-t,3));
            if(current==shown)continue;
            shown=current;
            frames.KeyFrames.Add(new DiscreteStringKeyFrame(format(current),KeyTime.FromPercent(t)));
        }
        text.BeginAnimation(TextBlock.TextProperty,frames);
        var movement=new TranslateTransform();
        text.RenderTransform=movement;
        movement.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(to>from?2:-2,0,MeterTime){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        text.BeginAnimation(OpacityProperty,new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(220)){FillBehavior=FillBehavior.Stop});
    }
    void StopEffects(){
        CpuFill.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        RamFill.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        foreach(var label in new[]{Cpu,Ram,TotalRam}){
            label.BeginAnimation(TextBlock.TextProperty,null);
            label.BeginAnimation(OpacityProperty,null);
            label.RenderTransform=Transform.Identity;
        }
        ShiftLandscape(0,true);
    }
}
