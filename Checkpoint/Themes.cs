using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace Checkpoint;

public partial class MainWindow
{
    IEnumerable<ThemePreset> AllThemes=>ThemePreset.BuiltIns.Concat(db.ImportedThemes.Where(t=>t.Valid()));

    void ApplyTheme(){
        var theme=AllThemes.FirstOrDefault(t=>t.Name==db.Theme)??ThemePreset.BuiltIns[db.LightTheme?4:0];
        Palette.Set(theme);
        Palette.Install(this);
        Palette.Motion=MotionEnabled;
        ProfilePanel.RefreshPalette();
        var brand=Palette.Get("Brand").Color;
        var panel=Palette.Get("Surface").Color;
        CpuBar.Background=new LinearGradientBrush(Palette.Get("Success").Color,Palette.Mix(Palette.Get("Success").Color,brand,.27),0);
        RamBar.Background=new LinearGradientBrush(Palette.Mix(brand,Palette.Hex(Palette.Day?"#5244AD":"#ADA5FF"),.83),brand,0);
        var scene=Landscape.Load(theme);
        Sky.Fill=new ImageBrush(scene.Sky){Stretch=Stretch.UniformToFill};
        Shore.Fill=new ImageBrush(scene.Shore){Stretch=Stretch.UniformToFill};
        Hero.Background=Palette.Get("Surface");
        Color Tint(byte alpha)=>Color.FromArgb(alpha,panel.R,panel.G,panel.B);
        Veil.Background=new LinearGradientBrush{
            StartPoint=new Point(0,.5),EndPoint=new Point(1,.5),
            GradientStops={new GradientStop(Tint(250),0),new GradientStop(Tint(228),.29),
                new GradientStop(Tint(174),.42),new GradientStop(Tint(0),.54),
                new GradientStop(Tint(0),.7),new GradientStop(Tint(110),1)}};
        ShiftLandscape(0,true);
    }

    void FitVista(object sender,SizeChangedEventArgs e){
        Vista.Clip=new RectangleGeometry(new Rect(e.NewSize),13,13);
    }
    double landscapePosition;
    void TrackLandscape(object sender,System.Windows.Input.MouseEventArgs e){
        if(!MotionEnabled || Hero.ActualWidth<=0)return;
        double x=Math.Clamp(e.GetPosition(Hero).X/Hero.ActualWidth*2-1,-1,1);
        if(Math.Abs(x-landscapePosition)>.085)ShiftLandscape(x);
    }
    void RevealLandscape(){
        ShiftLandscape(MotionEnabled?-.92:0,true);
        ShiftLandscape(0);
    }
    void ShiftLandscape(double x,bool immediate=false){
        landscapePosition=x;
        void Slide(TranslateTransform offset,double target){
            double start=offset.X;
            offset.BeginAnimation(TranslateTransform.XProperty,null);
            offset.X=target;
            if(immediate || !MotionEnabled || Math.Abs(start-target)<.1)return;
            offset.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(start,target,TimeSpan.FromMilliseconds(320)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }
        Slide(SkyOffset,-5*x);Slide(ShoreOffset,-15*x);
    }
    static Rectangle Panorama(ImageSource image)=>new(){
        Fill=new ImageBrush(image){Stretch=Stretch.UniformToFill,Viewbox=new Rect(.265,0,.65,1)},
        RenderTransformOrigin=new Point(.5,.55),RenderTransform=new ScaleTransform()
    };
    void PreviewShift(Rectangle layer,double scale){
        var zoom=(ScaleTransform)layer.RenderTransform;
        var effect=new DoubleAnimation(zoom.ScaleX,scale,TimeSpan.FromMilliseconds(240)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        zoom.ScaleX=zoom.ScaleY=scale;
        zoom.BeginAnimation(ScaleTransform.ScaleXProperty,MotionEnabled?effect:null);
        zoom.BeginAnimation(ScaleTransform.ScaleYProperty,MotionEnabled?effect:null);
    }
    void Themes(){
        Add(Tools,ButtonFor("Settings","",()=>Render(8)));
        Add(Tools,ButtonFor("Import theme","download",ImportTheme,true));
        bool pending=db.Theme!="" && db.Theme!=Palette.Current.Name;
        if(pending)Card("Restart to use "+db.Theme,"Your current theme stays active until you restart.",ButtonFor("Restart now","refresh-cw",Restart));
        Paragraph("Choose a theme","Select a landscape and its colors. Move across the Home banner to explore the scene.");
        var grid=new UniformGrid{Columns=3,Margin=new Thickness(-5,0,-5,0)};
        Rows.Children.Add(grid);
        foreach(var theme in AllThemes){
            bool active=theme.Name==Palette.Current.Name;
            var b=ButtonFor("","",()=>{
                if(EditLibrary(n=>{n.Theme=theme.Name;n.LightTheme=Palette.Luma(Palette.Hex(theme.Background))>.5;})){
                    ApplyTheme();Render(14);
                }
            });
            AutomationProperties.SetName(b,"Use "+theme.Name);
            AutomationProperties.SetItemStatus(b,active?"Selected":"");
            b.ToolTip="Apply "+theme.Name;
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Background=Paint(Panel);b.Padding=new Thickness(10);b.Margin=new Thickness(5,0,5,10);
            b.BorderBrush=active?Palette.Get("Brand"):Palette.Get("Line");
            var content=new StackPanel();
            var thumbnail=Landscape.Load(theme,true);
            var preview=new Grid{Height=94,ClipToBounds=true,IsHitTestVisible=false};
            preview.SizeChanged+=(_,e)=>preview.Clip=new RectangleGeometry(new Rect(e.NewSize),6,6);
            var distant=Panorama(thumbnail.Sky);
            var near=Panorama(thumbnail.Shore);
            preview.Children.Add(distant);preview.Children.Add(near);
            b.MouseEnter+=(_,_)=>PreviewShift(near,1.045);
            b.MouseLeave+=(_,_)=>PreviewShift(near,1);
            var swatches=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(9)};
            foreach(string color in new[]{theme.Background,theme.Accent}){
                swatches.Children.Add(new Ellipse{Width=14,Height=14,Fill=Palette.Brush(Palette.Hex(color)),
                    Stroke=Brushes.White,StrokeThickness=1,Margin=new Thickness(0,0,4,0)});
            }
            preview.Children.Add(swatches);
            content.Children.Add(preview);
            var caption=new DockPanel{Margin=new Thickness(3,10,3,1)};
            if(active){var check=Symbols.Draw("circle-check",16,Accent);DockPanel.SetDock(check,Dock.Right);caption.Children.Add(check);}
            caption.Children.Add(Label(theme.Name,13.5,Light,true));
            content.Children.Add(caption);b.Content=content;grid.Children.Add(b);
        }
        Paragraph("From a file","Import a .plyfinch-theme.json file, then restart Plyfinch now or later. Only the name and two colors are read. Your workspace data stays on this PC.");
    }
    void ImportTheme(){
        var picker=new OpenFileDialog{Title="Import a Plyfinch theme",Filter="Plyfinch themes (*.json)|*.json",CheckFileExists=true};
        if(picker.ShowDialog(this)!=true)return;
        try{
            using var stream=File.OpenRead(picker.FileName);
            InstallTheme(stream);
        }catch(System.Text.Json.JsonException){Alert("This file is not a valid Plyfinch theme. Choose a JSON file with a name, version, background and accent.");}
        catch(Exception e){Alert(e.Message);}
    }
    void InstallTheme(Stream stream){
            var theme=ThemePreset.Import(stream);
            if(AllThemes.Any(t=>string.Equals(t.Name,theme.Name,StringComparison.OrdinalIgnoreCase))){
                Alert("A theme with that name already exists. Choose a different name.");return;
            }
            if(!EditLibrary(n=>{n.ImportedThemes=[..db.ImportedThemes,theme];n.Theme=theme.Name;}))return;
            Render(14);
            var restart=new Prompt("Restart Plyfinch?","“"+theme.Name+"” is ready. Restart to apply it. Unsaved checkmarks will reset. Your other apps stay open.","Restart now","refresh-cw");
            ((TextBlock)((Button)restart.FindName("Cancel")).Content).Text="Later";
            if(Ask(restart))Restart();
    }
    void Restart(){
        if(busy || Environment.ProcessPath==null)return;
        try{
            using var child=Process.Start(new ProcessStartInfo(Environment.ProcessPath){
                UseShellExecute=false,WorkingDirectory=AppContext.BaseDirectory,ArgumentList={"--restart",Environment.ProcessId.ToString()}});
            if(child!=null)Close();
        }catch(Exception e){Alert(e.Message);}
    }
}

