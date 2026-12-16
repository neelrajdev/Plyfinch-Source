using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Checkpoint;

static class Symbols
{
    public static readonly (string Icon,string Label,string Color)[] Choices=[
        ("gamepad-2","Gaming","#FFA779"),("briefcase-business","Work","#B9A5FF"),
        ("braces","Code","#74DCC7"),("book-open","Study","#7FBBFF"),
        ("headphones","Music","#F490BE"),("flag","Flag","#F8CB71"),
        ("sparkles","Creative","#D6A2FF"),("monitor","Meeting","#8FC8FF")];
    static readonly ResourceDictionary Outlines=new(){Source=new Uri("/Plyfinch;component/Icons.xaml",UriKind.Relative)};
    public static Geometry GeometryFor(string icon)=>(Geometry)Outlines[icon];
    public static string ColorOf(string icon)=>Choices.FirstOrDefault(c=>c.Icon==icon).Color??"#FF9968";
    public static SolidColorBrush Tint(string color,byte alpha=255)
    {
        if(alpha==255)return Palette.Resolve(color);
        var c=Palette.Resolve(color).Color;
        c.A=alpha;
        var brush=new SolidColorBrush(c);
        brush.Freeze();
        return brush;
    }
    public static Viewbox Draw(string icon,double size,string? color=null)
    {
        var path=new Path{Data=(Geometry)Outlines[icon],StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        if(color!=null)path.Stroke=Tint(color);
        else path.SetBinding(Shape.StrokeProperty,new Binding("Foreground"){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(Button),1)});
        var canvas=new Canvas{Width=24,Height=24};
        canvas.Children.Add(path);
        return new Viewbox{Child=canvas,Height=size,Width=size,VerticalAlignment=VerticalAlignment.Center};
    }
    public static Border Tile(string icon,string color,double size=44)=>new(){
        Height=size,Width=size,Background=Tint(color,27),BorderBrush=Tint(color,48),
        BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(size*.29),
        VerticalAlignment=VerticalAlignment.Center,Child=Draw(icon,size*.53,color)};
}
