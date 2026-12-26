using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Focus39;

public partial class MainWindow
{
    IntervalOverlay? interval;
    ScreenPoint lastPlayerCenter;

    void UpdateInterval(Mode? startingFrom=null)
    {
        if(timer.Mode!=Mode.Running || (Options.HideCountdown && Options.HideStartCue) || !Interactive)
        {
            interval?.Stop();
            return;
        }
        if(Options.HideCountdown && startingFrom==null && interval?.Announcing!=true)
        {
            interval?.Stop();
            return;
        }
        var playerBounds=Rect.Empty;
        if(WindowState!=WindowState.Minimized && GetWindowRect(handle,out var box))
        {
            playerBounds=new Rect(box.Left,box.Top,box.Right-box.Left,box.Bottom-box.Top);
            lastPlayerCenter=new ScreenPoint{X=(box.Left+box.Right)/2,Y=(box.Top+box.Bottom)/2};
        }
        // Resolve the nearest connected work area even when the player is minimized.
        var display=MonitorBounds(lastPlayerCenter);
        if(display.Width<=0)return;
        interval??=new IntervalOverlay();
        interval.Sync(Clock.Text,Phases[(int)timer.Phase],Resources.MergedDictionaries[0],
            display,playerBounds,startingFrom,Options,EffectsAllowed);
    }
}

// One passive window per player, kept separate from short-lived click effects.
// Only the intro needs a timeout. The persistent digits use the player's existing clock.
internal partial class IntervalOverlay : PassiveOverlay
{
    readonly DispatcherTimer introEnd=new(){Interval=TimeSpan.FromMilliseconds(1550)};
    Rect work,player;
    bool showCounter;
    internal bool Announcing => introEnd.IsEnabled;

    internal IntervalOverlay()
    {
        InitializeComponent();
        introEnd.Tick+=(_,_)=>FinishIntro();
        Closed+=(_,_)=>introEnd.Stop();
    }

    internal void Sync(string time,string phase,ResourceDictionary theme,Rect area,Rect board,
        Mode? startingFrom,Preferences options,bool animate)
    {
        var styles=Resources.MergedDictionaries;
        if(styles.Count==0)styles.Add(theme);
        else if(styles[0]!=theme)styles[0]=theme;
        bool moved=work!=area || player!=board || time.Length!=Digits.Text.Length || phase!=Label.Text;
        work=area;
        player=board;
        showCounter=!options.HideCountdown;
        Label.Text=phase;
        Digits.Text=time;
        if(startingFrom.HasValue && !options.HideStartCue)
        {
            introEnd.Stop();
            Message.Text=phase+(startingFrom==Mode.Paused?" resumed":" started");
            InitialTime.Text=time;
            ShowBadge(true);
            if(animate)
            {
                var fade=new DoubleAnimationUsingKeyFrames();
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.Zero));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(125)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(1,TimeSpan.FromMilliseconds(1320)));
                fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.FromMilliseconds(1520)));
                Badge.BeginAnimation(OpacityProperty,fade);
            }
            introEnd.Start();
        }
        else if(!Announcing || options.HideStartCue)
        {
            if(!showCounter)Stop();
            else if(Announcing || !IsVisible || moved)FinishIntro();
        }
    }

    void FinishIntro()
    {
        introEnd.Stop();
        if(showCounter) ShowBadge(false);
        else Stop();
    }

    void ShowBadge(bool intro)
    {
        Badge.BeginAnimation(OpacityProperty,null);
        Surface.CornerRadius=Shadow.CornerRadius=new CornerRadius(intro?40:27);
        Intro.Visibility=intro?Visibility.Visible:Visibility.Collapsed;
        Counter.Visibility=intro?Visibility.Collapsed:Visibility.Visible;
        if(!IsVisible)
        {
            Opacity=0;
            Show();
        }
        UpdateLayout();
        var dpi=VisualTreeHelper.GetDpi(this);
        var size=new Size(ActualWidth*dpi.DpiScaleX,ActualHeight*dpi.DpiScaleY);
        var where=Position(work,player,size,18*dpi.DpiScaleX,intro);
        var adjustment=PointFromScreen(where);
        Left+=adjustment.X;
        Top+=adjustment.Y;
        Opacity=1;
    }

    internal static Point Position(Rect work,Rect board,Size size,double gap,bool intro)
    {
        if(intro)return new Point(work.X+(work.Width-size.Width)/2,work.Y+(work.Height-size.Height)/2);
        var right=new Point(work.Right-size.Width-gap,work.Top+gap);
        var left=new Point(work.Left+gap,work.Top+gap);
        return new Rect(right,size).IntersectsWith(board) && !new Rect(left,size).IntersectsWith(board)?left:right;
    }

    internal void Stop()
    {
        introEnd.Stop();
        Badge.BeginAnimation(OpacityProperty,null);
        if(IsVisible)Hide();
    }
}
