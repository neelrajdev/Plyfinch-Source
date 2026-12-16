using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Checkpoint;

public partial class MainWindow
{
    List<AppChoice> AppOptions(){
        var pinned=db.Extras.Values.SelectMany(list=>list).Where(t=>t.LaunchKind is "App" or "Package" or "Editor");
        var saved=db.Profiles.SelectMany(pair=>{
            var labels=db.ProfileLabels.GetValueOrDefault(pair.Key);
            return pair.Value.Select((key,i)=>(key,label:labels!=null && labels.Length>i?labels[i]:null));
        }).Where(a=>a.label?.Kind is "App" or "Background")
          .Select(a=>new AppChoice(a.label!.Name,a.key,a.label.AppId));
        return db.ManualApps.Concat(db.Catalog).Concat(pinned.Concat(apps.Where(t=>t.Folder==null && !t.Browser))
            .Select(t=>new AppChoice(t.Name,t.Path,t.AppId))).Concat(saved)
            .DistinctBy(a=>a.Identity,StringComparer.OrdinalIgnoreCase).OrderBy(a=>a.Name).ToList();
    }

    void AppPicker(string name){
        var choices=AppOptions();
        var panel=new StackPanel();
        var bar=new DockPanel();
        var browse=ButtonFor("Browse for app","plus",()=>PickLaunchItem(name,"App","application"));
        browse.Margin=new Thickness(10,0,0,0);DockPanel.SetDock(browse,Dock.Right);bar.Children.Add(browse);
        AppChoice? choice=null;
        var picker=ButtonFor("","",()=>{});
        AutomationProperties.SetName(picker,"Choose an app");
        picker.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var line=new DockPanel();
        var arrow=Symbols.Draw("chevron-down",17,Muted);
        DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
        var logo=new Border{Child=Symbols.Draw("monitor",18,Accent)};
        line.Children.Add(logo);
        var chosen=Label("Choose an app",14,Light,true);
        chosen.Margin=new Thickness(10,0,8,0);line.Children.Add(chosen);
        picker.Content=line;
        bar.Children.Add(picker);
        panel.Children.Add(bar);

        var dropdown=new StackPanel{Visibility=Visibility.Collapsed,Margin=new Thickness(0,10,0,0)};
        var searchField=new TextBox{Padding=new Thickness(9,7,9,7),FontSize=14};
        AutomationProperties.SetName(searchField,"Search available apps");
        var results=new StackPanel();
        var searchRow=new DockPanel();
        searchRow.Children.Add(Label("Search",13,Muted,true));searchField.Margin=new Thickness(14,0,0,0);
        searchRow.Children.Add(searchField);
        dropdown.Children.Add(searchRow);
        var scroll=new ScrollViewer{Content=results,MaxHeight=183,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,6,0,0)};
        dropdown.Children.Add(scroll);
        panel.Children.Add(dropdown);
        var actions=new DockPanel{Margin=new Thickness(0,10,0,0),Visibility=Visibility.Collapsed};
        var add=ButtonFor("Add app","plus",()=>{
            if(choice?.Check=="Check path" && !Ask(new Prompt("Use this location?","Windows has a different registered path for this app. Only add it if you recognize the file.\n\n"+choice.Path,"Use this file","triangle-alert")))return;
            try{SaveItem(name,Desktop.AppItem(choice!));}
            catch(ArgumentException e){Alert(e.Message);}
        },true);
        DockPanel.SetDock(add,Dock.Right);actions.Children.Add(add);
        var folder=ButtonFor("Open with folder","folder-open",()=>ChooseProject(name,choice!));
        folder.Margin=new Thickness(0,0,10,0);DockPanel.SetDock(folder,Dock.Right);actions.Children.Add(folder);
        var path=Label("",12.5,Muted);path.Margin=new Thickness(0,0,10,0);actions.Children.Add(path);
        panel.Children.Add(actions);
        void RefreshResults(){
            scroll.ScrollToTop();results.Children.Clear();
            string query=searchField.Text.Trim();
            var filtered=choices.Where(a=>a.Name.Contains(query,StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileNameWithoutExtension(a.Path).Contains(query,StringComparison.OrdinalIgnoreCase)).Take(41).ToList();
            foreach(var app in filtered.Take(40)){
                var row=ButtonFor("","",()=>{
                    choice=app;logo.Child=PickerLogo(app);chosen.Text=app.Name;path.Text=app.Path;path.ToolTip=app.Path;
                    folder.Visibility=Desktop.SupportsProject(app)?Visibility.Visible:Visibility.Collapsed;
                    dropdown.Visibility=Visibility.Collapsed;actions.Visibility=Visibility.Visible;
                    picker.Focus();
                },quiet:true);
                AutomationProperties.SetName(row,"Choose "+app.Name);
                var content=new DockPanel();
                content.Children.Add(PickerLogo(app));
                if(app.Check!=null){
                    var status=Label(app.Check,12,app.Check=="Confirmed"?"#8BE1C8":Muted);
                    DockPanel.SetDock(status,Dock.Right);content.Children.Add(status);
                }
                var caption=Label(app.Name,14,Light);caption.Margin=new Thickness(12,0,8,0);
                content.Children.Add(caption);
                row.Padding=new Thickness(10,7,10,7);
                row.Content=content;
                row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                row.ToolTip=app.Path+(app.Check switch{
                    "File only"=>"\nExecutable found. No matching Windows App Paths entry.",
                    "Confirmed"=>"\nMatches a Windows registration.",
                    "Check path"=>"\nAnother installed path is registered for this filename.",
                    "Unchecked"=>"\nWindows could not confirm this location.",
                    _=>""
                });
                results.Children.Add(row);
            }
            if(filtered.Count>40)results.Children.Add(Label("Type to narrow the list.",13,Muted));
            if(filtered.Count==0)results.Children.Add(Label("No matches. Browse for an app or run discovery in Settings.",13,Muted));
        }
        searchField.TextChanged+=(_,_)=>RefreshResults();
        dropdown.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){dropdown.Visibility=Visibility.Collapsed;picker.Focus();e.Handled=true;}
            else if(searchField.IsKeyboardFocused && e.Key==Key.Enter && results.Children[0] is Button row){
                row.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;
            }
        };
        picker.Click+=(_,_)=>{
            if(dropdown.Visibility==Visibility.Visible){dropdown.Visibility=Visibility.Collapsed;return;}
            RefreshResults();dropdown.Visibility=Visibility.Visible;
            if(MotionEnabled)Motion.Enter(dropdown,5,130);
            searchField.Focus();searchField.SelectAll();
        };
        Rows.Children.Add(new Border{Padding=new Thickness(14),CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(1),
            BorderBrush=Palette.Get("Line"),Background=Paint(Panel),Child=panel,Margin=new Thickness(0,0,0,12)});
    }

    void ChooseProject(string name,AppChoice app,Target? previous=null){
        if(app.Check=="Check path" && !Ask(new Prompt("Use this location?","Windows lists another path for this editor. Confirm the executable before choosing a project.\n\n"+app.Path,"Use this file","triangle-alert")))return;
        var dialog=new OpenFolderDialog{Title="Open a folder with "+app.Name};
        if(dialog.ShowDialog(this)!=true)return;
        try{SaveItem(name,Desktop.AppItem(app,dialog.FolderName),previous);}
        catch(ArgumentException e){Alert(e.Message);}
    }
    void SaveItem(string workspace,Target item,Target? previous=null,bool remember=false){
        if(Desktop.LaunchUnavailable(item) is string reason){Alert(reason);return;}
        var extras=(db.Extras.GetValueOrDefault(workspace)??[]).Where(t=>t!=previous).ToList();
        if(extras.Any(t=>t.Key.Equals(item.Key,StringComparison.OrdinalIgnoreCase)) ||
            db.Profiles[workspace].Contains(item.Key,StringComparer.OrdinalIgnoreCase)){
            Alert("This workspace already contains that item.");return;
        }
        if(EditLibrary(next=>{
            next.Extras[workspace]=[..extras,item];
            if(remember && !next.ManualApps.Any(a=>a.Path.Equals(item.Path,StringComparison.OrdinalIgnoreCase)))
                next.ManualApps.Add(new(item.Name,item.Path));
        }))Render(10);
    }
}
