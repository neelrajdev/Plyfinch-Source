using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace Checkpoint;

public record ThemePreset(string Name,string Background,string Accent,int Version=1)
{
    public static readonly ThemePreset[] BuiltIns=[
        new("Harbor","#0D131F","#70DDCB"),new("Iris","#161426","#C1A9FF"),
        new("Ember","#1B1617","#FFAC78"),new("Graphite","#121417","#AFCBFF"),
        new("Porcelain","#F2F5FA","#135CB9"),new("Sage","#EEF5F0","#14654D")];
    public static ThemePreset Import(Stream file){
        if(file.Length>8192)throw new InvalidDataException("Theme files must be 8 KB or smaller.");
        var theme=JsonSerializer.Deserialize<ThemePreset>(file,new JsonSerializerOptions{
            PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=2
        });
        if(theme==null || !theme.Valid())throw new InvalidDataException(
            "Choose a version 1 theme with a short name, a light or dark background and a contrasting accent in #RRGGBB format.");
        return theme;
    }
    public bool Valid(){
        static bool Hex(string? s)=>s!=null && Regex.IsMatch(s,@"\A#[0-9a-fA-F]{6}\z");
        if(Version!=1 || string.IsNullOrWhiteSpace(Name) || Name.Length>26 || Name.Trim()!=Name ||
            !Regex.IsMatch(Name,@"\A[\p{L}\p{N} ._-]+\z") || !Hex(Background) || !Hex(Accent))return false;
        double bg=Palette.Luma(Palette.Hex(Background)),a=Palette.Luma(Palette.Hex(Accent));
        return (bg<=.043 && a>=.42 || bg>=.77 && a<=.115) &&
            (Math.Max(bg,a)+.05)/(Math.Min(bg,a)+.05)>=5;
    }
}

static class Palette
{
    public static Color Hex(string hex)=> (Color)ColorConverter.ConvertFromString(hex);
    public static double Luma(Color color){
        static double F(byte x)=>x<11?x/3294.6:Math.Pow((x/255d+.055)/1.055,2.4);
        return .2126*F(color.R)+.7152*F(color.G)+.0722*F(color.B);
    }
    public static Color Mix(Color a,Color b,double f)=>Color.FromRgb((byte)Math.Round(a.R*(1-f)+b.R*f),
        (byte)Math.Round(a.G*(1-f)+b.G*f),(byte)Math.Round(a.B*(1-f)+b.B*f));
    public static SolidColorBrush Brush(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
    static readonly Dictionary<string,SolidColorBrush> colors=new();
    static readonly Dictionary<string,SolidColorBrush> mapped=new();
    public static ThemePreset Current {get;private set;}=ThemePreset.BuiltIns[0];
    public static bool Day {get;private set;}
    public static bool Motion {get;set;}=true;
    static Palette()=>Set(Current);
    public static void Set(ThemePreset theme){
        Current=theme;
        Color bg=Hex(theme.Background),a=Hex(theme.Accent);
        Day=Luma(bg)>.5;
        Color text=Hex(Day?"#182133":"#F2F6FD");
        Color panel=Day?Colors.White:Mix(bg,text,.048);
        Color Blend(double x)=>Mix(bg,text,x);
        colors.Clear();mapped.Clear();
        void Add(string name,Color value)=>colors[name]=Brush(value);
        Add("Canvas",bg);Add("Rail",Day?Mix(bg,Colors.White,.52):Blend(.024));Add("Surface",panel);
        Add("Control",Day?Blend(.067):Blend(.096));Add("Hover",Blend(.145));Add("Line",Blend(Day?.135:.113));
        Add("Edge",Blend(.225));Add("Thumb",Blend(.34));Add("Muted",Blend(Day?.72:.69));
        Add("Text",text);Add("Brand",a);Add("Selected",Mix(bg,a,Day?.11:.14));
        Add("OnBrand",Day?Colors.White:Hex("#091420"));Add("Danger",Hex(Day?"#AB2641":"#FF939F"));
        Add("Success",Hex(Day?"#00664B":"#74E3B8"));
    }
    public static void Install(FrameworkElement host){
        if(host is MainWindow && Application.Current!=null)
            Application.Current.Resources[typeof(System.Windows.Controls.ToolTip)]=host.Resources[typeof(System.Windows.Controls.ToolTip)];
        foreach(var pair in colors){
            host.Resources["Ink"+pair.Key]=pair.Value;
            if(host is MainWindow && Application.Current!=null)Application.Current.Resources["Ink"+pair.Key]=pair.Value;
        }
    }
    public static SolidColorBrush Get(string key)=>colors[key];
    public static SolidColorBrush Resolve(string hex){
        if(mapped.TryGetValue(hex,out var cached))return cached;
        string? key=hex switch{
            "#111218" or "#12131B" or "#14151E" or "#161720"=>"Canvas",
            "#171820" or "#181920" or "#181922" or "#191A22"=>"Rail",
            "#1A1B24" or "#1B1C25" or "#1B1C26"=>"Surface",
            "#20212B" or "#21222C" or "#22232C" or "#23242E" or "#282933" or "#282934" or "#292A36"=>"Control",
            "#292A34" or "#2A2B35" or "#2B2C37" or "#2C2D39" or "#2F303B" or "#303039" or "#30313C" or "#30313D" or "#30313E" or "#31323F" or "#333440" or "#343540" or "#343541" or "#353642" or "#353643" or "#363743"=>"Line",
            "#41424F" or "#414251" or "#424351" or "#454756" or "#565969" or "#68697A"=>"Edge",
            "#382927" or "#302526" or "#3C2B2B" or "#3C2C2A"=>"Selected",
            "#FF9666" or "#B86C4A" or "#FF9968"=>"Brand",
            "#241613" or "#281912" or "#281914"=>"OnBrand",
            "#F5F4FB" or "#F6F5FA" or "#F2F1F8" or "#EFEFF5" or "#F4F3FA" or "#E7E7F4"=>"Text",
            "#A6A7BA" or "#A9ABBF" or "#AAABBE" or "#B0B1C6" or "#B0B2C5" or "#B2B3C7" or "#B6B7CB" or "#BCBECF" or "#BCBED1" or "#C0C2D4" or "#C1C3D5" or "#C3C3D4" or "#C3C3D5" or "#C8C8D7" or "#CAC5DB" or "#CACADB" or "#CDCDE0" or "#D0D0DF" or "#D2D1DE" or "#E3E2ED"=>"Muted",
            "#F5989E" or "#FF777E" or "#FF9299" or "#FF969C"=>"Danger",
            "#80E4BF" or "#89E3C8" or "#8BE1C8"=>"Success",
            _=>null
        };
        if(key!=null)return mapped[hex]=Get(key);
        var c=Hex(hex);
        if(Day && Luma(c)>.21)c=Mix(c,Hex("#0B1627"),.62);
        return mapped[hex]=Brush(c);
    }
}

