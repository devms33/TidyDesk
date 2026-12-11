using System.Windows;

namespace TiroirsSpike;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? benchArg = e.Args.FirstOrDefault(a =>
            a.Equals("--bench", StringComparison.OrdinalIgnoreCase) ||
            a.StartsWith("--bench=", StringComparison.OrdinalIgnoreCase));

        Window window;

        if (benchArg is not null)
        {
            string mode = benchArg.Contains('=')
                ? benchArg[(benchArg.IndexOf('=') + 1)..]
                : "full";

            window = new BenchWindow(mode);
        }
        else
        {
            window = new MainWindow();
        }

        window.Show();
    }
}
