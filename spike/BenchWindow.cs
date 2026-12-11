using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TiroirsSpike;

/// <summary>
/// Banc de mesure mémoire. Compare les architectures possibles au lieu de deviner.
/// Modes : full · small · opaque · icons-a · icons-b · icons-c
/// </summary>
public class BenchWindow : Window
{
    private readonly string _mode;
    private readonly Canvas _root = new();
    private readonly List<string> _lines = new();
    private readonly List<Window> _extraWindows = new();

    public BenchWindow(string mode = "full")
    {
        _mode = mode;

        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;

        bool fullscreen = _mode is "full" or "opaque";

        Width = fullscreen ? SystemParameters.PrimaryScreenWidth : 552;
        Height = fullscreen ? SystemParameters.PrimaryScreenHeight : 320;

        if (_mode == "opaque")
        {
            Background = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x22));
        }
        else
        {
            AllowsTransparency = true;
            Background = Brushes.Transparent;
        }

        Content = _root;
        Loaded += async (_, _) => await RunAsync();
    }

    private async Task RunAsync()
    {
        await Settle();

        if (_mode.StartsWith("icons", StringComparison.Ordinal))
            await RunIconsAsync(_mode);
        else if (_mode == "small")
            await RunSmallAsync();
        else if (_mode == "opaque")
            await RunOpaqueAsync();
        else
            await RunFullAsync();

        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory, $"bench-{_mode}.log"), _lines);
        Application.Current.Shutdown();
    }

    // ------------------------------------------------ icônes : 3 pipelines

    private async Task RunIconsAsync(string mode)
    {
        _root.Children.Add(MakeZone(0));
        await Settle();
        Measure($"{mode} — tiroir vide");

        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string[] files = Directory.EnumerateFiles(desktop).Take(40).ToArray();

        var wrap = new WrapPanel { Width = 520, Margin = new Thickness(16, 40, 0, 0) };
        _root.Children.Add(wrap);

        int loaded = 0;
        foreach (string file in files)
        {
            BitmapSource? icon = mode switch
            {
                "icons-a" => IconExtractor.GetIcon(file, 64, true),
                "icons-b" => IconExtractor.GetIcon(file, 48, false),
                _ => IconExtractor.GetIconOwned(file, 48)
            };

            if (icon is null) continue;

            wrap.Children.Add(new Image
            {
                Source = icon,
                Width = 44,
                Height = 44,
                Margin = new Thickness(6)
            });

            loaded++;

            if (loaded is 10 or 20 or 40)
            {
                await Settle();
                Measure($"{mode} — {loaded} icônes");
            }
        }
    }

    // ------------------------------------------------ autres architectures

    private async Task RunFullAsync()
    {
        Measure("00. fenêtre vide, plein écran transparent");

        var zones = new List<FrameworkElement>();
        for (int i = 0; i < 2; i++)
        {
            var zone = MakeZone(i);
            zones.Add(zone);
            _root.Children.Add(zone);
        }
        await Settle();
        Measure("01. + 2 tiroirs");

        foreach (var zone in zones)
            zone.Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 0, Opacity = 0.55, Color = Colors.Black };

        await Settle();
        Measure("02. + ombre portée");
    }

    private async Task RunOpaqueAsync()
    {
        Measure("00. fenêtre vide, plein écran OPAQUE");

        _root.Children.Add(MakeZone(0));
        await Settle();
        Measure("01. + 1 tiroir");
    }

    private async Task RunSmallAsync()
    {
        Measure("00. 1 petite fenêtre transparente 552x320");

        _root.Children.Add(MakeZone(0));
        await Settle();
        Measure("01. + 1 tiroir dedans");

        foreach (int i in new[] { 1, 2, 3 })
        {
            Window w = MakeSmallWindow(i);
            _extraWindows.Add(w);
            w.Show();
            await Settle();
            Measure($"0{i + 1}. + fenêtre n°{i + 1}");
        }
    }

    private static Window MakeSmallWindow(int index)
    {
        var canvas = new Canvas();
        canvas.Children.Add(MakeZone(index));

        return new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 80 + index * 40,
            Top = 200 + index * 40,
            Width = 552,
            Height = 320,
            Content = canvas
        };
    }

    // ------------------------------------------------ outils

    private static async Task Settle()
    {
        await Task.Delay(400);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        await Task.Delay(400);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await Task.Delay(300);
    }

    private void Measure(string label)
    {
        using var p = Process.GetCurrentProcess();
        p.Refresh();

        double workingMb = p.WorkingSet64 / 1024.0 / 1024.0;
        double privateMb = p.PrivateMemorySize64 / 1024.0 / 1024.0;
        double managedMb = GC.GetTotalMemory(false) / 1024.0 / 1024.0;

        _lines.Add($"{label,-46} WS {workingMb,6:0.0} Mo | Privé {privateMb,6:0.0} Mo | Managed {managedMb,5:0.0} Mo");
    }

    private static FrameworkElement MakeZone(int index)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = index == 0 ? "DÉVELOPPEMENT" : $"TIROIR {index + 1}",
            Foreground = Brushes.White,
            FontSize = 12,
            Margin = new Thickness(16, 12, 16, 10)
        });

        var border = new Border
        {
            Width = 552,
            Height = 260,
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x18, 0x18, 0x22)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x89, 0xB4, 0xFA)),
            BorderThickness = new Thickness(1),
            Child = stack
        };

        Canvas.SetLeft(border, 0);
        Canvas.SetTop(border, 0);
        return border;
    }
}
