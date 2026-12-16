using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Checkpoint;

public partial class MainWindow
{
    void LayoutPreview(Session snapshot){
        var windows=snapshot.Items.SelectMany(item=>item.Windows.Where(w=>w.Bounds is {Width:>0,Height:>0,Display:not null})
            .Select(w=>(item.Name,Bounds:w.Bounds!))).ToList();
        if(windows.Count==0)return;
        var screens=windows.Select(pair=>pair.Bounds.Display!).Distinct().ToList();
        var left=screens.Min(d=>d.X);
        var top=screens.Min(d=>d.Y);
        double width=screens.Max(d=>d.X+d.Width)-left;
        double height=screens.Max(d=>d.Y+d.Height)-top;
        if(width<=0||height<=0)return;
        var canvas=new Canvas{Width=width,Height=height,ClipToBounds=true};
        double unit=Math.Max(width/420,height/112);
        void Draw(int x,int y,int w,int h,string color,string name){
            var tile=new Border{Width=w,Height=h,CornerRadius=new CornerRadius(3*unit),ClipToBounds=true,
                BorderBrush=Symbols.Tint(color),BorderThickness=new Thickness(unit),
                Background=Symbols.Tint(color,name==""?(byte)20:(byte)70),ToolTip=name==""?"Saved display":name};
            if(name!="" && w>65*unit && h>22*unit)tile.Child=new TextBlock{Text=name,Margin=new Thickness(4*unit),FontSize=10*unit,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis};
            Canvas.SetLeft(tile,x-left);Canvas.SetTop(tile,y-top);canvas.Children.Add(tile);
        }
        foreach(var screen in screens)Draw(screen.X,screen.Y,screen.Width,screen.Height,"#808399","");
        int i=0;
        foreach(var (name,pos) in windows.OrderByDescending(p=>(long)p.Bounds.Width*p.Bounds.Height).Take(40)){
            var d=pos.Display!;
            var color=Symbols.Choices[i++%Symbols.Choices.Length].Color;
            if(pos.State==3)Draw(d.X,d.Y,d.Width,d.Height,color,name);
            else Draw(pos.X,pos.Y,pos.Width,pos.Height,color,name);
        }
        var view=new Viewbox{Child=canvas,Height=118,MaxWidth=490,Stretch=Stretch.Uniform};
        var head=new DockPanel();
        var button=ButtonFor("Preview layout","panels-top-left",()=>view.Visibility=view.IsVisible?Visibility.Collapsed:Visibility.Visible);
        DockPanel.SetDock(button,Dock.Right);head.Children.Add(button);
        head.Children.Add(Label(screens.Count+" display"+(screens.Count==1?"":"s")+"   ·   "+windows.Count+" window"+(windows.Count==1?"":"s"),14,Light,true));
        var body=new StackPanel();
        body.Children.Add(head);view.Margin=new Thickness(0,14,0,0);view.Visibility=Visibility.Collapsed;
        body.Children.Add(view);
        Rows.Children.Add(new Border{Child=body,CornerRadius=new CornerRadius(12),Background=Paint(Panel),Padding=new Thickness(16,12,16,12),Margin=new Thickness(0,0,0,10)});
    }
}
