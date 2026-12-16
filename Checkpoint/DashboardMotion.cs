using System.Windows;
using System.Windows.Media.Animation;

namespace Checkpoint;

static class Motion
{
    public static void Enter(FrameworkElement element,double offset,int ms){
        var move=new System.Windows.Media.TranslateTransform();
        element.RenderTransform=move;
        var timing=new CubicEase{EasingMode=EasingMode.EaseOut};
        move.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(offset,0,TimeSpan.FromMilliseconds(ms)){EasingFunction=timing,FillBehavior=FillBehavior.Stop});
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(ms*.78)){EasingFunction=timing,FillBehavior=FillBehavior.Stop});
    }
}
public partial class MainWindow
{
    bool MotionEnabled=>!db.ReduceMotion && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    bool closingAnimated;
    void AnimateIn()
    {
        if(!MotionEnabled || closingAnimated)return;
        Frame.BeginAnimation(OpacityProperty,new DoubleAnimation(.76,1,TimeSpan.FromMilliseconds(145)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    void CloseAnimated()
    {
        if(busy || closingAnimated)return;
        if(!MotionEnabled){Close();return;}
        closingAnimated=true;
        Frame.IsHitTestVisible=false;
        var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(90));
        fade.Completed+=(_,_)=>{if(IsLoaded)Close();};
        Frame.BeginAnimation(OpacityProperty,fade);
    }

    void ShowProgress(string title,string detail)
    {
        bool starting=ProgressShade.Visibility!=Visibility.Visible;
        ProgressShade.Visibility=Visibility.Visible;
        ProgressDetail.Text=detail;
        ProgressTitle.Text=title;
        if(!MotionEnabled)return;
        if(starting){
            ProgressSpin.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
                new DoubleAnimation(0,360,TimeSpan.FromMilliseconds(850)){RepeatBehavior=RepeatBehavior.Forever});
        }
        var typing=new StringAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        for(int n=1;n<=title.Length;n++)
            typing.KeyFrames.Add(new DiscreteStringKeyFrame(title[..n],KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(n*12))));
        ProgressTitle.BeginAnimation(System.Windows.Controls.TextBlock.TextProperty,typing);
    }
    void HideProgress()
    {
        if(ProgressShade.Visibility!=Visibility.Visible)return;
        ProgressShade.Visibility=Visibility.Collapsed;
        ProgressSpin.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,null);
        ProgressTitle.BeginAnimation(System.Windows.Controls.TextBlock.TextProperty,null);
    }
}
