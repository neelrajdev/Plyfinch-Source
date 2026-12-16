using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace Setup
{
    // A small orthographic scene. Shared static meshes and compositor animations
    // keep the wizard responsive while Windows Installer runs on a worker thread.
    public partial class Wizard
    {
        readonly AxisAngleRotation3D tilt = new AxisAngleRotation3D(new Vector3D(1,0,0),-46);
        readonly AxisAngleRotation3D twist = new AxisAngleRotation3D(new Vector3D(0,0,1),-28);
        readonly AxisAngleRotation3D sway = new AxisAngleRotation3D(new Vector3D(0,1,0),0);
        readonly TranslateTransform3D[] layers = new TranslateTransform3D[3];
        static Color Ink(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        static Brush Gloss(string light,string center,string dark) => new LinearGradientBrush {
            StartPoint=new Point(.08,0),EndPoint=new Point(.85,1),
            GradientStops={new GradientStop(Ink(light),0),new GradientStop(Ink(center),.45),new GradientStop(Ink(dark),1)}
        };

        static Point[] Rim(double radius){
            var points=new List<Point>();
            double corner=radius*.255, inset=radius-corner;
            for(int k=0;k<4;k++){
                double x=k==0 || k==3?inset:-inset, y=k<2?inset:-inset;
                for(int j=0;j<=10;j++){
                    double a=Math.PI/2*(k+j/10d);
                    points.Add(new Point(x+corner*Math.Cos(a),y+corner*Math.Sin(a)));
                }
            }
            return points.ToArray();
        }
        static MeshGeometry3D Surface(double radius,double z){
            var mesh=new MeshGeometry3D();
            var points=Rim(radius);
            mesh.Positions.Add(new Point3D(0,0,z));
            mesh.TextureCoordinates.Add(new Point(.5,.5));
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                mesh.Positions.Add(new Point3D(p.X,p.Y,z));
                mesh.TextureCoordinates.Add(new Point(.5+.5*p.X/radius,.5-.5*p.Y/radius));
                mesh.TriangleIndices.Add(0);mesh.TriangleIndices.Add(i+1);mesh.TriangleIndices.Add((i+1)%points.Length+1);
            }
            mesh.Freeze();return mesh;
        }
        static MeshGeometry3D Edge(double lower,double upper,double bottom,double top){
            var mesh=new MeshGeometry3D();
            var a=Rim(lower);var b=Rim(upper);
            for(int i=0;i<a.Length;i++){
                mesh.Positions.Add(new Point3D(a[i].X,a[i].Y,bottom));
                mesh.Positions.Add(new Point3D(b[i].X,b[i].Y,top));
                mesh.TextureCoordinates.Add(new Point(.5+.5*a[i].X/lower,1));
                mesh.TextureCoordinates.Add(new Point(.5+.5*b[i].X/upper,0));
                int n=i*2,m=((i+1)%a.Length)*2;
                foreach(int index in new[]{n,m,m+1,n,m+1,n+1})mesh.TriangleIndices.Add(index);
            }
            mesh.Freeze();return mesh;
        }
        static GeometryModel3D Part(MeshGeometry3D geometry,Brush brush){
            var material=new MaterialGroup();
            material.Children.Add(new DiffuseMaterial(Brushes.Black));
            material.Children.Add(new EmissiveMaterial(brush));
            var model=new GeometryModel3D(geometry,material);
            model.Freeze();
            return model;
        }
        void BuildScene(){
            var root=new Model3DGroup();
            var pose=new Transform3DGroup();
            pose.Children.Add(new RotateTransform3D(twist));
            pose.Children.Add(new RotateTransform3D(tilt));
            pose.Children.Add(new RotateTransform3D(sway));
            root.Transform=pose;
            var face=Surface(.965,.04);
            var side=Edge(1,1,-.088,0);
            var lip=Edge(1,.965,0,.04);
            var bottom=Edge(.97,1,-.115,-.088);
            var colors=new[]{
                new[]{"#6D65E4","#4E31B8","#241753","#AA83FF","#443397"},
                new[]{"#75FCFF","#3088DD","#18377F","#A4FFFF","#165BB7"},
                new[]{"#494A87","#191C49","#101436","#EDF5FF","#7769E0"}
            };
            for(int i=0;i<3;i++){
                var c=colors[i];var tile=new Model3DGroup();
                layers[i]=new TranslateTransform3D(0,0,(i-1)*.43);
                tile.Transform=layers[i];
                tile.Children.Add(Part(bottom,Gloss(c[4],c[2],c[1])));
                tile.Children.Add(Part(side,new LinearGradientBrush {
                    StartPoint=new Point(0,0),EndPoint=new Point(1,0),
                    GradientStops={new GradientStop(Ink(c[2]),0),new GradientStop(Ink(c[4]),.22),
                        new GradientStop(Ink(c[0]),.63),new GradientStop(Ink(c[3]),.69),
                        new GradientStop(Ink(c[4]),.74),new GradientStop(Ink(c[2]),1)}
                }));
                tile.Children.Add(Part(lip,Gloss(c[3],c[0],c[3])));
                tile.Children.Add(Part(face,Gloss(c[0],c[1],c[2])));
                if(i==2){
                    var mark=new BitmapImage();
                    mark.BeginInit();mark.DecodePixelWidth=256;
                    mark.UriSource=new Uri("pack://application:,,,/Art/logo.png");mark.EndInit();mark.Freeze();
                    // Diffuse black behind the transparent logo would obscure the glass.
                    var logo=new GeometryModel3D(Surface(.64,.046),new EmissiveMaterial(new ImageBrush(mark)));
                    logo.Freeze();tile.Children.Add(logo);
                }
                root.Children.Add(tile);
            }
            Stage.Children.Add(new ModelVisual3D{Content=root});
            if(!motion)return;
            for(int i=0;i<3;i++){
                var landing=new DoubleAnimation((i-1)*1.65+.6,layers[i].OffsetZ,TimeSpan.FromMilliseconds(780)){
                    BeginTime=TimeSpan.FromMilliseconds(i*95),EasingFunction=new BackEase{Amplitude=.35,EasingMode=EasingMode.EaseOut},
                    FillBehavior=FillBehavior.Stop};
                layers[i].BeginAnimation(TranslateTransform3D.OffsetZProperty,landing);
            }
            twist.BeginAnimation(AxisAngleRotation3D.AngleProperty,new DoubleAnimation(-78,-28,TimeSpan.FromMilliseconds(970)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            sway.BeginAnimation(AxisAngleRotation3D.AngleProperty,new DoubleAnimation(-6,6,TimeSpan.FromSeconds(3.8)){
                RepeatBehavior=RepeatBehavior.Forever,AutoReverse=true,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
            Scene.MouseMove+=(_,e)=>{
                if(operation!=null || ready)return;
                var point=e.GetPosition(Scene);
                Move(twist,-28+12*(point.X/Scene.ActualWidth-.5),270);
                Move(tilt,-46+11*(point.Y/Scene.ActualHeight-.5),270);
            };
            Scene.MouseLeave+=(_,e)=>{if(operation==null && !ready)SceneState(0);};
        }
        void Move(AxisAngleRotation3D axis,double to,int ms){
            double from=axis.Angle;
            axis.Angle=to;
            axis.BeginAnimation(AxisAngleRotation3D.AngleProperty,motion?
                new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop}:null);
        }
        void SceneState(int state){
            // 0 configure, 1 install, 2 ready
            Move(tilt,state==2?-16:state==1?-56:-46,650);
            Move(twist,state==2?-6:state==1?32:-28,880);
            for(int i=0;i<3;i++){
                double target=(i-1)*(state==2?.19:state==1?.56:.43);
                var layer=layers[i];
                double from=layer.OffsetZ;
                layer.OffsetZ=target;
                DoubleAnimation animation=null;
                if(motion){
                    animation=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(580)){
                        EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
                    if(state==1 && i!=1){
                        animation.From=(i-1)*.31;animation.AutoReverse=true;animation.RepeatBehavior=RepeatBehavior.Forever;
                        animation.Duration=TimeSpan.FromMilliseconds(1050);
                    }
                }
                layer.BeginAnimation(TranslateTransform3D.OffsetZProperty,animation);
            }
        }
    }
}
