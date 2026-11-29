namespace MicMute;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "TonorMicMute_SingleInstance", out bool first);
        using var showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, "TonorMicMute_Show");
        if (!first) { showEvt.Set(); return; } // already running: just open its window

        ApplicationConfiguration.Initialize();
        var form = new MainForm(startHidden: args.Contains("--tray"));
        var watcher = new Thread(() =>
        {
            while (showEvt.WaitOne())
            {
                if (form.IsDisposed) break;
                try { form.BeginInvoke(new Action(form.ShowWindow)); } catch { break; }
            }
        }) { IsBackground = true };
        watcher.Start();
        Application.Run(form);
    }
}
