using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Focus39;

public partial class MainWindow
{
    readonly List<EffectWindow> sparks=new();
    EffectWindow? cheer;

    void Spark(Point pt)
    {
        if(Options.DisableSparkles || !EffectsAllowed)return;
        int color=Options.SparkColor==0 ? activeTheme : Options.SparkColor;
        // A fixed upper bound even when someone is rapidly clicking.
        var fx=sparks.FirstOrDefault(s=>!s.IsVisible);
        if(fx==null)
        {
            if(sparks.Count==5){fx=sparks[0];sparks.RemoveAt(0);}
            else fx=new EffectWindow(false);
            sparks.Add(fx);
        }
        fx.SetColor(color);
        fx.PlayAt(pt,1,true);
    }

    void ShowPreview(object sender,RoutedEventArgs e) =>
        Celebrate(Quiet.IsChecked!=true && SystemParameters.ClientAreaAnimation,true);

    void Celebrate(bool animated,bool preview=false)
    {
        if(!Interactive)return;
        if(!GetCursorPos(out var cursor))return;
        var screen=MonitorBounds(cursor,fullScreen:true);
        int color=preview?colorChoice:Options.SparkColor;
        string text=preview?Festival.Sanitize(Cheer.Text):Options.CheerText??Festival.Message;
        cheer?.Close();
        cheer=new EffectWindow(true,text,color==0?activeTheme:color);
        var center=new Point(screen.Left+screen.Width/2,screen.Top+screen.Height/2);
        cheer.PlayAt(center,1,animated,screen.Size);
    }
    void ClearOverlays()
    {
        foreach(var s in sparks)s.Close();
        sparks.Clear();
        cheer?.Close();
        cheer=null;
    }
}

// The windows paint only. They cannot take focus, intercept a click or appear in Alt+Tab.
internal class PassiveOverlay : Window
{
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int style);

    public PassiveOverlay()
    {
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Topmost=true;
        ShowActivated=ShowInTaskbar=Focusable=IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;
        SourceInitialized+=(_,_)=>{
            var h=new WindowInteropHelper(this).Handle;
            const int noActivate=0x08000000, transparent=0x20, tool=0x80;
            SetStyle(h,-20,GetStyle(h,-20)|noActivate|transparent|tool);
        };
    }
}

internal sealed class EffectWindow : PassiveOverlay
{
    readonly Festival art;
    readonly DispatcherTimer expiry=new(DispatcherPriority.Normal);
    TimeSpan lastFrame;
    internal bool Rendering { get; private set; }
    long start;
    internal void SetColor(int color) => art.SetColor(color);
    internal EffectWindow(bool victory,string? text=null,int color=2)
    {
        art=new Festival(victory,text,color);
        Content=new Viewbox{Child=art};
        expiry.Tick+=(_,_)=>Retire();
        Closed+=(_,_)=>StopFrames();
    }

    internal void PlayAt(Point center,double scale,bool animated,Size? screen=null)
    {
        StopFrames();
        Width=art.Width*scale;
        Height=art.Height*scale;
        var s=PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice
            ?? new Matrix(96.0/SystemDpi(),0,0,96.0/SystemDpi(),0,0);
        var p=s.Transform(center);
        Left=p.X-Width/2;
        Top=p.Y-Height/2;
        art.Animated=animated;
        art.DrawAt(0);
        if(!IsVisible)Show();
        // Fit to the destination display after the overlay has its own DPI.
        if(screen is Size bounds)
        {
            var dpi=VisualTreeHelper.GetDpi(this);
            var size=Festival.Fit(new Size(bounds.Width/dpi.DpiScaleX,bounds.Height/dpi.DpiScaleY));
            Width=size.Width;
            Height=size.Height;
            UpdateLayout();
        }
        // Correct for a monitor with different scaling after the HWND has moved.
        var dip=PointFromScreen(center);
        Left+=dip.X-Width/2;
        Top+=dip.Y-Height/2;
        start=Stopwatch.GetTimestamp();
        expiry.Interval=TimeSpan.FromSeconds(art.Victory?4.15:.57);
        expiry.Start(); // Also retire when the compositor pauses (e.g. a locked screen).
        if(animated)
        {
            lastFrame=TimeSpan.MinValue;
            Rendering=true;
            CompositionTarget.Rendering+=UpdateFrame;
        }
    }
    [DllImport("user32.dll",EntryPoint="GetDpiForSystem")]static extern uint SystemDpi();

    void StopFrames()
    {
        expiry.Stop();
        if(!Rendering)return;
        CompositionTarget.Rendering-=UpdateFrame;
        Rendering=false;
    }
    void Retire()
    {
        StopFrames();
        Hide();
    }
    void UpdateFrame(object? sender,EventArgs e)
    {
        var frame=((RenderingEventArgs)e).RenderingTime;
        if(!Rendering || lastFrame==frame)return;
        lastFrame=frame;
        var elapsed=Stopwatch.GetElapsedTime(start);
        if(elapsed>=expiry.Interval)Retire();
        else art.DrawAt(elapsed.TotalSeconds);
    }
}

internal sealed class Festival : FrameworkElement
{
    public bool Victory {get;}
    public bool Animated {get;set;}=true;
    double seconds;
    static SolidColorBrush Ink(string hex)
    {
        var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
    static readonly SolidColorBrush[][] Palettes=new string[][] {
        ["#549048","#DDFF8B","#96C72C","#248572","#FFDC69","#FFFFDA"],
        ["#508BFF","#70EDFF","#29ACFF","#4062FF","#95BFFF","#E7FCFF"],
        ["#17B4B2","#81FFF0","#4CEAD9","#38C7E6","#56DDFE","#ECFFFF"],
        ["#7779E6","#D9CEFF","#92B7FF","#705BC7","#B1E7FF","#FAF8FF"],
        ["#E34989","#FFABBE","#FF709A","#BE4B9F","#FF91AC","#FFF3F7"]
    }.Select(row=>row.Select(Ink).ToArray()).ToArray();
    internal static SolidColorBrush[] Palette(int id)=>Palettes[id-1];
    SolidColorBrush[] colors=Palette(2);
    internal void SetColor(int id)=>colors=Palette(id);
    static readonly Geometry Star=Geometry.Parse("M0,-1 Q.12,-.15 1,0 Q.12,.15 0,1 Q-.12,.15 -1,0 Q-.12,-.15 0,-1Z");
    static readonly Geometry Heart=Geometry.Parse("M0,.95 C-.3,.63 -1,.17 -1,-.32 C-1,-.91 -.36,-1.14 0,-.57 C.36,-1.14 1,-.91 1,-.32 C1,.17 .3,.63 0,.95Z");
    static readonly Lazy<BitmapImage> Sticker=new(() => {
        var miku=new BitmapImage();
        miku.BeginInit();
        miku.UriSource=new Uri("pack://application:,,,/Focus39;component/cheer.png");
        miku.DecodePixelWidth=620;
        miku.CacheOption=BitmapCacheOption.OnLoad;
        miku.EndInit();
        miku.Freeze();
        return miku;
    });
    readonly BitmapImage? miku;
    internal const string Message="Congratulations, you earned a break!";
    internal const double SceneWidth=1100, SceneHeight=800;
    const double CX=SceneWidth/2, CY=SceneHeight/2;
    readonly DrawingGroup? captionArt;
    internal Rect InkBounds {get;}
    internal Rect Banner {get;}
    internal static Size Fit(Size screen)
    {
        double scale=Math.Min(1,Math.Min(screen.Width*.98/SceneWidth,screen.Height*.98/SceneHeight));
        return new Size(SceneWidth*scale,SceneHeight*scale);
    }
    static readonly Brush Plate=new LinearGradientBrush(Color.FromRgb(29,53,108),Color.FromRgb(11,19,51),90);
    static readonly Brush PlateShadow=Ink("#16398F");
    readonly Pen? outline;
    readonly record struct Flake(double Delay,double X,double Y,double Speed,double Angle,double Spin,double Size);
    static readonly Flake[] Flakes=Scatter();

    internal static string Sanitize(string? raw)
    {
        if(string.IsNullOrWhiteSpace(raw))return Message;
        var cleaned=new string(raw.Select(c=>char.IsControl(c)||c is '\u2028' or '\u2029'?' ':c).ToArray()).Trim();
        return cleaned.Length==0 ? Message : cleaned;
    }
    public Festival(bool victory,string? text=null,int color=2)
    {
        SetColor(color);
        Victory=victory;
        Width=victory?SceneWidth:160;
        Height=victory?SceneHeight:160;
        if(!victory)return;
        outline=new Pen(colors[1],2.5);
        string message=Sanitize(text);
        miku=Sticker.Value;
        var family=new FontFamily(new Uri("pack://application:,,,/"),"/Focus39;component/Fonts/#Quicksand");
        var typeface=new Typeface(family,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
        var caption=new FormattedText(message,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            typeface,45,Brushes.White,1.0);
        int start=message.IndexOf(", ",StringComparison.Ordinal)+2;
        if(start>1 && start<message.Length)caption.SetForegroundBrush(colors[1],start,message.Length-start);
        if(caption.Width>SceneWidth-160)caption.SetFontSize(45*(SceneWidth-160)/caption.Width);
        // Center the visible glyphs instead of the font's asymmetric line box.
        var ink=caption.BuildGeometry(new Point()).Bounds;
        if(ink.IsEmpty || ink.Width<1)ink=new Rect(0,0,caption.Width,caption.Height);
        var captionOrigin=new Point(CX-ink.X-ink.Width/2,CY-ink.Y-ink.Height/2);
        captionArt=new DrawingGroup();
        using(var drawing=captionArt.Open())drawing.DrawText(caption,captionOrigin);
        captionArt.Freeze();
        ink.Offset(captionOrigin.X,captionOrigin.Y);
        InkBounds=ink;
        Banner=new Rect(ink.X-52,CY-54,ink.Width+104,108);
    }

    static Flake[] Scatter()
    {
        var r=new Random(39);
        return Enumerable.Range(0,158).Select(i=>new Flake((i%3==0?.27:0)+r.NextDouble()*.25,
            i%2==0?122:SceneWidth-122,562+r.NextDouble()*86,660+420*r.NextDouble(),
            (r.NextDouble()*.78-.19)*(i%2==0?1:-1),
            190+r.NextDouble()*530,4+r.NextDouble()*7)).ToArray();
    }

    internal void DrawAt(double t){ seconds=t; InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        if(Victory) Reward(d,seconds);
        else Ripple(d,seconds);
    }
    void Gleam(DrawingContext d,Point center,double size,double angle,int color,bool heart=false)
    {
        var m=Matrix.Identity;
        m.Scale(size,size);
        m.Rotate(angle);
        m.Translate(center.X,center.Y);
        d.PushTransform(new MatrixTransform(m));
        d.DrawGeometry(colors[color%colors.Length],null,heart?Heart:Star);
        d.Pop();
    }
    void Ripple(DrawingContext d,double t)
    {
        double p=Math.Clamp(t/.57,0,1);
        double f=1-Math.Pow(1-p,3);
        d.PushOpacity(Math.Pow(1-p,1.4));
        double radius=5+37*f;
        d.DrawEllipse(null,new Pen(colors[2],3.2*(1-p)),new Point(80,80),radius,radius);
        d.DrawEllipse(null,new Pen(colors[1],1.6),new Point(80,80),radius*.67,radius*.67);
        d.Pop();
        d.PushOpacity(Math.Min(1,(1-p)*2));
        for(int i=0;i<12;i++)
        {
            double a=i*Math.PI/6+.21, distance=6+(i%3*9+36)*f;
            double size=(i%2==0?8:4)*Math.Sin(Math.PI*Math.Pow(p,.63));
            var point=new Point(80+distance*Math.Cos(a),80+distance*Math.Sin(a)+p*p*11);
            if(i%3==1)d.DrawEllipse(colors[i%6],null,point,size*.45,size*.45);
            else Gleam(d,point,Math.Max(.02,size),i%4==0?12:f*85,i,i==6);
        }
        d.Pop();
    }

    // Each jump follows a parabolic arc. The short shake starts on impact.
    internal static (double Height,Vector Shake) Motion(double t)
    {
        static double Hop(double time,double duration,double height)
        {
            double u=Math.Clamp(time/duration,0,1);
            return 4*height*u*(1-u);
        }
        static Vector Kick(double time,double amount)
        {
            if(time<0 || time>=.26)return default;
            double amplitude=amount*Math.Pow(1-time/.26,2);
            return new Vector(.55*amplitude*Math.Sin(22*time),amplitude*Math.Sin(28*time));
        }
        double jump=Hop(t,.59,49)+Hop(t-.59,.41,25)+Hop(t-1,.31,11)
            +Hop(t-1.73,.52,35)+Hop(t-2.25,.35,15)+Hop(t-2.94,.50,27);
        var shake=Kick(t,2.8)+Kick(t-.59,2.4)+Kick(t-1,1.2)+Kick(t-2.25,1.8)+Kick(t-3.44,1.2);
        return (jump,shake);
    }

    void Reward(DrawingContext d,double t)
    {
        var (jump,shake)=Animated?Motion(t):(0d,new Vector());
        double opacity=Animated?Math.Clamp(Math.Min(t*7,(4.15-t)*2.2),0,1):1;
        if(opacity<1)d.PushOpacity(opacity);
        d.PushTransform(new TranslateTransform(shake.X,shake.Y));
        if(Animated && t<2.95) Confetti(d,t);
        var shadow=Banner;
        shadow.Offset(0,8);
        d.DrawRoundedRectangle(PlateShadow,null,shadow,54,54);
        // Move the sticker as a single rigid object, using its feet as the pivot.
        double foot=Banner.Top+7-jump;
        double angle=Animated?2.7*jump/49*Math.Cos(5.45*t):0;
        d.PushTransform(new RotateTransform(angle,CX,foot));
        d.DrawImage(miku,new Rect(CX-145,foot-290,290,290));
        d.Pop();
        d.DrawRoundedRectangle(Plate,outline,Banner,54,54);
        for(int i=0;i<6;i++)
        {
            var sign=i%2==0?-1:1;
            double s=Animated?Math.Sin(t*8+i):0;
            Gleam(d,new Point(CX+sign*(156+26*(i/2)),105+84*(i/2)-jump*.35),14+4*s,8*s,i,i<2);
        }
        d.Pop();
        // Keep the words steady, including during the landing impulses.
        d.DrawDrawing(captionArt);
        if(opacity<1)d.Pop();
    }

    // Batch the paper into one path per color. Edge pieces shrink away without
    // allocating a transform and an opacity layer per particle per frame.
    void Confetti(DrawingContext d,double t)
    {
        for(int color=0;color<colors.Length;color++)
        {
            var paper=new StreamGeometry { FillRule=FillRule.Nonzero };
            using(var pen=paper.Open())
            {
                for(int i=color;i<Flakes.Length;i+=colors.Length)
                {
                    var q=Flakes[i];
                    double age=t-q.Delay;
                    if(age<=0)continue;
                    double x=q.X+Math.Sin(q.Angle)*q.Speed*(1-Math.Exp(-1.7*age))*.60+Math.Sin(9*age+i)*13;
                    double y=q.Y-Math.Cos(q.Angle)*q.Speed*age+475*age*age;
                    double edge=Math.Min(Math.Min(x,SceneWidth-x),Math.Min(y,SceneHeight-y));
                    if(edge<=0)continue;
                    double size=q.Size*Math.Min(1,edge/65);
                    var center=new Point(x,y);
                    if(i%7==0)
                    {
                        Gleam(d,center,size*1.22,age*q.Spin*.3,i,i%14==0);
                        continue;
                    }
                    var (sin,cos)=Math.SinCos((q.Spin*age+i)*Math.PI/180);
                    var right=new Vector(cos,sin)*(size*.5*(.16+Math.Abs(Math.Cos(i+age*12))));
                    var down=new Vector(-sin,cos)*(size*.95);
                    pen.BeginFigure(center-right-down,true,true);
                    pen.LineTo(center+right-down,false,false);
                    pen.LineTo(center+right+down,false,false);
                    pen.LineTo(center-right+down,false,false);
                }
            }
            paper.Freeze();
            d.DrawGeometry(colors[color],null,paper);
        }
    }
}
