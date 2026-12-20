using System.ComponentModel;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Focus39;

public partial class MainWindow : Window
{
    static readonly string[] Names = ["Automatic · match interval", "Lime Cream", "Blue Signal", "Midnight Soda", "Snow Day", "Encore"];
    static readonly string[] Files = ["", "001-lime", "002-signal", "003-midnight", "004-snow", "005-encore"];
    static readonly string[] Phases = ["Focus", "Short break", "Long break"];
    static readonly Geometry Triangle = Geometry.Parse("M0 0 L14 9 0 18Z");
    static readonly Geometry Bars = Geometry.Parse("M0 0 H5 V18 H0 Z M9 0 H14 V18 H9 Z");
    readonly DispatcherTimer pulse = new();
    readonly TimerState timer;
    readonly string path;
    Brush ThemeBrush(string key) => (Brush)Resources[key];
    int activeTheme;
    readonly Button[] tabs;
    Preferences Options => timer.Settings;
    int shownScene;
    long lastSave;
    SoundPlayer? chime;
    bool Editing => SettingsPane.Visibility == Visibility.Visible;

    public MainWindow(string path)
    {
        this.path = path;
        var reading = Task.Run(() => {
            var state = StateStore.Load(path, out var message);
            return (state, message);
        });
        InitializeComponent();
        tabs = [FocusTab, ShortTab, LongTab];
        var can = new BitmapImage(new Uri("pack://application:,,,/Focus39;component/can.png"));
        for (int i=0;i<4;i++) Cans.Children.Add(new Image {
            Source=can, Width=31, Height=35, Margin=new Thickness(-2,0,-2,0),
            Stretch=Stretch.Uniform, ToolTip="One can for each completed focus" });
        (timer, var warning) = reading.GetAwaiter().GetResult();
        SetLayout(false);
        Notice.Text = warning ?? "";
        pulse.Tick += (_,_) => Reconcile();
        timer.Tick(Environment.TickCount64,DateTime.Now);
        Refresh();
        Loaded += (_,_) => {
            SetButtonNames(Root);
            AttachMotion();
            SystemEvents.PowerModeChanged += PowerChanged;
        };
        Closed += (_,_) => {
            SystemEvents.PowerModeChanged -= PowerChanged;
            StopMotion();
            pulse.Stop();
            timer.Tick(Environment.TickCount64, DateTime.Now);
            Checkpoint();
            chime?.Dispose();
        };
    }

    void PowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if(e.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(new Action(()=>Reconcile()));
    }

    void Checkpoint()
    {
        lastSave = Environment.TickCount64;
        if(!StateStore.Save(path, timer)) Notice.Text="Couldn’t save. Check your local storage.";
    }

    bool Reconcile()
    {
        long now = Environment.TickCount64;
        var previous = timer.Phase;
        bool finished = timer.Tick(now,DateTime.Now);
        if (finished)
        {
            if(Confirming)CancelDiscard(this,new RoutedEventArgs());
            Notice.Text = previous == Phase.Focus ? "Focus complete  ·  Take a break ♡" : "Break over  ·  Ready when you are";
            if (Options.Sound) Ring();
            if (!IsActive) FlashWindow(new WindowInteropHelper(this).Handle,true);
            Checkpoint();
            Refresh();
            if(previous==Phase.Focus) Celebrate(EffectsAllowed);
        }
        else
        {
            if(timer.Mode==Mode.Running && now-lastSave>=30000) Checkpoint();
            PaintTime();
        }
        return finished;
    }

    [DllImport("user32.dll")]
    static extern bool FlashWindow(IntPtr handle, bool invert);

    void Ring()
    {
        try {
            chime ??= new SoundPlayer(Application.GetResourceStream(
                new Uri("pack://application:,,,/Focus39;component/bell.wav")).Stream);
            chime.Play();
        }
        catch(Exception ex) when(ex is IOException or InvalidOperationException or TimeoutException or ArgumentException)
        { Notice.Text="Interval complete  ·  Sound unavailable"; }
    }

    void PaintTime()
    {
        var seconds = (int)Math.Ceiling(timer.Remaining.TotalSeconds);
        var text = $"{seconds/60:00}:{seconds%60:00}";
        Clock.FontSize = seconds>=6000 ? 108 : 124;
        Clock.Text = MiniClock.Text = text;
        Title = $"{text}  ·  {Phases[(int)timer.Phase]}  —  Focus 39";
        Today.Text = $"Today   {timer.Today} {(timer.Today==1?"session":"sessions")}   ·   {timer.TodayMinutes} min";
        double fraction = 1.0 - timer.Remaining / timer.Duration;
        Progress.Width = 352*fraction;
        Knob.Margin = new Thickness(340*fraction,0,0,0);
        var due = timer.Remaining.TotalMilliseconds % 1000;
        pulse.Interval = timer.Mode==Mode.Running ? TimeSpan.FromMilliseconds(due<1?1000:Math.Ceiling(due)) : TimeSpan.FromMinutes(1);
        pulse.Start();
    }

    void Refresh()
    {
        PaintTime();
        ShowScene();
        var playing=timer.Mode==Mode.Running;
        ActionName.Text = timer.Mode switch { Mode.Ready=>"Start", Mode.Paused=>"Resume", _=>"Pause" };
        PlayIcon.Data = playing ? Bars : Triangle;
        AutomationProperties.SetName(Play,ActionName.Text);
        MiniPlay.Content = playing ? "\uE769" : "\uE768";
        MiniPlay.ToolTip = ActionName.Text;
        AutomationProperties.SetName(MiniPlay,ActionName.Text);
        MiniPhase.Text = Phases[(int)timer.Phase]+(timer.Mode==Mode.Paused?" · Paused":"");
        Topmost = Options.Pinned;
        Pin.ToolTip = MiniPin.ToolTip = Options.Pinned?"Unpin window":"Always on top";
        Audio.Content = Options.Sound ? "\uE767" : "\uE74F";
        Audio.ToolTip = Options.Sound?"Mute chime":"Enable chime";
        AutomationProperties.SetName(Audio,(string)Audio.ToolTip);
        AutomationProperties.SetName(Pin,(string)Pin.ToolTip);
        AutomationProperties.SetName(MiniPin,(string)Pin.ToolTip);
        for(int i=0;i<4;i++) Cans.Children[i].Opacity = i<timer.Cans?1:.29;
        SetCount.Text = $"{timer.Cans} / 4";
    }

    internal static BitmapSource LoadScene(int scene,int height,string folder)
    {
        string name=Files[scene]+".jpg";
        string path=Path.Combine(folder,name);
        if(File.Exists(path))
        {
            try
            {
                using var stream=File.OpenRead(path);
                if(stream.Length is >0 and <=12*1024*1024)
                {
                    var frame=new JpegBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                    if(frame.PixelWidth is >0 and <=4096 && frame.PixelHeight is >0 and <=4096)
                    {
                        stream.Position=0;
                        var custom=new BitmapImage();
                        custom.BeginInit();
                        custom.CacheOption=BitmapCacheOption.OnLoad;
                        custom.DecodePixelHeight=Math.Min(frame.PixelHeight,Math.Min(height,4096*frame.PixelHeight/frame.PixelWidth));
                        custom.StreamSource=stream;
                        custom.EndInit();
                        custom.Freeze();
                        return custom;
                    }
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException
                or ArgumentException or FormatException or COMException or InvalidOperationException)
            { /* Ignore damaged or inaccessible overrides and use the embedded scene. */ }
        }
        var art=new BitmapImage();
        art.BeginInit();
        art.CacheOption=BitmapCacheOption.OnLoad;
        art.DecodePixelHeight=height;
        art.UriSource=new Uri($"pack://application:,,,/Focus39;component/Scenes/{name}");
        art.EndInit();
        art.Freeze();
        return art;
    }

    void ShowScene()
    {
        int selection=Editing ? choice : Options.Scene;
        int scene = selection!=0 ? selection : timer.Phase switch {
            Phase.ShortBreak=>1, Phase.LongBreak=>5, _=>3 };
        if(activeTheme!=scene)
        {
            var colors=SceneTheme.For(scene).BrushesForScene();
            var themes=Resources.MergedDictionaries;
            if(activeTheme==0) themes.Add(colors);
            else themes[0]=colors;
            activeTheme=scene;
        }
        Pin.Foreground=MiniPin.Foreground=ThemeBrush(Options.Pinned?"Accent":"Dim");
        for(int i=0;i<tabs.Length;i++)
        {
            bool selected = i==(int)timer.Phase;
            tabs[i].Background = selected ? ThemeBrush("Selected") : Brushes.Transparent;
            tabs[i].Foreground = ThemeBrush(selected?"Accent":"Dim");
            AutomationProperties.SetItemStatus(tabs[i],selected?"Selected":"");
        }
        if(Editing) { PaintGallery(); PaintColors(); }
        if(Options.Compact) return;
        SceneName.Text = Names[scene];
        SceneCode.Text = $"SCENE   0{scene}   /   05" + (selection==0?"     •     AUTO":"");
        if(scene==shownScene) return;
        try
        {
            int resolution=(int)Math.Ceiling(524*VisualTreeHelper.GetDpi(this).DpiScaleY);
            Sleeve.ImageSource=LoadScene(scene,Math.Clamp(resolution,524,1536),Path.Combine(AppContext.BaseDirectory,"scenes"));
            if(shownScene!=0 && !Options.ReducedMotion && SystemParameters.ClientAreaAnimation)
                Artwork.BeginAnimation(OpacityProperty,new DoubleAnimation(.48,1,TimeSpan.FromMilliseconds(185)) { FillBehavior=FillBehavior.Stop });
        }
        catch(Exception ex) when(ex is IOException or FileFormatException or NotSupportedException or ArgumentException)
        { Sleeve.ImageSource=null; Notice.Text="Artwork unavailable. Timer ready."; }
        shownScene=scene;
    }

    static void SetButtonNames(DependencyObject node)
    {
        if(node is Button b && b.ToolTip is string tip && string.IsNullOrWhiteSpace(AutomationProperties.GetName(b)))
            AutomationProperties.SetName(b,tip);
        foreach(var child in LogicalTreeHelper.GetChildren(node))
            if(child is DependencyObject element) SetButtonNames(element);
    }
}
