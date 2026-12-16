using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Checkpoint;

public partial class MainWindow
{
    Button? layoutChoice;
    string SidebarAction=>db.FloatingSidebar?"Expand sidebar":"Collapse sidebar";
    static readonly CubicEase SidebarEase=new(){EasingMode=EasingMode.EaseOut};

    void InitializeSidebar(){
        CollapseSidebar.Content=Symbols.Draw("panel-left-close",19);
        ExpandSidebar.Content=Symbols.Draw("panel-left-open",19);
        var sections=new[]{(5,"Home","layout-dashboard"),(0,"Running apps","monitor"),(2,"Workspaces","layers"),
            (1,"History","history"),(6,"Automations","sparkles"),(7,"Insights","activity"),(8,"Settings","settings-2"),(13,"Guide","book-open")};
        foreach(var (id,title,icon) in sections){
            var button=ButtonFor(title,icon,()=>Render(id),quiet:true);
            button.Tag=id;
            button.RenderTransformOrigin=new Point(.5,.5);
            AutomationProperties.SetHelpText(button,"Open "+title);
            ToolTipService.SetPlacement(button,PlacementMode.Right);
            ToolTipService.SetHorizontalOffset(button,9);
            ToolTipService.SetInitialShowDelay(button,260);
            var glyph=(FrameworkElement)((StackPanel)button.Content).Children[0];
            glyph.RenderTransformOrigin=new Point(.5,.5);
            var scale=new ScaleTransform();
            glyph.RenderTransform=scale;
            void Hover(double target){
                var tween=MotionEnabled?Tween(scale.ScaleX,target,145):null;
                scale.ScaleX=scale.ScaleY=target;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,tween);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,tween);
            }
            button.MouseEnter+=(_,_)=>Hover(1.09);
            button.MouseLeave+=(_,_)=>Hover(1);
            Nav.Children.Add(button);
            nav.Add(button);
        }
        Nav.SizeChanged+=(_,_)=>PositionIndicator(false);
        PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.B || Keyboard.Modifiers!=ModifierKeys.Control || busy ||
                Shade.IsVisible || Keyboard.FocusedElement is TextBoxBase)return;
            e.Handled=true;
            if(!e.IsRepeat)ToggleSidebar();
        };
        ArrangeSidebar(false);
    }

    static DoubleAnimation Tween(double from,double to,int ms)=>new(from,to,TimeSpan.FromMilliseconds(ms)){
        EasingFunction=SidebarEase,FillBehavior=FillBehavior.Stop};

    void SidebarClick(object sender,RoutedEventArgs e){
        if(busy || Shade.IsVisible)return;
        bool focused=((Button)sender).IsKeyboardFocused;
        ToggleSidebar();
        if(focused)(db.FloatingSidebar?ExpandSidebar:CollapseSidebar).Focus();
    }

    void ToggleSidebar(){
        if(onboarding || busy || Shade.IsVisible || !EditLibrary(next=>next.FloatingSidebar=!next.FloatingSidebar))return;
        ArrangeSidebar(MotionEnabled);
        if(layoutChoice!=null)layoutChoice.Content=SidebarAction;
    }

    void ArrangeSidebar(bool animate){
        bool dock=db.FloatingSidebar;
        double start=SidebarSlot.Width;
        var moving=nav.Cast<FrameworkElement>().Append(UsagePanel);
        Point Anchor(FrameworkElement c){
            if(c is Button b)c=(FrameworkElement)((StackPanel)b.Content).Children[0];
            return c.TranslatePoint(new Point(c.ActualWidth/2,0),SidebarSlot);
        }
        var origins=animate?moving.ToDictionary(c=>c,Anchor):null;
        SidebarSlot.BeginAnimation(WidthProperty,null);
        SidebarSlot.Width=dock?76:205;
        Rail.Width=dock?60:205;
        Rail.VerticalAlignment=dock?VerticalAlignment.Center:VerticalAlignment.Stretch;
        Rail.Margin=dock?new Thickness(14,62,0,92):new Thickness(0);
        Rail.Padding=dock?new Thickness(7,7,7,6):new Thickness(15,69,15,0);
        Rail.CornerRadius=new CornerRadius(dock?20:0);
        Rail.BorderThickness=dock?new Thickness(1):new Thickness(0,0,1,0);
        Rail.SetResourceReference(Border.BackgroundProperty,dock?"InkSurface":"InkRail");
        Rail.SetResourceReference(Border.BorderBrushProperty,dock?"InkEdge":"InkLine");
        RailHeader.Margin=new Thickness(28,17,16,0);
        AppMark.HorizontalAlignment=HorizontalAlignment.Left;
        CollapseSidebar.Visibility=UsageHeading.Visibility=TotalRam.Visibility=dock?Visibility.Collapsed:Visibility.Visible;
        ExpandSidebar.Visibility=DockDivider.Visibility=NavIndicator.Visibility=dock?Visibility.Visible:Visibility.Collapsed;
        UsagePanel.Margin=dock?new Thickness(13,0,2,18):new Thickness(26,0,26,19);
        UsagePanel.SetValue(TextBlock.FontSizeProperty,dock?10.8d:14d);
        RamLabel.Text=dock?"RAM":"Memory";
        CpuTrack.Margin=dock?new Thickness(0,4,0,8):new Thickness(0,7,0,12);
        RamTrack.Margin=dock?new Thickness(0,4,0,3):new Thickness(0,7,0,7);
        CpuTrack.Height=RamTrack.Height=dock?4:5;
        foreach(var button in nav){
            var items=(StackPanel)button.Content;
            var glyph=(FrameworkElement)items.Children[0];
            var label=(TextBlock)items.Children[1];
            button.HorizontalContentAlignment=dock?HorizontalAlignment.Center:HorizontalAlignment.Left;
            button.Padding=dock?new Thickness(0):new Thickness(14,0,14,0);
            button.Height=dock?42:38;
            button.Margin=new Thickness(0,(int)button.Tag==8?(dock?8:12):0,0,dock?2:4);
            items.Orientation=Orientation.Horizontal;
            glyph.Width=glyph.Height=dock?20:17;
            glyph.HorizontalAlignment=HorizontalAlignment.Center;
            glyph.Margin=dock?new Thickness(0):new Thickness(0,0,9,0);
            label.Visibility=dock?Visibility.Collapsed:Visibility.Visible;
            button.ToolTip=dock?AutomationProperties.GetName(button):null;
            button.RenderTransform=Transform.Identity;
        }
        UsagePanel.RenderTransform=Transform.Identity;
        UpdateNavigation(false);
        if(origins==null)return;

        // Move the same controls into their new positions without rebuilding the current page.
        SidebarSlot.UpdateLayout();
        PositionIndicator(false);
        foreach(var (item,origin) in origins){
            var end=Anchor(item);
            var slide=new TranslateTransform();
            item.RenderTransform=slide;
            slide.BeginAnimation(TranslateTransform.XProperty,Tween(origin.X-end.X,0,235));
            slide.BeginAnimation(TranslateTransform.YProperty,Tween(origin.Y-end.Y,0,235));
        }
        Rail.BeginAnimation(OpacityProperty,Tween(.65,1,180));
        SidebarSlot.BeginAnimation(WidthProperty,Tween(start,SidebarSlot.Width,235));
    }

    int NavigationPage=>page switch{4=>0,3 or 14=>8,9=>1,10 or 11 or 12 or 17=>2,15 or 16=>5,_=>page};

    void PositionIndicator(bool animate){
        if(!db.FloatingSidebar || Nav.ActualHeight<=0)return;
        var target=nav.FirstOrDefault(b=>(int)b.Tag==NavigationPage);
        if(target==null)return;
        // Use the arranged positions so fractional Windows scaling does not accumulate rounding errors.
        double end=LayoutInformation.GetLayoutSlot(target).Top+target.Margin.Top;
        double start=IndicatorOffset.Y;
        IndicatorOffset.BeginAnimation(TranslateTransform.YProperty,null);
        IndicatorOffset.Y=end;
        if(!animate || Math.Abs(start-end)<1)return;
        IndicatorOffset.BeginAnimation(TranslateTransform.YProperty,Tween(start,end,180));
        NavIndicator.BeginAnimation(OpacityProperty,Tween(.48,1,180));
    }

    void UpdateNavigation(bool animate){
        bool dock=db.FloatingSidebar;
        PositionIndicator(animate);
        foreach(var button in nav){
            bool active=(int)button.Tag==NavigationPage;
            bool changed=active!=(AutomationProperties.GetItemStatus(button)=="Selected");
            AutomationProperties.SetItemStatus(button,active?"Selected":"");
            Brush fill=active && !dock?Palette.Get("Selected"):Brushes.Transparent;
            Brush ink=active?Palette.Get(dock?"OnBrand":"Brand"):Palette.Get("Muted");
            bool transition=animate && changed;
            Brush Blend(Brush current,Brush target){
                if(!transition || current is not SolidColorBrush a || target is not SolidColorBrush b)return target;
                var brush=new SolidColorBrush(b.Color);
                var from=a.Color;var to=b.Color;
                if(from.A==0)from=Color.FromArgb(0,to.R,to.G,to.B);
                if(to.A==0)to=Color.FromArgb(0,from.R,from.G,from.B);
                brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from,to,TimeSpan.FromMilliseconds(155)){
                    EasingFunction=SidebarEase,FillBehavior=FillBehavior.Stop});
                return brush;
            }
            button.Background=Blend(button.Background,fill);
            button.Foreground=Blend(button.Foreground,ink);
        }
    }
}
