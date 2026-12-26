using System;
using System.Windows;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Checks")]
class App : Application
{
    public static bool Smoke;
    [STAThread]
    static int Main(string[] args)
    {
        Smoke = Array.Exists(args, x => x == "--smoke");
        var app = new App();
        var w = new MainWindow();
        if (Smoke) { w.ShowActivated = false; w.Opacity = 0; w.ShowInTaskbar = false; w.ContentRendered += async (_, _) => { if (Array.Exists(args, x => x == "--idle")) await System.Threading.Tasks.Task.Delay(12000); w.Close(); }; }
        return app.Run(w);
    }
}
