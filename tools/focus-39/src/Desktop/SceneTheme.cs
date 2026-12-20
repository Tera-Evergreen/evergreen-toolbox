using System.Windows;
using System.Windows.Media;

namespace Focus39;

// The artwork number is the only theme selector. Keep the original navy/mint
// stops for Midnight Soda, including its slightly lighter compact panel.
internal sealed record SceneTheme(
    int Id, string Panel, string Base, string Ink, string Accent, string Start, string End,
    string ButtonInk, string Progress, string Secondary, string Caption, string Rim)
{
    internal static SceneTheme For(int scene) => scene switch
    {
        1 => new(scene,"FFF9E9","F4ECCE","18443A","0B6953","237154","486F2D",
                 "FFFFFF","C0D746","53634F","DAF179","ABA173"),
        2 => new(scene,"153D51","091E2E","E7F8FF","69E5FF","7DEAFF","3DC7FF",
                 "062438","FF57B7","ABC8D9","88EAFF","397994"),
        3 => new(scene,"1B2239","101427","F7F8FF","4CEAD9","81FFF0","56DDFE",
                 "092425","4CEAD9","AAB2CC","81FFF0","435886"),
        4 => new(scene,"F7FAFF","DCE8FF","253761","4053AA","354DA5","6450B4",
                 "FFFFFF","2784C0","4A5B80","B8E5FF","899CCD"),
        5 => new(scene,"381E40","1D1028","FFF3F7","FF91AC","FFABBE","FF709A",
                 "350E24","65DAEA","DABCD6","FFABBE","904370"),
        _ => throw new ArgumentOutOfRangeException(nameof(scene))
    };

    static Color Rgb(string hex) => (Color)ColorConverter.ConvertFromString("#"+hex);
    static SolidColorBrush Solid(string hex) => new(Rgb(hex));
    static Color Blend(string a,string b,double t)
    {
        var x=Rgb(a);
        var y=Rgb(b);
        byte Channel(byte start,byte end) => (byte)Math.Round(start+(end-start)*t);
        return Color.FromRgb(Channel(x.R,y.R),Channel(x.G,y.G),Channel(x.B,y.B));
    }

    internal ResourceDictionary BrushesForScene()
    {
        bool midnight=Id==3, light=Id is 1 or 4;
        Brush Surface(double amount,string original) =>
            midnight ? Solid(original) : new SolidColorBrush(Blend(Base,Ink,amount));

        var panel=new LinearGradientBrush(Rgb(Panel),Rgb(Base),new Point(.2,0),new Point(.8,1));
        var action=new LinearGradientBrush(Rgb(Start),Rgb(End),new Point(.1,0),new Point(.9,1));
        var edge=new LinearGradientBrush(Rgb(Rim),Rgb(Rim),new Point(),new Point(1,.1));
        if(midnight)
        {
            panel.GradientStops.Insert(1,new GradientStop(Rgb("121728"),.6));
            action.GradientStops.Insert(1,new GradientStop(Rgb(Accent),.6));
        }
        edge.GradientStops.Insert(1,new GradientStop(midnight?Rgb("283752"):Blend(Rim,Ink,.16),.27));
        edge.GradientStops.Insert(2,new GradientStop(midnight?Rgb("18223F"):Blend(Rim,Base,.45),.65));
        var resources=new ResourceDictionary {
            ["Panel"]=panel, ["CompactPanel"]=midnight?Solid("131729"):panel, ["EdgeBrush"]=edge,
            ["Ink"]=Solid(Ink), ["Dim"]=Solid(Secondary), ["Accent"]=midnight?action:Solid(Accent),
            ["Action"]=action, ["OnAction"]=Solid(ButtonInk), ["Mark"]=midnight?action:Solid(Progress),
            ["Caption"]=midnight?action:Solid(Caption), ["Field"]=Surface(.08,"22273C"),
            ["Rail"]=Surface(.06,"1C2032"), ["RoundFill"]=Surface(.10,"252A3F"),
            ["TrackFill"]=Surface(.18,"30354D"), ["Rule"]=Surface(.13,"2B3043"),
            ["KeyFocus"]=Solid(midnight?"FF70AA":light?"B4265A":Progress),
            ["Selected"]=midnight ? Solid("20404A") : light ? Solid("FFFFFF") : new SolidColorBrush(Blend(Base,Accent,.18)),
            ["MarkOutline"]=Id==1 ? Solid("58772E") : Brushes.Transparent,
            ["Off"]=Surface(light ? .52 : .35,"424B69"), ["FieldBorder"]=Surface(.36,"47536F"),
            ["Alert"]=Solid(light?"A22248":"FF95B9"), ["Modal"]=Solid(midnight?"FA12172A":Base),
            ["Preview"]=Surface(.07,"233455"),
            ["PreviewInk"]=Solid(midnight?"A4DAFF":Accent),
            ["Hover"]=Solid(light?"10052418":"19FFFFFF")
        };
        foreach(Freezable brush in resources.Values) brush.Freeze();
        return resources;
    }
}
