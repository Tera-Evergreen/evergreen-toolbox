using System.IO;
using System.Windows;

namespace Focus39;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        bool measuring=Environment.GetEnvironmentVariable("FOCUS39_BENCHMARK")=="1";
        string key = @"Local\Focus39_Chibi_53BA90"+(measuring?"_measure":"");
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, key, out bool first);
        if (!first) { signal.Set(); return; }

        var app = new Application();
        string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Focus39Chibi", "timer.json");
        if (measuring) profile=Path.Combine(Path.GetTempPath(),"Focus39-Bench-"+Guid.NewGuid()+".json");
        var window = new MainWindow(profile);
        if (measuring)
        {
            window.WindowStartupLocation=WindowStartupLocation.Manual;
            window.Left=window.Top=-10000;
            window.ShowActivated=false;
            window.ContentRendered+=(_,_)=> {
                if(EventWaitHandle.TryOpenExisting(@"Local\Focus39_Measured",out var ready))
                    using(ready) ready.Set();
            };
        }
        var wait = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) =>
            window.Dispatcher.BeginInvoke(new Action(() => {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            })), null, Timeout.Infinite, false);
        app.Run(window);
        wait.Unregister(null);
        if (measuring)
        {
            File.Delete(profile);
            File.Delete(profile+".bak");
        }
    }
}
