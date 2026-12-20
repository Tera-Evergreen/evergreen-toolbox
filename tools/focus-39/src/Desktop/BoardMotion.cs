using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace Focus39;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)]
    struct ScreenPoint { public int X,Y; public readonly Point Point => new(X,Y); }
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorData { public int Size; public Bounds Screen,Work; public uint Flags; }

    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input,uint command,IntPtr data,ref uint size,uint headerSize);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out ScreenPoint screen);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Bounds rect);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(ScreenPoint point,uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorData info);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);

    readonly DispatcherTimer frames=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(24)};
    bool dragging, listening, attached;
    long lastMotion, previousFrame, landing;
    Point pickedAt, previousCursor;
    Vector offset, lean, target, inertia;
    IntPtr handle, buffer;
    HwndSource? source;
    bool EffectsAllowed => !Options.ReducedMotion && SystemParameters.ClientAreaAnimation;
    bool MotionAllowed => EffectsAllowed && !Options.DisablePan;
    bool Interactive => Environment.GetEnvironmentVariable("FOCUS39_BENCHMARK")!="1"
        && Application.Current?.MainWindow==this && ShowInTaskbar;

    static Rect MonitorBounds(ScreenPoint cursor,bool fullScreen=false)
    {
        var info=new MonitorData{Size=Marshal.SizeOf<MonitorData>()};
        if(!GetMonitorInfo(MonitorFromPoint(cursor,2),ref info)) return SystemParameters.WorkArea;
        var b=fullScreen?info.Screen:info.Work;
        return new Rect(b.Left,b.Top,b.Right-b.Left,b.Bottom-b.Top);
    }

    void AttachMotion()
    {
        if(attached)return;
        attached=true;
        handle=new WindowInteropHelper(this).Handle;
        source=HwndSource.FromHwnd(handle);
        frames.Tick+=AnimateBoard;
        SystemParameters.StaticPropertyChanged+=AnimationPreference;
        ConfigureMotion();
    }
    void AnimationPreference(object? sender, PropertyChangedEventArgs e)
    {
        if(e.PropertyName==nameof(SystemParameters.ClientAreaAnimation)) ConfigureMotion();
    }

    internal bool DesktopListening => listening;
    void ConfigureMotion()
    {
        bool enable=Interactive && !Options.PlayerEffectsOnly && EffectsAllowed && (!Options.DisablePan || !Options.DisableSparkles);
        if(enable!=listening && source!=null)
        {
            // Generic desktop mouse only. Receive copies without blocking normal delivery.
            var device=new Device{Page=1,Usage=2,Flags=enable?0x100u:1u,Target=enable?handle:IntPtr.Zero};
            if(enable)
            {
                listening=RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>());
                if(listening)
                {
                    buffer=Marshal.AllocHGlobal(64);
                    source.AddHook(MousePacket);
                }
                else Notice.Text="Desktop effects unavailable. Player effects still work.";
            }
            else
            {
                RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>());
                source.RemoveHook(MousePacket);
                Marshal.FreeHGlobal(buffer);
                buffer=IntPtr.Zero;
                listening=false;
            }
        }
        ResetPose();
        ClearOverlays();
    }

    void StopMotion()
    {
        SystemParameters.StaticPropertyChanged-=AnimationPreference;
        handle=IntPtr.Zero;
        if(listening)
        {
            var device=new Device{Page=1,Usage=2,Flags=1};
            RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf<Device>());
            if(source is {IsDisposed:false})source.RemoveHook(MousePacket);
            listening=false;
            Marshal.FreeHGlobal(buffer);
            buffer=IntPtr.Zero;
        }
        frames.Stop();
        ClearOverlays();
    }

    IntPtr MousePacket(IntPtr hwnd,int msg,IntPtr w,IntPtr data,ref bool handled)
    {
        if(msg!=0xff || !listening) return IntPtr.Zero;
        uint header=(uint)(8+2*IntPtr.Size), bytes=64;
        uint read=GetRawInputData(data,0x10000003,buffer,ref bytes,header);
        if(read==uint.MaxValue || read<header+8 || Marshal.ReadInt32(buffer)!=0) return IntPtr.Zero;
        // Down flags only. No key data, device ID, application identity or input history.
        bool click=(Marshal.ReadInt16(buffer,(int)header+4)&0x15)!=0;
        long now=Environment.TickCount64;
        if(Options.DisablePan && (!click || Options.DisableSparkles))return IntPtr.Zero;
        if(!click && (now-lastMotion<24 || dragging || WindowState==WindowState.Minimized))return IntPtr.Zero;
        if(!GetCursorPos(out var cursor))return IntPtr.Zero;
        lastMotion=now;
        HandlePointer(cursor.Point,click);
        return IntPtr.Zero;
    }

    internal void HandlePointer(Point point,bool click)
    {
        if(click)Spark(point);
        if(!dragging && WindowState!=WindowState.Minimized)Aim(PointFromScreen(point));
    }

    internal bool Animating => frames.IsEnabled;
    internal void Aim(Point p)
    {
        if(!MotionAllowed)return;
        var next=new Vector(Math.Clamp(2*p.X/Width-1,-1,1),Math.Clamp(2*p.Y/Height-1,-1,1));
        if((next-target).LengthSquared<.00015)return;
        target=next;
        WakeFrames();
    }
    void PointerLeft(object sender,MouseEventArgs e)
    {
        if(listening || dragging || !MotionAllowed)return;
        target=default;
        WakeFrames();
    }

    void LocalClick(object sender,MouseButtonEventArgs e)
    {
        if(!listening && EffectsAllowed && Interactive) Spark(PointToScreen(e.GetPosition(this)));
    }

    void Drag(object sender,MouseButtonEventArgs e)
    {
        if(e.Handled || e.LeftButton!=MouseButtonState.Pressed || handle==IntPtr.Zero)return;
        for(var node=e.OriginalSource as DependencyObject;node!=null && node!=Root;)
        {
            if(node is ButtonBase or TextBoxBase or ScrollBar)return;
            node=node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
        }
        if(!GetCursorPos(out var cursor)||!GetWindowRect(handle,out var box))return;
        pickedAt=previousCursor=cursor.Point;
        offset=pickedAt-new Point(box.Left,box.Top);
        CaptureMouse();
        e.Handled=true;
    }

    void PointerMoved(object sender,MouseEventArgs e)
    {
        if(!IsMouseCaptured)
        {
            if(!listening) Aim(e.GetPosition(this));
            return;
        }
        if(e.LeftButton!=MouseButtonState.Pressed){ReleaseMouseCapture();return;}
        if(!GetCursorPos(out var cursor)||!GetWindowRect(handle,out var box))return;
        var p=cursor.Point;
        if(!dragging && (p-pickedAt).LengthSquared<9)return;
        dragging=true;
        var work=MonitorBounds(cursor);
        var point=Constrain(p-offset,new Size(box.Right-box.Left,box.Bottom-box.Top),work);
        SetWindowPos(handle,IntPtr.Zero,(int)point.X,(int)point.Y,0,0,0x15);
        if(MotionAllowed)
        {
            var delta=p-previousCursor;
            if(delta.LengthSquared>0)
                inertia=new Vector(Math.Clamp(delta.X/24,-1,1),Math.Clamp(delta.Y/24,-1,1));
            WakeFrames();
        }
        previousCursor=p;
    }

    internal static Point Constrain(Point p,Size size,Rect work) => new(
        Math.Clamp(p.X,work.Left,Math.Max(work.Left,work.Right-size.Width)),
        Math.Clamp(p.Y,work.Top,Math.Max(work.Top,work.Bottom-size.Height)));

    void DropBoard(object sender,MouseButtonEventArgs e)
    {
        if(IsMouseCaptured)ReleaseMouseCapture();
    }
    void LostGrip(object sender,MouseEventArgs e)
    {
        if(!dragging || IsMouseCaptured)return;
        dragging=false;
        if(!MotionAllowed)return;
        landing=Environment.TickCount64;
        Aim(e.GetPosition(this));
        WakeFrames();
    }

    void WakeFrames()
    {
        if(frames.IsEnabled)return;
        previousFrame=Environment.TickCount64;
        frames.Start();
    }
    void ResetPose()
    {
        frames.Stop();
        target=lean=inertia=default;
        landing=0;
        ApplyPose(default,default,0,0);
    }
    void AnimateBoard(object? sender,EventArgs e)
    {
        long now=Environment.TickCount64;
        double dt=Math.Clamp((now-previousFrame)*.001,.001,.12);
        previousFrame=now;
        double time=(now-landing)*.001;
        if(time>.56 || dragging)landing=0;
        double bounce=landing==0?0:Math.Exp(-8*time)*Math.Sin(32*time);
        lean+=(target-lean)*(1-Math.Exp(-18*dt));
        inertia*=Math.Exp(-8*dt);
        bool settled=(target-lean).LengthSquared<.0002 && inertia.LengthSquared<.0002 && landing==0;
        if(settled){lean=target;inertia=default;frames.Stop();}
        ApplyPose(lean,inertia,bounce,dragging?1:0);
    }

    // Orthographic projection of a rigid 3D plane keeps WPF text and hit testing live.
    internal void ApplyPose(Vector look,Vector speed,double bounce,double lift)
    {
        double roll=look.X*.36+speed.X*.95+bounce*.78;
        var rotation=Matrix3D.Identity;
        rotation.Rotate(new Quaternion(new Vector3D(1,0,0),-4*look.Y-6*speed.Y+8*bounce));
        rotation.Rotate(new Quaternion(new Vector3D(0,1,0),5*look.X+7*speed.X-4*bounce));
        rotation.Rotate(new Quaternion(new Vector3D(0,0,1),roll));
        double size=1+lift*.006-bounce*.008;
        Pose.Matrix=new Matrix(rotation.M11*size,rotation.M12*size,rotation.M21*size,rotation.M22*size,
            look.X*2-speed.X*2,look.Y*1.6+3*bounce-2*lift);
        Depth.X=-look.X*2-speed.X;
        Depth.Y=5-look.Y*1.5+lift-bounce*2;
        Shade.X=Depth.X*1.5;
        Shade.Y=Depth.Y+4+lift*2;
        Shine.Center=Shine.GradientOrigin=new Point(.5-look.X*.42,.18-look.Y*.32);
    }
}
