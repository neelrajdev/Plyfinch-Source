using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Checkpoint;

public partial class MainWindow
{
    readonly DispatcherTimer rulesTimer=new(DispatcherPriority.Background);
    readonly Dictionary<Guid,int> lastSignals=[];
    readonly Dictionary<Guid,DateTime> lastSchedules=[];
    readonly Dictionary<Guid,(DateTime When,Guid? Snapshot)> suggestions=[];
    DateTime previousScan;
    bool checkingRules,openingRules,editingRule;

    [DllImport("user32")]static extern bool FlashWindow(nint hwnd,bool invert);

    void StartRules()
    {
        previousScan=DateTime.Now;
        openingRules=db.Pending==null;
        rulesTimer.Tick+=CheckRules;
        Activated+=(_,_)=>{
            if(suggestions.Count>0)Dispatcher.InvokeAsync(()=>CheckRules(null,EventArgs.Empty),DispatcherPriority.Background);
        };
        Closed+=(_,_)=>rulesTimer.Stop();
        ArmRules();
    }

    void ArmRules()
    {
        if(db.Rules.Any(r=>r.Enabled)){
            rulesTimer.Interval=TimeSpan.FromSeconds(1);
            rulesTimer.Start();
        }else{
            rulesTimer.Stop();
            openingRules=false;
        }
    }

    bool RulesBlocked=>!IsLoaded || busy || db.Pending!=null || !IsEnabled ||
        Shade.Visibility==Visibility.Visible || (editingRule && page==6) || OwnedWindows.Count>0;

    async void CheckRules(object? sender,EventArgs args)
    {
        if(checkingRules || !IsLoaded)return;
        if(db.Pending!=null){
            openingRules=false;
            lastSignals.Clear();
            suggestions.Clear();
            previousScan=DateTime.Now;
            return;
        }
        if(RulesBlocked)return;
        checkingRules=true;
        try{
            // Check once per interval, no watcher or resident background process.
            var enabled=db.Rules.Where(r=>r.Enabled).ToArray();
            rulesTimer.Interval=TimeSpan.FromSeconds(8);
            if(enabled.Length==0){ArmRules();return;}
            var values=await Task.Run(()=>RuleSensors.Read(enabled));
            if(RulesBlocked)return;
            var now=DateTime.Now;
            bool capture=false;
            foreach(var rule in enabled){
                if(!db.Rules.Contains(rule))continue;
                int? prev=lastSignals.TryGetValue(rule.Id,out int value)?value:null;
                int? current=values.TryGetValue(rule.Id,out var sample)?sample:null;
                if(current.HasValue)lastSignals[rule.Id]=current.Value;
                else lastSignals.Remove(rule.Id);
                bool due=rule.Trigger==RuleTrigger.Startup?openingRules:rule.Matches(previousScan,now,prev,current);
                if(!due)continue;
                if(rule.Trigger is RuleTrigger.Daily or RuleTrigger.Weekdays or RuleTrigger.Meeting){
                    if(lastSchedules.GetValueOrDefault(rule.Id)==now.Date)continue;
                    lastSchedules[rule.Id]=now.Date;
                }
                if(rule.SavesSnapshot)capture=true;
                else if(rule.Previous?db.UndoSwitch!=null:db.Profiles.ContainsKey(rule.Workspace)){
                    suggestions[rule.Id]=(now,rule.Previous?db.UndoSwitch:null);
                    if(!IsActive)FlashWindow(new WindowInteropHelper(this).Handle,true);
                }
            }
            previousScan=now;
            openingRules=false;
            if(capture)await AutoCapture();
            if(RulesBlocked || !IsActive || WindowState==WindowState.Minimized)return;
            foreach(var (id,pending) in suggestions.ToArray()){
                suggestions.Remove(id);
                var rule=db.Rules.FirstOrDefault(r=>r.Id==id && r.Enabled);
                if(rule==null || DateTime.Now-pending.When>TimeSpan.FromMinutes(15))continue;
                if(rule.Previous){
                    if(pending.Snapshot!=db.UndoSwitch || db.Sessions.FirstOrDefault(s=>s.Id==pending.Snapshot) is not {} prior)continue;
                    ConfirmRestore(prior);
                    break;
                }
                if(!db.Profiles.ContainsKey(rule.Workspace))continue;
                if(Ask(new Prompt("Switch workspace?",rule.Description()+". Review the workspace before switching or cancel to stay here.",
                    "Review switch","layers").WithSubject(rule.Workspace,"Suggested by an automation","sparkles","#B9A5FF"))){
                    suggestions.Clear();
                    SwitchWorkspace(rule.Workspace);
                }
                break;
            }
        }catch(Exception ex){
            if(IsLoaded && IsActive && !RulesBlocked)Alert("The automation could not run.\n"+ex.Message);
        }finally{checkingRules=false;}
    }

    void ChangeRule(AutomationRule rule,bool remove=false)
    {
        if(!EditLibrary(next=>{
            int index=next.Rules.FindIndex(r=>r.Id==rule.Id);
            if(remove)next.Rules.RemoveAll(r=>r.Id==rule.Id);
            else if(index<0)next.Rules.Add(rule);
            else next.Rules[index]=rule;
        }))return;
        lastSignals.Remove(rule.Id);
        lastSchedules.Remove(rule.Id);
        suggestions.Remove(rule.Id);
        openingRules=false;
        previousScan=DateTime.Now;
        ArmRules();
        Render(6);
    }

    void Automations()
    {
        editingRule=false;
        Add(Tools,ButtonFor("How rules work","circle-help",()=>OpenGuide(3)));
        Add(Tools,ButtonFor("New rule","plus",()=>RuleEditor(null),true));
        Paragraph("Your rules","Rules run while Plyfinch is open and pause during gaming. A switch always asks first. A scheduled snapshot saves locally and leaves everything open.");
        if(db.Rules.Count==0){
            Card("Finish the workday","Save the current workspace on weekdays at 6 PM.",
                ButtonFor("Set up","arrow-right",()=>RuleEditor(null,RuleTrigger.Weekdays)));
            Card("Prepare for a meeting","Get a reminder five minutes before a chosen time.",
                ButtonFor("Set up","arrow-right",()=>RuleEditor(null,RuleTrigger.Meeting)));
            Card("Open a game","Suggest a workspace when an app starts.",
                ButtonFor("Set up","arrow-right",()=>RuleEditor(null,RuleTrigger.AppStarted)));
            Card("Return to work","Offer the pre-switch snapshot when a game exits.",
                ButtonFor("Set up","arrow-right",()=>RuleEditor(null,RuleTrigger.AppExited)));
            return;
        }
        foreach(var rule in db.Rules){
            var toggle=ButtonFor(rule.Enabled?"On":"Off","",()=>ChangeRule(rule with {Enabled=!rule.Enabled}));
            toggle.Foreground=Paint(rule.Enabled?"#80E4BF":Muted);
            toggle.MinWidth=56;
            toggle.ToolTip=rule.Enabled?"Pause rule":"Enable rule";
            var edit=SmallAction("Edit rule","pencil",()=>RuleEditor(rule));
            var remove=SmallAction("Delete rule","trash-2",()=>{
                if(Ask(new Prompt("Delete rule?",rule.Description()+". Your saved workspaces and history will stay available.","Delete rule","trash-2",danger:true)))
                    ChangeRule(rule,true);
            },true);
            var prefix=rule.Trigger==RuleTrigger.Meeting && rule.MeetingAt.AddMinutes(-5)<DateTime.Now?"Past reminder   ·   ":"";
            var action=rule.Previous?"Offer the pre-switch snapshot":rule.Workspace==""?"Save a snapshot":"Suggest “"+rule.Workspace+"”";
            Card(rule.Description(),prefix+action,toggle,edit,remove);
        }
    }

    void RuleEditor(AutomationRule? existing,RuleTrigger template=RuleTrigger.Daily)
    {
        editingRule=true;
        Tools.Children.Clear();
        Rows.Children.Clear();
        Heading.Text=existing==null?"New rule":"Edit rule";
        Add(Tools,ButtonFor("Cancel","",()=>Render(6)));
        var draft=existing??new AutomationRule{
            Trigger=template,
            Minute=template==RuleTrigger.Weekdays?18*60:9*60,
            MeetingAt=DateTime.Now.AddHours(1),
            Workspace=template==RuleTrigger.Weekdays?"":db.Current,
            Previous=template==RuleTrigger.AppExited
        };
        var clock=new TextBox{Text=$"{draft.Minute/60:00}:{draft.Minute%60:00}",MaxLength=5,Width=104};
        var date=new TextBox{Text=draft.MeetingAt==default?DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm"):draft.MeetingAt.ToString("yyyy-MM-dd HH:mm"),MaxLength=16,Width=184};
        AutomationProperties.SetName(clock,"Local time");
        AutomationProperties.SetName(date,"Meeting date and time");
        var trigger=draft.Trigger;
        string destination=draft.Previous?"previous":draft.Workspace==""?"save":"workspace/"+draft.Workspace;
        string executable=draft.Executable;
        var settings=new StackPanel{Margin=new Thickness(0,10,0,13)};
        var error=Label("",13,"#FF9299");
        error.TextWrapping=TextWrapping.Wrap;
        void SaveRule(){
            if(trigger is RuleTrigger.Daily or RuleTrigger.Weekdays){
                if(!TimeOnly.TryParseExact(clock.Text.Trim(),"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var time)){
                    error.Text="Enter a time in 24-hour format, such as 09:30.";clock.Focus();return;
                }
                draft=draft with {Minute=time.Hour*60+time.Minute};
            }
            if(trigger==RuleTrigger.Meeting){
                if(!DateTime.TryParseExact(date.Text.Trim(),"yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var meeting)
                    || meeting<=DateTime.Now.AddMinutes(5)){
                    error.Text="Enter a local meeting time more than five minutes from now.";date.Focus();return;
                }
                draft=draft with {MeetingAt=meeting};
            }
            if(trigger is RuleTrigger.AppStarted or RuleTrigger.AppExited){
                if(!File.Exists(executable) || !executable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
                    error.Text="Choose the installed app or game executable to watch.";return;
                }
            }
            else executable="";
            const string prefix="workspace/";
            var workspace=destination.StartsWith(prefix,StringComparison.Ordinal)?destination[prefix.Length..]:"";
            if(workspace!="" && !db.Profiles.ContainsKey(workspace)){error.Text="Choose an existing workspace.";return;}
            ChangeRule(draft with {Trigger=trigger,Executable=executable,Workspace=workspace,Previous=destination=="previous"});
        }
        void Details(){
            settings.Children.Clear();
            error.Text="";
            void Field(FrameworkElement input,string hint){
                var row=new DockPanel();
                row.Children.Add(input);
                var label=Label(hint,13,Muted);
                label.Margin=new Thickness(14,0,0,0);
                label.TextWrapping=TextWrapping.Wrap;
                row.Children.Add(label);
                settings.Children.Add(row);
            }
            switch(trigger){
                case RuleTrigger.Daily:
                case RuleTrigger.Weekdays:
                    Field(clock,"Local time in 24-hour format (HH:mm).");break;
                case RuleTrigger.Meeting:
                    Field(date,"Local meeting time (YYYY-MM-DD HH:mm). Runs once, five minutes early.");break;
                case RuleTrigger.AppStarted:
                case RuleTrigger.AppExited:
                    Field(ButtonFor("Choose app","folder-open",()=>{
                        var picker=new OpenFileDialog{Title="Select the app to watch",Filter="Windows apps (*.exe)|*.exe",CheckFileExists=true};
                        if(picker.ShowDialog(this)==true){executable=picker.FileName;Details();}
                    }),executable==""?"Choose the executable to watch. This will not run it.":executable);break;
                default:
                    settings.Children.Add(Label((draft with {Trigger=trigger}).Description(),13,Muted));break;
            }
        }

        void Choices(string title,IEnumerable<(string caption,string value)> choices,string selectedValue,Action<string> change){
            var header=Label(title,16,Light,true);
            header.Margin=new Thickness(0,6,0,12);
            Rows.Children.Add(header);
            var panel=new WrapPanel();
            void Highlight(string selectedChoice){
                foreach(Button button in panel.Children){
                    bool chosen=(string)button.Tag==selectedChoice;
                    button.Background=Paint(chosen?"#3C2B2B":"#22232C");
                    button.Foreground=Paint(chosen?Accent:Light);
                    button.BorderBrush=Paint(chosen?"#B86C4A":"#30313E");
                    AutomationProperties.SetItemStatus(button,chosen?"Selected":"");
                }
            }
            foreach(var (caption,value) in choices){
                var button=ButtonFor(caption,"",()=>{change(value);Highlight(value);});
                button.Tag=value;button.ToolTip=caption;
                button.Padding=new Thickness(13,8,13,8);
                button.Margin=new Thickness(0,0,7,8);
                button.MaxWidth=340;
                panel.Children.Add(button);
            }
            Highlight(selectedValue);
            Rows.Children.Add(panel);
        }
        Choices("When",new (string,RuleTrigger)[]{
            ("Daily",RuleTrigger.Daily),("Weekdays",RuleTrigger.Weekdays),("Meeting",RuleTrigger.Meeting),
            ("App starts",RuleTrigger.AppStarted),("App exits",RuleTrigger.AppExited),
            ("Low battery",RuleTrigger.LowBattery),("Power connected",RuleTrigger.PluggedIn),
            ("On battery",RuleTrigger.Unplugged),("Display added",RuleTrigger.DisplayAdded),
            ("Display removed",RuleTrigger.DisplayRemoved),("Plyfinch opens",RuleTrigger.Startup)
        }.Select(t=>(t.Item1,t.Item2.ToString())),trigger.ToString(),value=>{trigger=Enum.Parse<RuleTrigger>(value);Details();});
        Rows.Children.Add(settings);
        Details();
        Choices("Then",db.Profiles.Keys.Select(name=>("Suggest "+name,"workspace/"+name))
            .Prepend(("Offer previous desktop","previous")).Prepend(("Save snapshot","save")),destination,value=>{destination=value;error.Text="";});
        var help=Label("Previous desktop uses the snapshot saved before the last workspace switch. Suggestions wait for Plyfinch to regain focus and expire after 15 minutes.",13,Muted);
        help.TextWrapping=TextWrapping.Wrap;help.Margin=new Thickness(0,8,0,10);
        Rows.Children.Add(help);
        Rows.Children.Add(error);
        var save=ButtonFor("Save rule","check",SaveRule,true);
        save.Margin=new Thickness(0,12,0,0);
        save.HorizontalAlignment=HorizontalAlignment.Left;
        Rows.Children.Add(save);
        Scroller.ScrollToTop();

    }
}
