using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Checkpoint;

// Two original panorama layers. Paint once at selection time, then move the cached images.
internal record Landscape(BitmapSource Sky,BitmapSource Shore)
{
    const int W=1000,H=180;
    record Scene(string Zenith,string Horizon,string Sun,string High,string Mid,string Low,string Near,string Water);
    static Scene ColorsFor(ThemePreset t)=>t.Name switch {
        "Harbor"=>new("#081A3C","#7FE9D5","#D8FFF3","#528AB0","#316B8D","#164260","#092038","#397D8E"),
        "Iris"=>new("#201241","#FFA6C8","#FFF1DC","#AD75BE","#785898","#493E81","#1B153B","#965F9F"),
        "Ember"=>new("#952F49","#FFD493","#FFF5BD","#E88669","#BF5350","#943445","#461D35","#DF7458"),
        "Graphite"=>new("#0D172F","#9CBDEE","#F6F8FF","#607BA4","#41577A","#293C5C","#111D32","#436189"),
        "Porcelain"=>new("#6DBCE9","#FFF5DA","#FFFBDB","#91B7D3","#5D9CC8","#3A78A8","#1A486F","#83C9DB"),
        "Sage"=>new("#91D6CB","#FFF0CA","#FFFCDA","#97BD94","#6AA791","#367D74","#174C4A","#80C2AD"),
        _=>new(t.Background,t.Accent,"#FFFBDB",t.Accent,Mix(t,.7),Mix(t,.38),Mix(t,.08),Mix(t,.52))
    };
    static string Mix(ThemePreset t,double n)=>Palette.Mix(Palette.Hex(t.Background),Palette.Hex(t.Accent),n).ToString();
    static Color C(string color)=>Palette.Hex(color);
    static Brush B(string color,double opacity=1)=>new SolidColorBrush(C(color)){Opacity=opacity};
    static LinearGradientBrush Grad(string a,string b)=>new(C(a),C(b),90);
    static void Shape(DrawingContext dc,Brush fill,string path)=>dc.DrawGeometry(fill,null,Geometry.Parse(path));
    static void Polygon(DrawingContext dc,Brush color,List<Point> points){
        var shape=new StreamGeometry();
        using(var g=shape.Open()){
            g.BeginFigure(points[0],true,true);
            g.PolyLineTo(points,false,false);
        }
        shape.Freeze();dc.DrawGeometry(color,null,shape);
    }
    static BitmapSource Draw(double scale,Action<DrawingContext> paint){
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.PushTransform(new ScaleTransform(scale,scale));
            paint(dc);dc.Pop();
        }
        var target=new RenderTargetBitmap((int)(W*scale),(int)(H*scale),96,96,PixelFormats.Pbgra32);
        target.Render(v);target.Freeze();
        return target;
    }
    public static Landscape Load(ThemePreset theme,bool thumbnail=false){
        // Only use packaged paths for known presets. Imported palettes are painted locally.
        if(!ThemePreset.BuiltIns.Contains(theme))return Create(theme,thumbnail?.5:1.2);
        BitmapSource Layer(string name){
            var uri=new Uri($"/Plyfinch;component/Scenes/{theme.Name}-{name}.png",UriKind.Relative);
            using var source=Application.GetResourceStream(uri).Stream;
            var bitmap=new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource=source;
            bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth=thumbnail?500:1200;
            bitmap.EndInit();bitmap.Freeze();
            return bitmap;
        }
        return new Landscape(Layer("Sky"),Layer("Shore"));
    }
    public static Landscape Create(ThemePreset theme,double scale=1.5){
        var s=ColorsFor(theme);
        var rng=new Random(717);
        bool dunes=theme.Name=="Ember",hills=theme.Name=="Sage",city=theme.Name=="Graphite";
        bool night=Palette.Luma(C(theme.Background))<.5 && !dunes;
        var sky=Draw(scale,dc=>{
            var skyColor=Grad(s.Zenith,s.Horizon);
            skyColor.EndPoint=new Point(0,.68);
            dc.DrawRectangle(skyColor,null,new Rect(0,0,W,H));
            if(night){
                for(int i=0;i<165;i++){
                    var r=rng.NextDouble()*.78+.21;
                    dc.DrawEllipse(B("#FFFFFF",.32+rng.NextDouble()*.62),null,new Point(rng.Next(W),rng.Next(88)),r,r);
                }
            }
            if(theme.Name=="Harbor"){
                for(int i=0;i<3;i++){
                    var aurora=new LinearGradientBrush(C("#0070FBD7"),C("#A554F9CA"),84);
                    aurora.GradientStops.Add(new GradientStop(C("#0064FFD6"),1));
                    aurora.GradientStops[1].Offset=.78;aurora.Opacity=.73-i*.16;
                    dc.PushTransform(new TranslateTransform(i*70,-i*16));
                    Shape(dc,aurora,"M100,-60 Q430,85 525,32 T750,26 Q613,15 535,66 T100,10Z");
                    dc.Pop();
                }
            }
            Point sun=new(589,dunes?81:69);
            var glow=new RadialGradientBrush(C(s.Sun),C("#00FFFFFF")){Opacity=.42};
            dc.DrawEllipse(glow,null,sun,110,98);
            double radius=dunes?33:night?19:25;
            dc.DrawEllipse(B(s.Sun),null,sun,radius,radius);
            for(int i=0;i<19;i++){
                int x=rng.Next(210,940),y=rng.Next(14,95);
                dc.DrawEllipse(B(s.Sun,night?.065:.20),null,new Point(x,y),rng.Next(16,86),rng.NextDouble()*2.1+.3);
            }
            if(!hills && !dunes){
                for(int j=0;j<2;j++){
                    var pts=new List<Point>{new(0,142)};
                    double y=110;
                    for(int x=0;x<=W;x+=2){
                        y=(j==0?86:106)+13*Math.Sin(x*.029+1.6*j)+7*Math.Sin(x*.079+j)+4*Math.Sin(x*.18+j)
                            +18*Math.Exp(-Math.Pow((x-593)/56d,2))+rng.NextDouble()*3;
                        pts.Add(new Point(x,y));
                    }
                    pts.Add(new(W,142));
                    Polygon(dc,B(j==0?s.High:s.Mid),pts);
                }
                Shape(dc,B(s.Mid),"M300,133 405,74 430,85 476,45 493,60 501,59 581,129Z M605,122 689,65 705,70 731,51 845,126Z");
                Shape(dc,B(s.High),"M476,45 493,60 501,59 581,129 506,85 494,88 480,74 486,77Z M689,65 705,70 731,51 758,69 731,59 714,82Z");
                if(!city){
                    Shape(dc,B(s.Sun,night?.6:.88),"M452,66 476,45 493,60 501,59 522,78 500,65 496,72 480,58 486,70 473,57 469,65 467,59Z M678,73 689,65 705,70 731,51 759,70 732,60 734,67 724,64 707,78 690,69Z");
                }
            }else{
                Shape(dc,B(s.High),"M0,106 Q377,27 507,85 T752,64 Q877,36 1000,91 V180 H0Z");
                Shape(dc,B(s.Mid),"M0,118 Q318,144 461,84 C532,54 570,160 746,86 T1000,80 V180 H0Z");
                Shape(dc,B(s.Low),"M0,129 Q391,66 527,116 T757,109 T1000,100 V180 H0Z");
                if(dunes)Shape(dc,B(s.Sun,.45),"M370,106 Q453,71 495,82 Q523,89 563,104 C504,89 461,80 370,106Z");
            }
            if(city){
                for(int x=270;x<880;x+=rng.Next(7,19)){
                    int height=rng.Next(14,59)+(x is >635 and <715?25:0);
                    int width=rng.Next(9,21);
                    dc.DrawRectangle(B(s.Low),null,new Rect(x,130-height,width,height));
                    if(height>56)dc.DrawRectangle(B(s.Low),null,new Rect(x+width/2,119-height,1,13));
                    for(int y=134-height;y<126;y+=5)
                        for(int k=2;k<width-1;k+=4)
                            if(rng.Next(4)==0)dc.DrawRectangle(B(k%3==0?"#FFD58C":s.Sun,.8),null,new Rect(x+k,y,2,1.6));
                }
            }
            if(!dunes){
                dc.DrawRectangle(Grad(s.Water,s.Near),null,new Rect(0,128,W,52));
                for(int i=0;i<235;i++){
                    double y=rng.Next(128,181);
                    var x=i%3==0?sun.X+(rng.NextDouble()-.5)*(y-105):rng.Next(W);
                    dc.DrawEllipse(B(s.Sun,i%3==0?.48:.19),null,new Point(x,y),rng.Next(2,16),.35+rng.NextDouble()*.52);
                }
            }
            if(!night || theme.Name=="Iris"){
                for(int i=0;i<5;i++){
                    dc.PushTransform(new TranslateTransform(527+i*12,39-i*3+rng.Next(-3,8)));
                    Shape(dc,B(s.Near,.88),"M-5,-2 Q-2,-2 0,0 Q3,-3 5,-2 Q2,-1 0,1.5Z");
                    dc.Pop();
                }
            }
        });
        var shore=Draw(scale,dc=>{
            if(dunes){
                Shape(dc,B(s.Near),"M0,83 C270,122 352,24 548,147 C658,212 758,42 1000,80 V180 H0Z");
                Shape(dc,B(s.Mid,.75),"M435,180 C596,134 681,168 734,180Z");
                return;
            }
            Shape(dc,B(s.Low),"M0,74 Q315,63 452,112 T567,133 H0Z M620,137 Q740,88 1000,96 V138Z");
            Shape(dc,B(s.Near),"M0,83 Q270,48 460,122 T546,151 Q427,159 491,180 H0Z M1000,61 Q809,66 688,134 Q650,152 628,153 Q816,163 651,180 H1000Z");
            var dark=B(s.Near);
            for(int i=0;i<145;i++){
                int x=i<70?rng.Next(308,510):rng.Next(665,852);
                double edge=x<550?(510-x)/202d:(x-665)/187d;
                double y=147-62*edge;
                double h=6+edge*rng.Next(15,81);
                if(city){
                    dc.DrawRectangle(dark,null,new Rect(x,y-h*.53,12,h*.56+26));
                }else if(hills){
                    dc.DrawEllipse(dark,null,new Point(x,y),h*.42,h*.5);
                }else{
                    List<Point> pine=[new(x,y-h)];
                    for(int k=1;k<6;k++){
                        pine.Add(new(x+k*h*.031,y-h+k*h*.19));
                        pine.Add(new(x+k*h*.012,y-h+k*h*.17));
                    }
                    pine.Add(new(x+h*.04,y+6));pine.Add(new(x-h*.04,y+6));
                    for(int k=5;k>0;k--){
                        pine.Add(new(x-k*h*.012,y-h+k*h*.17));
                        pine.Add(new(x-k*h*.031,y-h+k*h*.19));
                    }
                    Polygon(dc,dark,pine);
                }
            }
        });
        return new Landscape(sky,shore);
    }
}
