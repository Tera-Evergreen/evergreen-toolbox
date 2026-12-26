using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Focus39;

// Interactive diagnostic. Measures WPF updates, not physical display scanout.
// No desktop listener or real save. Run with --motion [--software].
internal static class MotionBench
{
    internal static void Run(string[] args, string dest)
    {
        if(args.Contains("--software")) RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        var app=new Application();
        string profile="motion.json";
        var w=new MainWindow(Path.Combine(dest,profile)) {
            ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,
            Left=15,Top=25
        };
        w.ContentRendered+=async (_,_)=>{
            try
            {
                var dpi=VisualTreeHelper.GetDpi(w);
                Console.WriteLine($"mode={RenderOptions.ProcessRenderMode} WPF tier={RenderCapability.Tier>>16} DPI={dpi.PixelsPerInchX} motion={SystemParameters.ClientAreaAnimation}");
                var pose=((Grid)w.FindName("Board")).RenderTransform;
                var clock=Stopwatch.StartNew();
                var times=new List<double>();
                void Record(object? sender,EventArgs e)
                {
                    double now=clock.Elapsed.TotalMilliseconds;
                    if(times.Count==0 || now-times[^1]>.5)times.Add(now);
                }
                void Report(string name,double[] ms)
                {
                    Array.Sort(ms);
                    double P(double p)=>ms[(int)Math.Ceiling(p*ms.Length)-1];
                    if(ms.Length>30) Console.WriteLine(string.Join(", ",ms.GroupBy(t=>(int)Math.Round(t/4)*4).Select(g=>$"{g.Key}ms={g.Count()}")));
                    Console.WriteLine($"{name} n={ms.Length} avg={ms.Average():F1} median={P(.5):F1} p95={P(.95):F1} max={ms[^1]:F1} ms");
                }
                using var process=Process.GetCurrentProcess();
                var before=TimeSpan.Zero;
                long allocated=0;
                void Begin()
                {
                    times.Clear();
                    allocated=GC.GetTotalAllocatedBytes();
                    before=process.TotalProcessorTime;
                    clock.Restart();
                }
                void End(string name)
                {
                    var cpu=process.TotalProcessorTime-before;
                    double sec=clock.Elapsed.TotalSeconds;
                    double mb=(GC.GetTotalAllocatedBytes()-allocated)/1048576.0;
                    if(times.Count>1) Report(name,times.Zip(times.Skip(1),(a,b)=>b-a).ToArray());
                    Console.WriteLine($"{name} updates/s={times.Count/sec:F1} CPU ms/s={cpu.TotalMilliseconds/sec:F0} allocated MiB/s={mb/sec:F1}");
                }
                await Task.Delay(500);
                void Press(string name)=>((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                foreach(string b in new[]{"Play","Next"})
                {
                    var cost=new List<double>();
                    for(int i=0;i<10;i++)
                    {
                        long start=Stopwatch.GetTimestamp();
                        Press(b);
                        cost.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                        await Task.Delay(60);
                    }
                    Report(b,cost.ToArray());
                }
                await Task.Delay(350);
                pose.Changed+=Record;
                Begin();
                while(clock.Elapsed.TotalSeconds<3)
                {
                    double t=clock.Elapsed.TotalSeconds;
                    w.Aim(new Point(w.Width*(.5+.47*Math.Sin(5*t)),w.Height*(.5+.42*Math.Cos(4*t))));
                    await Task.Delay(8);
                }
                End("Tilt");
                pose.Changed-=Record;
                await Task.Delay(550);
                Console.WriteLine($"Resting={!w.Animating}");
                var work=SystemParameters.WorkArea;
                var area=new Rect(work.X*dpi.DpiScaleX,work.Y*dpi.DpiScaleY,work.Width*dpi.DpiScaleX,work.Height*dpi.DpiScaleY);
                Begin();
                while(clock.Elapsed.TotalSeconds<1.2)
                {
                    double u=clock.Elapsed.TotalSeconds/1.2;
                    w.MoveBoardTo(new Point(area.Left+30+Math.Round(350*u),area.Top+30+Math.Round(85*Math.Sin(u*Math.PI))),area);
                    await Task.Delay(9);
                }
                var beforeDrop=pose.Value;
                w.ReleaseBoard(new Point(w.Width/2,w.Height/2));
                Console.WriteLine($"No release snap={pose.Value==beforeDrop}");
                clock.Restart();
                while(w.Animating && clock.ElapsedMilliseconds<1200) await Task.Delay(10);
                Console.WriteLine($"Landing settled in {clock.ElapsedMilliseconds} ms; resting={!w.Animating}");
                var cheer=new EffectWindow(true);
                var art=(Festival)((Viewbox)cheer.Content).Child;
                var screen=SystemParameters.WorkArea;
                var center=new Point((screen.Left+screen.Width/2)*dpi.DpiScaleX,(screen.Top+screen.Height/2)*dpi.DpiScaleY);
                var bounds=new Size(screen.Width*dpi.DpiScaleX,screen.Height*dpi.DpiScaleY);
                cheer.PlayAt(center,1,true,bounds);
                Begin();
                art.LayoutUpdated+=Record;
                await Task.Delay(3900);
                art.LayoutUpdated-=Record;
                End("Popup");
                await Task.Delay(450);
                Console.WriteLine($"Expired={!cheer.IsVisible}");
                cheer.Close();
                w.Close();

            }
            catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(1);}
        };
        Environment.ExitCode=app.Run(w);
    }
}
