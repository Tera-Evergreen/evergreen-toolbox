using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Focus39;

public partial class MainWindow
{
    void CommitAction(string message="",Mode? startingFrom=null)
    {
        Notice.Text=message;
        Checkpoint();
        Refresh(startingFrom);
    }

    void ToggleRun(object sender,RoutedEventArgs e)
    {
        if(Editing || Confirming || Reconcile()) return;
        var before=timer.Mode;
        if(before==Mode.Running) timer.Pause(Environment.TickCount64);
        else timer.Start(Environment.TickCount64);
        CommitAction(startingFrom:before==Mode.Running ? null : before);
    }

    bool Confirming => DiscardPanel.IsVisible;
    Phase? pending;
    bool RequestDiscard(Phase? next)
    {
        if(timer.Mode==Mode.Ready)return true;
        pending=next;
        DiscardPanel.Visibility=Visibility.Visible;
        Player.Visibility=Visibility.Hidden;
        Player.IsEnabled=Prefs.IsEnabled=Shrink.IsEnabled=false;
        KeepTime.Focus();
        return false;
    }
    void CancelDiscard(object sender,RoutedEventArgs e)
    {
        DiscardPanel.Visibility=Visibility.Collapsed;
        pending=null;
        Player.Visibility=Visibility.Visible;
        Player.IsEnabled=Prefs.IsEnabled=Shrink.IsEnabled=true;
        Play.Focus();
    }
    void ConfirmDiscard(object sender,RoutedEventArgs e)
    {
        if(!Confirming || Reconcile())return;
        var next=pending;
        CancelDiscard(sender,e);
        if(next.HasValue)timer.Select(next.Value);
        else timer.Reset();
        CommitAction();
    }

    void ResetPhase(object sender,RoutedEventArgs e)
    {
        if(Reconcile() || !RequestDiscard(null)) return;
        timer.Reset();
        CommitAction();
    }

    void ChangePhase(Phase phase)
    {
        if(Reconcile() || phase==timer.Phase || !RequestDiscard(phase)) return;
        timer.Select(phase);
        CommitAction();
    }
    void SwitchPhase(object sender,RoutedEventArgs e) => ChangePhase((Phase)Array.IndexOf(tabs,sender));
    void SkipPhase(object sender,RoutedEventArgs e) => ChangePhase(timer.Phase==Phase.Focus?Phase.ShortBreak:Phase.Focus);
    void ChangeSettings(Preferences next)
    {
        Reconcile();
        timer.Apply(next);
        CommitAction(Notice.Text);
    }
    void ToggleSound(object sender,RoutedEventArgs e)
    {
        ChangeSettings(Options with { Sound=!Options.Sound });
        if(!Options.Sound) chime?.Stop();
    }
    void TogglePin(object sender,RoutedEventArgs e) => ChangeSettings(Options with {Pinned=!Options.Pinned});
    void ChangeScene(object sender,RoutedEventArgs e)
    {
        int scene=(shownScene-1+(sender==Next?1:4))%5+1;
        if(Editing) return;
        ChangeSettings(Options with {Scene=scene});
    }
    void ToggleMini(object sender,RoutedEventArgs e)
    {
        if(Editing || Confirming) return;
        ChangeSettings(Options with {Compact=!Options.Compact});
        SetLayout(true);
        (Options.Compact?MiniPlay:Play).Focus();
    }

    void SetLayout(bool keepCenter)
    {
        var work=SystemParameters.WorkArea;
        double cx=Left+Width/2, cy=Top+Height/2;
        if(keepCenter && handle!=IntPtr.Zero && GetWindowRect(handle,out var pos))
        {
            var center=new ScreenPoint{X=(pos.Left+pos.Right)/2,Y=(pos.Top+pos.Bottom)/2};
            var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(this);
            var bounds=MonitorBounds(center);
            work=new Rect(bounds.X/dpi.DpiScaleX,bounds.Y/dpi.DpiScaleY,bounds.Width/dpi.DpiScaleX,bounds.Height/dpi.DpiScaleY);
            cx=center.X/dpi.DpiScaleX;
            cy=center.Y/dpi.DpiScaleY;
        }
        bool mini=Options.Compact;
        Full.Visibility=mini?Visibility.Collapsed:Visibility.Visible;
        Mini.Visibility=mini?Visibility.Visible:Visibility.Collapsed;
        Root.Width=mini?352:842;
        Root.Height=mini?76:524;
        Stage.Width=Root.Width+32;
        Stage.Height=Root.Height+36;
        var radius=mini?38:32;
        Rim.CornerRadius=Edge.CornerRadius=Sole.CornerRadius=new CornerRadius(radius);
        Root.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,Root.Width,Root.Height),radius,radius);
        var scale=Math.Min(1,Math.Min(work.Width/Stage.Width,work.Height/Stage.Height));
        Width=Stage.Width*scale;
        Height=Stage.Height*scale;
        if(keepCenter)
        {
            Left=Math.Clamp(cx-Width/2,work.Left,Math.Max(work.Left,work.Right-Width));
            Top=Math.Clamp(cy-Height/2,work.Top,Math.Max(work.Top,work.Bottom-Height));
        }
    }

    int choice;
    void BuildGallery()
    {
        for (int i=0;i<Names.Length;i++)
        {
            var b=new Button { Tag=i, Content=i==0?"Automatic":Names[i], FontSize=13,
                Margin=new Thickness(0,2,5,2), Padding=new Thickness(4,7,4,7),
                ToolTip=i==0?"Match artwork to each interval":Names[i]};
            b.Click+=(_,_)=>SelectArt((int)b.Tag);
            Gallery.Children.Add(b);
        }
    }
    void SelectArt(int id)
    {
        choice=id;
        ShowScene();
    }

    void PaintGallery()
    {
        foreach(Button b in Gallery.Children)
        {
            bool on=(int)b.Tag==choice;
            b.Background=on?ThemeBrush("Action"):System.Windows.Media.Brushes.Transparent;
            b.Foreground=ThemeBrush(on?"OnAction":"Dim");
            System.Windows.Automation.AutomationProperties.SetItemStatus(b,on?"Selected":"");
        }
    }

    int colorChoice;
    void SettingsTab(object sender,RoutedEventArgs e) => SwitchSettings(sender==EffectsPage);
    void SwitchSettings(bool effects)
    {
        Timing.Visibility=effects?Visibility.Collapsed:Visibility.Visible;
        Effects.Visibility=effects?Visibility.Visible:Visibility.Collapsed;
        foreach(var b in new[]{TimerPage,EffectsPage})
        {
            bool on=effects==(b==EffectsPage);
            b.Background=on?ThemeBrush("Selected"):System.Windows.Media.Brushes.Transparent;
            b.Foreground=ThemeBrush(on?"Accent":"Dim");
            System.Windows.Automation.AutomationProperties.SetItemStatus(b,on?"Selected":"");
        }
    }
    void PaintColors()
    {
        SwitchSettings(Effects.Visibility==Visibility.Visible);
        string[] labels=["Theme","Lime","Blue","Mint","Violet","Rose"];
        if(ColorsRow.Children.Count==0)
        {
            for(int i=0;i<labels.Length;i++)
            {
                var b=new Button{Tag=i,Content=labels[i],FontSize=13,Margin=new Thickness(1,0,1,0),
                    Padding=new Thickness(1,7,1,7),ToolTip=i==0?"Follow artwork":labels[i]};
                b.Click+=(_,_)=>{ colorChoice=(int)b.Tag; PaintColors(); };
                ColorsRow.Children.Add(b);
            }
        }
        foreach(Button b in ColorsRow.Children)
        {
            int id=(int)b.Tag;
            bool on=id==colorChoice;
            b.Background=on ? (id==0?ThemeBrush("Action"):Festival.Palette(id)[1]) : ThemeBrush("Rail");
            b.Foreground=on ? (id==0?ThemeBrush("OnAction"):System.Windows.Media.Brushes.Black) : ThemeBrush("Dim");
            System.Windows.Automation.AutomationProperties.SetItemStatus(b,on?"Selected":"");
        }
    }
    void ResetMessage(object sender,RoutedEventArgs e) => Cheer.Text=Festival.Message;

    void OpenSettings(object sender,RoutedEventArgs e)
    {
        if(Confirming)return;
        if(Editing) { DismissSettings(sender,e); return; }
        if(Gallery.Children.Count==0) BuildGallery();
        Work.Text=Options.FocusMinutes.ToString();
        Short.Text=Options.ShortMinutes.ToString();
        Long.Text=Options.LongMinutes.ToString();
        colorChoice=Options.SparkColor;
        Cheer.Text=Options.CheerText ?? Festival.Message;
        StartCue.IsChecked=!Options.HideStartCue;
        ShowCountdown.IsChecked=!Options.HideCountdown;
        Pan.IsChecked=!Options.DisablePan;
        Sparkles.IsChecked=!Options.DisableSparkles;
        Effects.Visibility=Visibility.Collapsed;
        PaintColors();
        choice=Options.Scene;
        PaintGallery();
        Quiet.IsChecked=Options.ReducedMotion;
        DesktopFX.IsChecked=!Options.PlayerEffectsOnly;
        Error.Text="";
        Player.Visibility=Visibility.Collapsed;
        SettingsPane.Visibility=Visibility.Visible;
        Shrink.IsEnabled=Previous.IsEnabled=Next.IsEnabled=false;
        Work.Focus(); Work.SelectAll();
    }
    void DismissSettings(object sender,RoutedEventArgs e)
    {
        SettingsPane.Visibility=Visibility.Collapsed;
        Player.Visibility=Visibility.Visible;
        ShowScene();
        Shrink.IsEnabled=Previous.IsEnabled=Next.IsEnabled=true;
        Play.Focus();
    }
    void SaveSettings(object sender,RoutedEventArgs e)
    {
        if(!int.TryParse(Work.Text,out int focus)||focus is <1 or >120 ||
           !int.TryParse(Short.Text,out int shortRest)||shortRest is <1 or >60 ||
           !int.TryParse(Long.Text,out int longRest)||longRest is <1 or >60)
        {
            SwitchSettings(false);
            Error.Text="Choose 1–120 minutes for focus and 1–60 for breaks.";
            return;
        }
        string message=Festival.Sanitize(Cheer.Text);
        ChangeSettings(Options with {HideStartCue=StartCue.IsChecked!=true,HideCountdown=ShowCountdown.IsChecked!=true,
            DisablePan=Pan.IsChecked!=true,DisableSparkles=Sparkles.IsChecked!=true,
            SparkColor=colorChoice,CheerText=message==Festival.Message?null:message,FocusMinutes=focus, ShortMinutes=shortRest, LongMinutes=longRest,
            Scene=choice, ReducedMotion=Quiet.IsChecked==true, PlayerEffectsOnly=DesktopFX.IsChecked!=true});
        ConfigureMotion();
        DismissSettings(sender,e);
    }
    void Shortcut(object sender,KeyEventArgs e)
    {
        if(e.IsRepeat && e.Key==Key.Space) { e.Handled=true; return; }
        if(e.Key==Key.Escape && Confirming)CancelDiscard(sender,e);
        else if(e.Key==Key.Escape && Editing) DismissSettings(sender,e);
        else if(e.Key==Key.Escape && Options.Compact) ToggleMini(sender,e);
        else if(e.Key==Key.M && Keyboard.Modifiers==ModifierKeys.Control) ToggleMini(sender,e);
        else if(e.Key==Key.OemComma && Keyboard.Modifiers==ModifierKeys.Control && !Options.Compact) OpenSettings(sender,e);
        else if(e.Key==Key.Space && !Editing && (Keyboard.FocusedElement is not Button || Keyboard.Modifiers==ModifierKeys.Control)) ToggleRun(sender,e);
        else return;
        e.Handled=true;
    }

    void Minimize(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void Exit(object sender,RoutedEventArgs e)=>Close();
}
