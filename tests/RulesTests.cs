using Checkpoint;
using System.Text.Json;

public static class RulesTests
{
    static void Check(bool condition,string name)
    {
        if(!condition)throw new Exception("Automation failed: "+name);
    }

    public static void Run()
    {
        var monday=new DateTime(2026,12,14,9,0,0,DateTimeKind.Local);
        var earlier=monday.AddSeconds(-6);
        var later=monday.AddSeconds(2);
        var day=new AutomationRule{Trigger=RuleTrigger.Daily,Minute=540,Workspace="Development"};
        Check(day.Matches(earlier,later),"daily trigger");
        Check(!day.Matches(later,later.AddSeconds(8)),"no repeat");
        Check(!day.Matches(earlier,later.AddHours(2)),"stale trigger");
        Check(!(day with {Enabled=false}).Matches(earlier,later),"paused rules");
        var weekdays=day with {Trigger=RuleTrigger.Weekdays};
        Check(weekdays.Matches(earlier,later) && !weekdays.Matches(earlier.AddDays(-1),later.AddDays(-1)),"weekdays");
        var meeting=day with {Trigger=RuleTrigger.Meeting,MeetingAt=monday.AddMinutes(5)};
        Check(meeting.Matches(earlier,later) && !meeting.Matches(earlier.AddDays(1),later.AddDays(1)),"one-time meeting");
        foreach(var trigger in new[]{RuleTrigger.AppStarted,RuleTrigger.LowBattery,RuleTrigger.PluggedIn,RuleTrigger.DisplayAdded}){
            var r=day with {Trigger=trigger};
            Check(!r.Matches(earlier,later,null,1) && !r.Matches(earlier,later,1,1),"ignore initial and repeated readings");
            Check(r.Matches(earlier,later,0,1) && !r.Matches(earlier,later,1,0),"rising edge");
        }
        foreach(var trigger in new[]{RuleTrigger.AppExited,RuleTrigger.Unplugged,RuleTrigger.DisplayRemoved}){
            var r=day with {Trigger=trigger};
            Check(!r.Matches(earlier,later,1,null) && !r.Matches(earlier,later,null,0),"unknown status");
            Check(r.Matches(earlier,later,1,0) && !r.Matches(earlier,later,0,1),"falling edge");
        }
        Check((day with {Trigger=RuleTrigger.DisplayRemoved}).Matches(earlier,later,3,2),"multiple displays");
        Check(JsonSerializer.Deserialize<AutomationRule>(JsonSerializer.Serialize(meeting))==meeting,"rule round trip");
        var save=day with {Workspace=""};
        var previous=save with {Trigger=RuleTrigger.AppExited,Previous=true};
        Check(save.SavesSnapshot && !day.SavesSnapshot && !previous.SavesSnapshot,"switch and return actions never trigger a capture");
        var reloaded=JsonSerializer.Deserialize<AutomationRule>(JsonSerializer.Serialize(previous))!;
        Check(reloaded.Previous && !reloaded.SavesSnapshot && reloaded.Matches(earlier,later,1,0),"previous desktop on app exit");
        Console.WriteLine("PASS opt-in schedules, meeting reminders, paused rules, app, power and display changes");
    }
}
