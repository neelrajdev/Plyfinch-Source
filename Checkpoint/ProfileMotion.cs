using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace Checkpoint;

// WPF only supplies discrete matrix keyframes. Interpolate the projected corner positions
// at the compositor's frame time, including on high-refresh displays.
sealed class LinearMatrixKeyFrame : MatrixKeyFrame
{
    public LinearMatrixKeyFrame(){}
    public LinearMatrixKeyFrame(Matrix target,KeyTime time):base(target,time){}
    protected override Freezable CreateInstanceCore()=>new LinearMatrixKeyFrame();
    protected override Matrix InterpolateValueCore(Matrix start,double t){
        double Lerp(double a,double b)=>a+(b-a)*t;
        return new Matrix(Lerp(start.M11,Value.M11),Lerp(start.M12,Value.M12),
            Lerp(start.M21,Value.M21),Lerp(start.M22,Value.M22),Lerp(start.OffsetX,Value.OffsetX),Lerp(start.OffsetY,Value.OffsetY));
    }
}
public partial class ProfilePanel
{
    void DrawHeader(string icon)
    {
        Color color=Palette.Resolve(accent).Color;
        Color Fade(byte alpha)=>Color.FromArgb(alpha,color.R,color.G,color.B);
        Banner.Background=new LinearGradientBrush(Fade(31),Fade(3),15);
        // Fixed contours, drawn once. The profile emblem uses the same accent as the card.
        for(int i=0;i<14;i++){
            var line=new Path{
                Data=Geometry.Parse("M0,110 C70,100 76,16 149,38 S230,100 320,-20"),
                Stroke=Symbols.Tint(accent,(byte)(15+i*2)),StrokeThickness=1.1};
            Canvas.SetLeft(line,384+i*11);Canvas.SetTop(line,12-i*4);
            Pattern.Children.Add(line);
        }
        for(int i=2;i>=0;i--){
            var plate=new Border{
                Width=60,Height=54,CornerRadius=new CornerRadius(15),
                BorderBrush=Symbols.Tint(accent,(byte)(i==0?242:100)),BorderThickness=new Thickness(1),
                Background=i==0?new LinearGradientBrush(Color.FromRgb(255,244,230),color,65){GradientStops={
                    new GradientStop(color,.45)}}:new LinearGradientBrush(Fade(94),Fade(36),45),
                RenderTransformOrigin=new Point(.5,.5),
                RenderTransform=new MatrixTransform(1,-.12,.12,.96,0,i*7-7)
            };
            if(i==0)plate.Child=Symbols.Draw(icon,32,"#22212C");
            Emblem.Children.Add(plate);
        }
    }

    // Orthographic projection of a solid card. Each face stays planar, so one
    // affine transform per depth slice is exact and no 3D render targets are needed.
    static Matrix Project(double t,double depth)
    {
        var rotation=Matrix3D.Identity;
        rotation.Rotate(new Quaternion(new Vector3D(1,-.44,.035),24*t));
        var scale=1-.093*t;
        return new Matrix(rotation.M11*scale,rotation.M12*scale,rotation.M21*scale,rotation.M22*scale,
            rotation.M31*depth-5*t,rotation.M32*depth+26*t);
    }

    static readonly MatrixAnimationUsingKeyFrames[] Frames=BuildFrames();
    static MatrixAnimationUsingKeyFrames[] BuildFrames()
    {
        var frames=new MatrixAnimationUsingKeyFrames[4];
        for(int layer=0;layer<frames.Length;layer++){
            var motion=new MatrixAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            for(int i=0;i<=45;i++){
                double remaining=1-i/45d;
                motion.KeyFrames.Add(new LinearMatrixKeyFrame(Project(remaining*remaining*remaining,-layer*6),
                    KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(i*6))));
            }
            motion.Freeze();
            frames[layer]=motion;
        }
        return frames;
    }
    public void Open(bool motion=true)
    {
        Dismiss.Focus();
        if(!motion||!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast)return;
        // Rasterize text at one size during rotation instead of filling the glyph cache at every scale.
        Sheet.CacheMode=new BitmapCache(1);
        Sheet.BeginAnimation(OpacityProperty,new DoubleAnimation(.48,1,TimeSpan.FromMilliseconds(128)){FillBehavior=FillBehavior.Stop});
        foreach(Border plate in Emblem.Children){
            var matrix=(MatrixTransform)plate.RenderTransform;
            Matrix rest=matrix.Matrix, raised=rest;
            raised.OffsetY+=rest.OffsetY*1.45;
            matrix.BeginAnimation(MatrixTransform.MatrixProperty,new MatrixAnimationUsingKeyFrames{
                FillBehavior=FillBehavior.Stop,KeyFrames={
                    new LinearMatrixKeyFrame(raised,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))),
                    new LinearMatrixKeyFrame(rest,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(330)))}});
        }
        for(int layer=Frames.Length-1;layer>=0;layer--){
            Border face=Sheet;
            if(layer!=0){
                face=new Border{CornerRadius=Sheet.CornerRadius,Background=Symbols.Tint("#30313E"),
                    BorderBrush=Symbols.Tint(accent,(byte)(135-layer*24)),BorderThickness=new Thickness(1),IsHitTestVisible=false};
                Stage.Children.Insert(Stage.Children.Count-1,face);
            }
            var matrix=new MatrixTransform();
            face.RenderTransformOrigin=new Point(.5,.5);
            face.RenderTransform=matrix;
            if(layer==0){
                var front=Frames[0].Clone();
                front.Completed+=(_,_)=>FinishIntro();
                matrix.BeginAnimation(MatrixTransform.MatrixProperty,front);
            }else matrix.BeginAnimation(MatrixTransform.MatrixProperty,Frames[layer]);
        }
    }

    void FinishIntro(){
        if(Stage.Children.Count>1)Stage.Children.RemoveRange(0,Stage.Children.Count-1);
        Sheet.RenderTransform=Transform.Identity;
        Sheet.CacheMode=null;
    }
    public void Release()
    {
        FinishIntro();
        Request=null;
        Results.ItemsSource=null;
        saved=null;
        savedRows=null;
        tabs=null;
    }
}


