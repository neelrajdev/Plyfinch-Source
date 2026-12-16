using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Checkpoint;

public enum RuleTrigger
{
    Daily, Weekdays, Meeting, AppStarted, AppExited, LowBattery,
    PluggedIn, Unplugged, DisplayAdded, DisplayRemoved, Startup
}

public record AutomationRule
{
    public Guid Id {get;init;}=Guid.NewGuid();
    public RuleTrigger Trigger {get;init;}
    public bool Enabled {get;init;}=true;
    // An empty destination captures the current selection unless Previous is set.
    public string Workspace {get;init;}="";
    public bool Previous {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] public bool SavesSnapshot=>!Previous && Workspace.Length==0;
    public int Minute {get;init;}=540;
    public DateTime MeetingAt {get;init;}
    public string Executable {get;init;}="";

    public bool Matches(DateTime after,DateTime now,int? before=null,int? current=null)
    {
        if(!Enabled)return false;
        if(Trigger is RuleTrigger.Daily or RuleTrigger.Weekdays or RuleTrigger.Meeting){
            if(Trigger==RuleTrigger.Weekdays && now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)return false;
            if(Trigger==RuleTrigger.Meeting && MeetingAt==default)return false;
            var due=Trigger==RuleTrigger.Meeting?MeetingAt.AddMinutes(-5):now.Date.AddMinutes(Minute);
            // Brief pauses may cross a scheduled time. Avoid stale reminders after sleep.
            return due>after && now>=due && now-due<TimeSpan.FromMinutes(3);
        }
        if(before==null || current==null)return false;
        return Trigger switch{
            RuleTrigger.DisplayAdded=>current>before,
            RuleTrigger.DisplayRemoved=>current<before,
            RuleTrigger.AppStarted or RuleTrigger.PluggedIn or RuleTrigger.LowBattery=>before==0 && current==1,
            RuleTrigger.AppExited or RuleTrigger.Unplugged=>before==1 && current==0,
            _=>false
        };
    }

    internal string Description()=>Trigger switch{
        RuleTrigger.Daily=>"Every day at "+TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Minute)).ToString("t"),
        RuleTrigger.Weekdays=>"Weekdays at "+TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Minute)).ToString("t"),
        RuleTrigger.Meeting=>"5 minutes before "+MeetingAt.ToString("dd MMM yyyy, h:mm tt"),
        RuleTrigger.AppStarted=>"When "+Path.GetFileName(Executable)+" starts",
        RuleTrigger.AppExited=>"When "+Path.GetFileName(Executable)+" exits",
        RuleTrigger.LowBattery=>"Battery reaches 20% while unplugged",
        RuleTrigger.PluggedIn=>"When power connects",
        RuleTrigger.Unplugged=>"When power disconnects",
        RuleTrigger.DisplayAdded=>"When a display connects",
        RuleTrigger.DisplayRemoved=>"When a display disconnects",
        RuleTrigger.Startup=>"When Plyfinch opens",
        _=>"Unknown trigger"
    };
}

static class RuleSensors
{
    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus
    {
        public byte AC,Flags,Percent,Saver;
        public uint Remaining,Full;
    }
    [DllImport("kernel32")]static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("user32")]static extern int GetSystemMetrics(int metric);

    static int? Running(string executable)
    {
        bool failed=false,found=false;
        try{
            using var self=Process.GetCurrentProcess();
            foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(executable)))
            using(p){
                try{
                    if(p.SessionId!=self.SessionId)continue;
                    var path=p.MainModule?.FileName;
                    if(string.IsNullOrEmpty(path))failed=true;
                    else if(string.Equals(path,executable,StringComparison.OrdinalIgnoreCase))found=true;
                }catch{failed=true;} // A protected process must not be mistaken for an exit.
            }
        }catch{failed=true;}
        return found?1:failed?null:0;
    }

    public static Dictionary<Guid,int?> Read(AutomationRule[] rules)
    {
        var values=new Dictionary<Guid,int?>();
        var processes=new Dictionary<string,int?>(StringComparer.OrdinalIgnoreCase);
        PowerStatus power=default;
        bool known=rules.Any(r=>r.Trigger is RuleTrigger.LowBattery or RuleTrigger.PluggedIn or RuleTrigger.Unplugged)
            && GetSystemPowerStatus(out power) && power.AC<=1;
        foreach(var r in rules){
            switch(r.Trigger){
                case RuleTrigger.DisplayAdded:
                case RuleTrigger.DisplayRemoved:
                    int screens=GetSystemMetrics(80); // SM_CMONITORS
                    values[r.Id]=screens>0?screens:null;
                    break;
                case RuleTrigger.AppStarted:
                case RuleTrigger.AppExited:
                    if(!processes.TryGetValue(r.Executable,out var value))processes[r.Executable]=value=Running(r.Executable);
                    values[r.Id]=value;
                    break;
                case RuleTrigger.PluggedIn:
                case RuleTrigger.Unplugged:
                    values[r.Id]=known?power.AC:null;
                    break;
                case RuleTrigger.LowBattery:
                    values[r.Id]=known && power.Percent<=100 && (power.Flags&128)==0
                        ?(power.AC==0 && power.Percent<=20?1:0):null;
                    break;
            }
        }
        return values;
    }
}
