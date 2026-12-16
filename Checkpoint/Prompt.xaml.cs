using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Checkpoint;

public partial class Prompt : Window
{
    public string Value=>Entry.Text.Trim();
    public string Symbol {get;private set;}="gamepad-2";
    public bool ReplaceSelection=>Replace.IsChecked==true;
    public Prompt WithSwitch(SwitchPlan plan){
        PlanScroll.Visibility=Visibility.Visible;
        var duplicate=plan.Open.Concat(plan.Close).Concat(plan.Leave).GroupBy(t=>t.Name)
            .Where(g=>g.Select(t=>t.Key).Distinct().Count()>1).Select(g=>g.Key).ToHashSet();
        void Section(string title,string icon,string ink,List<Target> items){
            if(items.Count==0)return;
            var content=new DockPanel();
            content.Children.Add(Symbols.Tile(icon,ink,33));
            var text=new StackPanel{Margin=new Thickness(12,0,0,0)};
            text.Children.Add(new TextBlock{Text=title+"   ·   "+items.Count,Foreground=Symbols.Tint(ink),FontWeight=FontWeights.Bold});
            var summary=string.Join(", ",items.Select(t=>duplicate.Contains(t.Name)?t.Name+" ("+(t.Folder??t.Path)+")":t.Name));
            text.Children.Add(new TextBlock{Text=summary,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0),FontSize=13});
            content.Children.Add(text);
            PlanRows.Children.Add(new Border{Background=Symbols.Tint("#14151E"),CornerRadius=new CornerRadius(10),Child=content,
                Padding=new Thickness(12,9,12,9),Margin=new Thickness(0,0,4,5)});
        }
        Section("Open or restore","arrow-right","#C2AAFF",plan.Open);
        Section("Keep open","check","#80E4BF",plan.Leave);
        Section("Save before closing","archive","#FFAC7B",plan.Close);
        return this;
    }
    public Prompt WithOption(string label,bool isChecked)
    {
        Replace.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap};
        Replace.IsChecked=isChecked;
        Replace.Visibility=Visibility.Visible;
        return this;
    }
    public Func<string,string?>? Validate {get;set;}
    public Prompt(string title,string description,string action,string icon="circle-alert",bool danger=false,bool notice=false)
    {
        InitializeComponent();
        Palette.Install(this);
        Title=Headline.Text=title; Description.Text=description;
        var color=danger?"#FF777E":icon is "rotate-ccw" or "circle-check"?"#78E2BC":icon is "pencil" or "layers"?"#B9A5FF":"#FF9968";
        var tile=Symbols.Tile(icon,color,50);
        tile.HorizontalAlignment=HorizontalAlignment.Left;
        TopBar.Children.Add(tile);
        Dismiss.Content=Symbols.Draw("x",18);
        Dismiss.Click+=(_,_)=>DialogResult=false;
        if(notice)Cancel.Visibility=Visibility.Collapsed;
        var content=new StackPanel{Orientation=Orientation.Horizontal};
        if(!notice){
            var image=Symbols.Draw(icon,17);
            image.Margin=new Thickness(0,0,8,0);
            content.Children.Add(image);
        }
        content.Children.Add(new TextBlock{Text=action,VerticalAlignment=VerticalAlignment.Center});
        Submit.Content=content;
        Submit.BorderBrush=Submit.Background=Symbols.Tint(color);
        Submit.Foreground=Palette.Luma(Symbols.Tint(color).Color)>.27?Palette.Brush(Palette.Hex("#0B1422")):Brushes.White;
        AutomationProperties.SetName(Submit,action);
        Submit.Click+=(_,_)=>{if(CheckInput())DialogResult=true;};
        Entry.TextChanged+=(_,_)=>CheckInput();
        Entry.GotKeyboardFocus+=(_,_)=>FieldBox.BorderBrush=Symbols.Tint(color);
        Entry.LostKeyboardFocus+=(_,_)=>FieldBox.BorderBrush=Symbols.Tint("#565969");
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;DialogResult=false;}};
        Loaded+=(_,_)=>{
            if(Palette.Motion)Motion.Enter(PopupBody,8,175);
            if(Fields.Visibility==Visibility.Visible){Entry.Focus();Entry.SelectAll();}
            else if(notice)Submit.Focus();
            else Cancel.Focus();
        };
    }
    bool allowBlank;
    public Prompt OptionalText(string label,string initial){
        allowBlank=true;Entry.MaxLength=240;Entry.TextWrapping=TextWrapping.Wrap;Entry.MinHeight=64;
        return WithInput(label,initial);
    }
    bool CheckInput()
    {
        if(Fields.Visibility!=Visibility.Visible)return true;
        var message=Value.Length==0 && !allowBlank?"Enter a name to continue.":Validate?.Invoke(Value);
        Error.Text=message??"";
        Error.Visibility=message==null?Visibility.Collapsed:Visibility.Visible;
        return Submit.IsEnabled=message==null;
    }
    public Prompt WithInput(string label,string initial,Func<string,string?>? validate=null)
    {
        Validate=validate;
        FieldTitle.Text=label;
        AutomationProperties.SetName(Entry,label);
        Fields.Visibility=Visibility.Visible;
        Entry.Text=initial;
        Submit.IsDefault=true;
        CheckInput();
        return this;
    }
    public Prompt WithSubject(string name,string detail,string icon,string color)
    {
        Subject.Visibility=Visibility.Visible;
        SubjectRow.Children.Add(Symbols.Tile(icon,color,38));
        var text=new StackPanel{Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(new TextBlock{Text=name,TextWrapping=TextWrapping.Wrap,FontSize=15,FontWeight=FontWeights.Bold});
        text.Children.Add(new TextBlock{Text=detail,FontSize=13,Foreground=Symbols.Tint("#A9ABBF"),
            TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=detail,Margin=new Thickness(0,3,0,0)});
        SubjectRow.Children.Add(text);
        return this;
    }
    public Prompt WithIcons(string initial,int? replaceCount)
    {
        Chooser.Visibility=Visibility.Visible;
        if(replaceCount is int count){
            Replace.Content=$"Replace selection with {count} checked item{(count==1?"":"s")}";
            Replace.Visibility=Visibility.Visible;
        }
        void Select(string current)
        {
            Symbol=current;
            foreach(Button option in Options.Children){
                bool active=(string)option.Tag==current;
                string color=Symbols.ColorOf((string)option.Tag);
                option.Background=Symbols.Tint(color,active?(byte)36:(byte)12);
                option.BorderBrush=active?Symbols.Tint(color):Symbols.Tint("#353643");
                AutomationProperties.SetItemStatus(option,active?"Selected":"");
            }
        }
        foreach(var (icon,label,color) in Symbols.Choices){
            var button=new Button{Content=Symbols.Draw(icon,20,color),Height=42,Padding=new Thickness(0),Tag=icon,
                ToolTip=label,Margin=new Thickness(4,0,4,0)};
            AutomationProperties.SetName(button,label);
            button.Click+=(_,_)=>Select(icon);
            Options.Children.Add(button);
        }
        Select(initial);
        return this;
    }
}

public partial class MainWindow
{
    bool Ask(Prompt prompt)
    {
        prompt.Owner=this;
        Shade.Visibility=Visibility.Visible;
        try{return prompt.ShowDialog()==true;}
        finally{Shade.Visibility=Visibility.Collapsed;}
    }
    void Alert(string message)=>Ask(new Prompt("Plyfinch",message,"Got it",notice:true));
}
