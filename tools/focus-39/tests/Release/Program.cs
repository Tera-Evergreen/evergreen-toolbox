using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Focus39;

class Trial
{
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Style(IntPtr h,int index);
    [STAThread]
    static void Main(string[] args)
    {
        var scratch = Directory.CreateTempSubdirectory("Focus39-Desktop-");
        try
        {
            if(args.Contains("--motion")) MotionBench.Run(args, scratch.FullName);
            else Run(scratch.FullName, args.Contains("--screenshots"));
        }
        finally { scratch.Delete(recursive:true); }
    }

    static void Run(string root, bool capture)
    {
        var app = new Application();
        var shots = capture ? Directory.CreateDirectory(Path.Combine("artifacts","windows")).FullName : null;
        var file=Path.Combine(root,Guid.NewGuid()+".json");
        MainWindow window=new(file);
        T Find<T>(string name) where T:class => (T)window.FindName(name);
        void Click(string name)
        {
            var b=Find<Button>(name);
            if(!b.IsEnabled) throw new Exception("Disabled: "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void Check(bool ok, string label)
        {
            if(!ok) throw new Exception("Failed "+label);
            Console.WriteLine("PASS "+label);
        }
        void Capture(string name,double scale=1)
        {
            window.UpdateLayout();
            var view=(FrameworkElement)window.Content;
            Render(view,name,scale);
        }
        void Render(FrameworkElement view,string name,double scale=1)
        {
            var img=new RenderTargetBitmap((int)(view.ActualWidth*scale),(int)(view.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            img.Render(view);
            if(shots==null)return;
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img));
            using var stream=File.Create(Path.Combine(shots,name+".png"));
            enc.Save(stream);
        }
        window.ShowInTaskbar=false;
        window.ShowActivated=false;
        window.WindowStartupLocation=WindowStartupLocation.Manual;
        window.Left=-10000; window.Top=-10000;
        window.ContentRendered+=async (_,_)=>{
          try{
            await Task.Delay(180);
            Capture("home");
            string overrides=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString())).FullName;
            string jpg=Path.Combine(overrides,"003-midnight.jpg");
            var embedded=MainWindow.LoadScene(3,524,overrides);
            Check(embedded.PixelHeight==524,"missing override uses the embedded portrait");
            File.WriteAllText(jpg,"bad image");
            Check(MainWindow.LoadScene(3,524,overrides).PixelHeight==524,"malformed portrait falls back");
            var encoder=new JpegBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(new WriteableBitmap(100,150,96,96,PixelFormats.Bgr24,null)));
            using(var stream=File.Create(jpg)) encoder.Save(stream);
            var replacement=MainWindow.LoadScene(3,524,overrides);
            File.Delete(jpg);
            Directory.Delete(overrides);
            Check(replacement.PixelHeight==150 && replacement.IsFrozen,"portable portrait loaded and file released");
            var face=Find<ClockFace>("Clock");
            void Themed(int id,bool compact=false)
            {
                window.UpdateLayout();
                var names=new[]{"","Lime Cream","Blue Signal","Midnight Soda","Snow Day","Encore"};
                var colors=new[]{"","18443A","E7F8FF","F7F8FF","253761","FFF3F7"};
                var ink=(SolidColorBrush)Find<ClockFace>(compact?"MiniClock":"Clock").Foreground;
                var palette=SceneTheme.For(id);
                var button=(LinearGradientBrush)Find<Button>(compact?"MiniPlay":"Play").Background;
                Check(ink.Color.ToString()=="#FF"+colors[id] &&
                      button.GradientStops[0].Color.ToString()=="#FF"+palette.Start &&
                      button.GradientStops[^1].Color.ToString()=="#FF"+palette.End,
                      (compact?"Compact ":"Full ")+names[id]+" colors");
                if(compact) return;
                var art=Find<ImageBrush>("Sleeve").ImageSource as BitmapImage;
                Check(Find<TextBlock>("SceneName").Text==names[id] &&
                      art!=null && art.UriSource.ToString().Contains($"/Scenes/{id:000}-") &&
                      Math.Abs(art.Width/art.Height-2d/3)<.005, names[id]+" art");
            }
            void Choose(int id)
            {
                var button=(Button)Find<System.Windows.Controls.Primitives.UniformGrid>("Gallery").Children[id];
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Themed(3);
            var originalArt=Find<ImageBrush>("Sleeve").ImageSource;
            double numericWidth=face.ActualWidth;
            var match=new Typeface(face.FontFamily,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            Check(match.TryGetGlyphTypeface(out var font) && font.FontUri.ToString().Contains("Quicksand-Bold.ttf",StringComparison.OrdinalIgnoreCase),"Quicksand Bold resolves from the app");
            face.Text="11:11";
            Capture("digits");
            Check(Math.Abs(numericWidth-face.ActualWidth)<.01,"Stable width from 25:00 to 11:11");
            face.Text="25:00";
            var display=new Rect(-1920,0,1920,1040);
            Check(MainWindow.Constrain(new Point(-2000,-42),new Size(874,560),display)==new Point(-1920,0),"Grab at top left of secondary monitor");
            Check(MainWindow.Constrain(new Point(80,1110),new Size(384,112),display)==new Point(-384,928),"Mini fits at lower edge");
            window.ApplyPose(new Vector(-1,1),new Vector(-.8,.9),0,1);
            Capture("lifting");
            window.ApplyPose(new Vector(1,0),new Vector(),.6,0);
            Capture("landing");
            window.Aim(new Point(1000,100));
            await Task.Delay(500);
            Check(!window.Animating,"Tilt stops at rest");
            Check(Find<FrameworkElement>("Full").CacheMode==null,"Release the motion cache at rest");
            Vector Sweep(int hz)
            {
                var speed=new Vector();
                for(int i=0;i<hz/2;i++)speed=MainWindow.DragResponse(speed,new Vector(810d/hz,-230d/hz),1d/hz);
                return speed;
            }
            Check((Sweep(30)-Sweep(120)).Length<1e-8,"Drag response independent of frame rate");
            Check(MainWindow.Rebound(0)==0 && MainWindow.Rebound(.06) is >.2 and <.4 &&
                Math.Abs(MainWindow.Rebound(.22))<.025 && MainWindow.Rebound(.42)==0,"Soft landing stops cleanly");
            window.MoveBoardTo(new Point(-9860,-9890),new Rect(-10000,-10000,1600,1200));
            await Task.Delay(125);
            var board=Find<Grid>("Board");
            var raised=board.RenderTransform.Value;
            window.ReleaseBoard(new Point(window.Width/2,window.Height/2));
            Check(board.RenderTransform.Value==raised,"Release starts at the lifted pose");
            await Task.Delay(570);
            Check(!window.Animating && board.RenderTransform.Value.IsIdentity,"Release returns to rest");
            window.Aim(new Point(1,1));
            window.WindowState=WindowState.Minimized;
            Check(!window.Animating,"No board updates when minimized");
            window.WindowState=WindowState.Normal;
            window.ApplyPose(default,default,0,0);
            var panel=new Festival(true);
            var click=new Festival(false);
            void Snapshot(Festival art,string name,double time)
            {
                art.DrawAt(time);
                art.Measure(new Size(art.Width,art.Height));
                art.Arrange(new Rect(0,0,art.Width,art.Height));
                art.UpdateLayout();
                Render(art,name);
            }
            var ink=panel.InkBounds;
            Check(Math.Abs(ink.Left+ink.Width/2-panel.Width/2)<.01 && Math.Abs(ink.Top+ink.Height/2-panel.Height/2)<.01,"Text ink centered on both axes");
            Check(panel.Banner.Contains(ink) && ink.Height<55 && ink.Width>700 && panel.Banner.Width<panel.Width-20,"One line with safe margins");
            foreach(var screen in new[]{new Size(640,480),new Size(768,1024),new Size(1366,768),new Size(1536,864),new Size(2560,1440)})
            {
                var fit=Festival.Fit(screen);
                Check(fit.Width<=screen.Width && fit.Height<=screen.Height && Math.Abs(fit.Width/fit.Height-panel.Width/panel.Height)<.001,"Entire popup fits "+screen);
            }
            var takeoff=Festival.Motion(.025);
            var apex=Festival.Motion(.295);
            Check(apex.Height>48 && Festival.Motion(.59).Height<.01 && Festival.Motion(.81).Height>22,"Two airborne peaks and landing");
            Check(takeoff.Shake.Length>1 && Festival.Motion(.62).Shake.Length>1 && apex.Shake.Length==0,"Short camera impulses settle");
            foreach(int hz in new[]{30,60,120})
            {
                var samples=Enumerable.Range(0,4*hz).Select(i=>Festival.Motion((double)i/hz).Shake).ToArray();
                double step=samples.Zip(samples.Skip(1),(a,b)=>(b-a).Length).Max();
                Check(step<=2.1 && samples.Max(s=>s.Length)<2.3,$"Gentle impacts at {hz} Hz");
            }
            Snapshot(panel,"cheer-apex",.295);
            Snapshot(panel,"cheer-impact",.615);
            Snapshot(panel,"victory",.88);
            Snapshot(panel,"cheer-late",1.64);
            panel.Animated=false;
            Snapshot(panel,"quiet",.88);
            Snapshot(click,"spark",.15);
            Snapshot(click,"spark-end",.56);
            var overlay=new EffectWindow(false);
            overlay.PlayAt(new Point(-9800,-9800),1,true);
            const int bits=0x080000A0;
            Check((Style(new WindowInteropHelper(overlay).Handle,-20)&bits)==bits && !overlay.IsActive,"Click through, no activation, tool window");
            await Task.Delay(760);
            Check(!overlay.IsVisible,"Spark overlay retires");
            Check(!overlay.Rendering,"No render callback after overlay expiry");
            overlay.PlayAt(new Point(-9700,-9800),1,true);
            overlay.PlayAt(new Point(-9700,-9800),1,false);
            Check(!overlay.Rendering,"Still replay stops animated overlay");
            overlay.PlayAt(new Point(-9700,-9800),1,true);
            overlay.Close();
            Check(!overlay.Rendering,"Closing an active overlay stops rendering");
            Capture("zoom",1.5);
            Capture("scaled",1.25);
            var sound=new SoundPlayer(Application.GetResourceStream(
                new Uri("pack://application:,,,/Focus39;component/bell.wav")).Stream);
            sound.Load();
            Check(sound.IsLoadCompleted,"Chime decodes");
            void KeyPress(Key key)
            {
                var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window),Environment.TickCount,key)
                    { RoutedEvent=Keyboard.PreviewKeyDownEvent };
                window.RaiseEvent(e);
            }
            Click("Prefs");
            Capture("settings");
            Click("EffectsPage");
            Capture("effects");
            var cheerText=Find<TextBox>("Cheer");
            Check(cheerText.IsVisible && cheerText.Text==Festival.Message,"Cheer editor opens with default");
            cheerText.Text="Nicely done, take a breath!";
            var wideCaption=new Festival(true,new string('W',80),4);
            Check(wideCaption.Banner.Width<=wideCaption.Width && wideCaption.InkBounds.Height<55,"Long custom cheer fits");
            Check(Festival.Sanitize("  ")==Festival.Message && Festival.Sanitize("a\nb")=="a b","One line and default fallback");
            Click("ResetCheer");
            Check(cheerText.Text==Festival.Message,"Restore cheer");
            Click("PreviewCheer");
            Check(Find<TextBlock>("SetCount").Text=="0 / 4","Preview gives no credit");
            KeyPress(Key.Escape);
            Check(Find<Grid>("Player").IsVisible,"Escape closes settings");
            Click("Prefs");
            Choose(1);
            Themed(1);
            await Task.Delay(210);
            Capture("lime-settings");
            KeyPress(Key.Escape);
            Themed(3);
            Check(ReferenceEquals(originalArt,Find<ImageBrush>("Sleeve").ImageSource),"Returning to the opening scene reuses the decoded portrait");
            Click("Prefs");
            Choose(4);
            Click("SaveButton");
            Themed(4);
            Check(await window.PendingSave,"Artwork save finished");
            Check(StateStore.Load(file,out _).Settings.Scene==4,"Save selected scene");
            Click("ShortTab");
            Themed(4);
            Click("Prefs");
            Choose(0);
            Click("SaveButton");
            Themed(1);
            Click("Shrink");
            Themed(1,true);
            Capture("lime-mini");
            KeyPress(Key.Escape);
            Click("FocusTab");
            Themed(3);
            await Task.Delay(225);
            for(int i=0;i<5;i++)
            {
                int id=(i+2)%5+1;
                Themed(id);
                Capture("approved-"+id);
                Click("Next");
                await Task.Delay(210);
            }
            Check(!Find<TextBlock>("SceneCode").Text.Contains("AUTO"),"Fixed selection marker");
            Click("Prefs");
            Choose(0);
            Click("SaveButton");
            Check(Find<TextBlock>("SceneCode").Text.Contains("AUTO"),"Automatic marker updates without changing art");
            Click("Prefs");
            Find<TextBox>("Work").Text="0";
            Click("SaveButton");
            Check(Find<TextBlock>("Error").Text.Length>0,"Reject zero");
            Find<TextBox>("Work").Text="120";
            Find<CheckBox>("Quiet").IsChecked=true;
            Click("SaveButton");
            Check(Find<ClockFace>("Clock").Text=="120:00","120 minutes");
            Capture("wide");
            window.Aim(new Point(0,0));
            Check(!window.Animating,"Reduce motion suppresses tilt");
            Click("Audio");
            Click("ShortTab");
            Check(Find<TextBlock>("SceneName").Text=="Lime Cream","Short break picture");
            Click("LongTab");
            Check(Find<TextBlock>("SceneName").Text=="Encore","Long break picture");
            Click("FocusTab");
            for(int i=0;i<5;i++){
                Click("Next");
                await Task.Delay(35);
                Capture("scene"+i);
            }
            Click("Play");
            Click("ResetButton");
            Check(Find<Border>("DiscardPanel").IsVisible,"Guard active interval");
            Capture("discard");
            var keep=Find<Button>("KeepTime");
            var discard=Find<Button>("DiscardTime");
            Check(keep.Style==Find<Button>("Play").Style && discard.Style==keep.Style &&
                keep.ActualHeight==discard.ActualHeight && keep.ActualHeight>=56,"Start and confirmation buttons share full-height capsules");
            KeyPress(Key.Escape);
            Check(Find<TextBlock>("ActionName").Text=="Pause","Keep active timer on escape");
            Click("Shrink");
            Click("MiniPin");
            Check(window.Topmost,"Mini pin");
            await Task.Delay(1160);
            Capture("mini");
            Check(Find<ClockFace>("MiniClock").Text=="119:59","Mini keeps counting");
            Click("MiniPlay");
            Check(Find<TextBlock>("ActionName").Text=="Resume","Mini pause");
            Click("MiniPlay");
            window.Close();
            var saved=StateStore.Load(file,out var warning);
            Check(warning==null && saved.Mode==Mode.Paused && saved.Settings.Compact && !saved.Settings.Sound && saved.Settings.Pinned,"Snapshot on close");
            var clock=new TimerState();
            for (int i=0;i<4;i++){
                clock.Start(0);clock.Tick(1500000,DateTime.Today);
                if(i<3)clock.Select(Phase.Focus);
            }
            StateStore.Save(file,clock);
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false,Left=-10000,Top=-10000};
            window.Show();
            await Task.Delay(160);
            Capture("encore");
            Themed(5);
            Check(Find<TextBlock>("SetCount").Text=="4 / 4","Earned encore");
            window.Close();
            var state = new TimerState();
            state.Apply(state.Settings with {Sound=false,FocusMinutes=1});
            state.Start(0);
            state.Tick(59100,DateTime.Now);
            StateStore.Save(file,state);
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,ShowInTaskbar=false,Left=-10000,Top=-10000};
            window.Show();
            await Task.Delay(120);
            Check(Find<TextBlock>("ActionName").Text=="Resume","Reopen paused");
            Click("Play");
            window.WindowState=WindowState.Minimized;
            await Task.Delay(1320);
            window.WindowState=WindowState.Normal;
            await Task.Delay(300);
            Check(Find<TextBlock>("SetCount").Text=="1 / 4" && Find<ClockFace>("Clock").Text=="05:00","Minimized completion once");
            Capture("rest");
            Themed(1);
            Click("Skip");
            Check(Find<ClockFace>("Clock").Text=="01:00","Skip break");
            Click("ResetButton");
            Check(Find<TextBlock>("SetCount").Text=="1 / 4","Reset preserves count");
            Click("Play");
            Click("Skip");
            Click("DiscardTime");
            Check(Find<ClockFace>("Clock").Text=="05:00" && Find<TextBlock>("SetCount").Text=="1 / 4","Discard awards no credit");
            window.Close();

            // Check real mouse registration on a separate, isolated profile window.
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,Left=-10000,Top=-10000};
            app.MainWindow=window;
            window.Show();
            await Task.Delay(125);
            Check(!window.DesktopListening,"Desktop effects disabled by default");
            Click("Prefs");
            Click("EffectsPage");
            Find<CheckBox>("DesktopFX").IsChecked=true;
            Find<CheckBox>("Pan").IsChecked=false;
            Find<TextBox>("Cheer").Text="Great work!";
            var swatches=Find<System.Windows.Controls.Primitives.UniformGrid>("ColorsRow");
            ((Button)swatches.Children[5]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture("effects-custom");
            Click("SaveButton");
            window.Aim(new Point(0,0));
            Check(await window.PendingSave,"Preferences save finished");
            var personalized=StateStore.Load(file,out _).Settings;
            Check(!window.Animating && personalized.DisablePan && !personalized.DisableSparkles && personalized.SparkColor==5 && personalized.CheerText=="Great work!","Custom cheer and rose with panning off");
            Check(window.DesktopListening==SystemParameters.ClientAreaAnimation,"Desktop mouse registration follows system preference");
            window.HandlePointer(new Point(-9600,-9800),true);
            Check(app.Windows.OfType<EffectWindow>().Any(e=>e.IsVisible)==SystemParameters.ClientAreaAnimation,"Click sparkles independent of pan");
            Click("Prefs");
            Click("EffectsPage");
            Check(Find<TextBox>("Cheer").Text=="Great work!","Cheer persisted");
            Find<CheckBox>("Sparkles").IsChecked=false;
            Click("SaveButton");
            window.HandlePointer(new Point(-9600,-9800),true);
            Check(!window.DesktopListening && !app.Windows.OfType<EffectWindow>().Any(),"No overlays and no listener with both effects off");
            Click("Prefs");
            Find<CheckBox>("DesktopFX").IsChecked=false;
            Click("SaveButton");
            Check(!window.DesktopListening && !app.Windows.OfType<EffectWindow>().Any(),"Opt-out removes registration and overlays");
            window.Close();
            Check(StateStore.Load(file,out _).Settings.PlayerEffectsOnly,"In-player-only selection survives closing");

            var isolated=new TimerState();
            isolated.Apply(isolated.Settings with { PlayerEffectsOnly=true, Sound=false });
            StateStore.Save(file,isolated);
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,Left=20,Top=50};
            app.MainWindow=window;
            window.Show();
            await Task.Delay(125);
            Check(!app.Windows.OfType<IntervalOverlay>().Any(),"No overlay at launch");
            Click("Play");
            var hud=app.Windows.OfType<IntervalOverlay>().Single();
            await Task.Delay(225);
            Check(hud.IsVisible && hud.Announcing && hud.Message.Text=="Focus started" && hud.InitialTime.Text=="25:00","Start banner");
            Check((Style(new WindowInteropHelper(hud).Handle,-20)&bits)==bits && !hud.IsActive &&
                !hud.ShowInTaskbar && hud.Topmost,"Banner is topmost, click-through and nonactivating");
            var workArea=SystemParameters.WorkArea;
            Rect ScreenRect()=>new(hud.Left,hud.Top,hud.ActualWidth,hud.ActualHeight);
            var cue=ScreenRect();
            Console.WriteLine("Cue bounds "+cue+" Work area "+workArea);
            Check(Math.Abs(cue.X+cue.Width/2-workArea.X-workArea.Width/2)<3 &&
                Math.Abs(cue.Y+cue.Height/2-workArea.Y-workArea.Height/2)<3,"Start cue centered");
            Render((FrameworkElement)hud.Content,"start-cue",1.5);
            window.Left=workArea.Right-window.Width;
            Click("ResetButton");
            Capture("discard-midnight",1.25);
            Click("KeepTime");
            window.WindowState=WindowState.Minimized;
            await Task.Delay(1550);
            var clockBox=ScreenRect();
            Console.WriteLine("Countdown bounds "+clockBox);
            Check(hud.IsVisible && !hud.Announcing && hud.Digits.Text==Find<ClockFace>("Clock").Text &&
                hud.Digits.Text!="25:00" && workArea.Contains(clockBox) && Math.Abs(clockBox.Right-workArea.Right+18)<4,
                "Live top-right counter while minimized");
            Render((FrameworkElement)hud.Content,"countdown",1.5);
            window.WindowState=WindowState.Normal;
            Click("Play");
            Check(!hud.IsVisible,"Pause hides countdown");
            Click("Shrink");
            Click("MiniPlay");
            Check(hud.IsVisible && hud.Message.Text=="Focus resumed","Resume from mini player");
            Click("MiniPlay");
            await Task.Delay(1630);
            Check(!hud.IsVisible && !hud.Announcing,"A cancelled banner cannot reopen the countdown");
            KeyPress(Key.Escape);
            Click("Prefs");
            Click("EffectsPage");
            Find<CheckBox>("StartCue").IsChecked=false;
            Find<CheckBox>("Quiet").IsChecked=true;
            Click("SaveButton");
            Click("Play");
            Check(!hud.Announcing && hud.IsVisible,"Countdown alone works with reduced motion");
            Click("Skip");
            Click("DiscardTime");
            Check(!hud.IsVisible,"Discard dismisses the overlay");
            Click("Play");
            Check(hud.IsVisible && hud.Label.Text=="Short break" && hud.Digits.Text=="05:00","Break time and phase");
            Render((FrameworkElement)hud.Content,"countdown-break",1.5);
            Click("Prefs");
            Click("EffectsPage");
            Find<CheckBox>("ShowCountdown").IsChecked=false;
            Click("SaveButton");
            Check(!hud.IsVisible,"Countdown preference takes effect immediately");
            Click("Play");
            Click("Play");
            Check(!hud.IsVisible,"Start with both overlay preferences off");
            Click("Prefs");
            Click("EffectsPage");
            Find<CheckBox>("StartCue").IsChecked=true;
            Click("SaveButton");
            Click("Play");
            Click("Play");
            Check(hud.IsVisible && hud.Announcing && hud.Badge.Opacity==1,"Still banner during reduced motion");
            await Task.Delay(1710);
            Check(!hud.IsVisible,"Banner only retires");
            window.Close();
            Check(!app.Windows.OfType<IntervalOverlay>().Any() && StateStore.Load(file,out _).Settings.HideCountdown,
                "Close removes the interval window and preserves the preference");
            Check(IntervalOverlay.Position(new Rect(-1600,0,1600,900),new Rect(-400,0,400,500),new Size(200,65),18,false)
                ==new Point(-1582,18),"Player overlap moves countdown to left corner on a secondary monitor");

            isolated.Apply(isolated.Settings with {FocusMinutes=120,ReducedMotion=true});
            StateStore.Save(file,isolated);
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,Left=20,Top=50};
            app.MainWindow=window;
            window.Show();
            await Task.Delay(100);
            Click("Play");
            hud=app.Windows.OfType<IntervalOverlay>().Single();
            Check(hud.InitialTime.Text=="120:00" && hud.InitialTime.ActualWidth>90,"Three-digit minute banner");
            if(SystemParameters.VirtualScreenLeft < -900)
            {
                window.Left=SystemParameters.VirtualScreenLeft+24;
                await Task.Delay(2100);
                Check(hud.IsVisible && !hud.Announcing && hud.Left+hud.ActualWidth<=0 && hud.Digits.Text.Length==6,
                    "Counter follows player to left-hand monitor");
                Render((FrameworkElement)hud.Content,"countdown-wide",1.5);
            }
            window.Close();
            Check(!app.Windows.OfType<IntervalOverlay>().Any(),"Closing a running timer retires the overlay");

            isolated.Select(Phase.ShortBreak);
            isolated.Start(0);
            isolated.Tick(298700,DateTime.Now);
            StateStore.Save(file,isolated);
            window=new MainWindow(file){WindowStartupLocation=WindowStartupLocation.Manual,ShowActivated=false,Left=20,Top=50};
            app.MainWindow=window;
            window.Show();
            await Task.Delay(100);
            Click("Play");
            hud=app.Windows.OfType<IntervalOverlay>().Single();
            Click("ResetButton");
            await Task.Delay(1890);
            Check(!hud.IsVisible && !hud.Announcing && !Find<Border>("DiscardPanel").IsVisible &&
                Find<ClockFace>("Clock").Text=="120:00","Natural expiry dismisses banner and pending discard");
            window.Close();
          }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
          finally{
            app.Shutdown(Environment.ExitCode);
          }
        };
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        app.Run(window);
    }
}
