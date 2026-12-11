using System.IO;
using System.Windows;
using TiroirsBureau.Models;
using TiroirsBureau.Services;
using TiroirsBureau.Views;

namespace TiroirsBureau;

public partial class App : Application
{
    private static readonly List<ZoneWindow> Windows = new();
    private static Layout _layout = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Un crash silencieux est impossible à corriger : on journalise toujours.
        DispatcherUnhandledException += (_, args) =>
        {
            Log("Dispatcher", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log("AppDomain", args.ExceptionObject as Exception);

        ShutdownMode = ShutdownMode.OnLastWindowClose;

        _layout = LayoutStore.Load();

        if (_layout.Zones.Count == 0)
            _layout.Zones.Add(NewZone());

        foreach (ZoneConfig zone in _layout.Zones.ToList())
            OpenZone(zone);

        var bar = new BarWindow(_layout);
        bar.Show();

        if (_layout.Settings.HideNativeIcons)
            DesktopIcons.Hide();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DesktopIcons.Restore();
        base.OnExit(e);
    }

    private static void OpenZone(ZoneConfig zone)
    {
        Rect rect = ScreenLayout.Resolve(ToRect(zone), OtherRects(zone));
        zone.X = rect.X;
        zone.Y = rect.Y;

        var window = new ZoneWindow(_layout, zone, () => LayoutStore.Save(_layout));
        Windows.Add(window);
        window.Show();
    }

    public static void CreateZone()
    {
        ZoneConfig zone = NewZone();
        _layout.Zones.Add(zone);
        OpenZone(zone);
        LayoutStore.Save(_layout);
    }

    public static void DeleteZone(ZoneConfig zone)
    {
        _layout.Zones.Remove(zone);
        LayoutStore.Save(_layout);

        ZoneWindow? window = Windows.FirstOrDefault(w => ReferenceEquals(w.Zone, zone));
        if (window is null) return;

        Windows.Remove(window);
        window.Close();
    }

    /// <summary>Réapplique le modèle à toutes les fenêtres (après un réglage global).</summary>
    public static void ApplyLayout()
    {
        foreach (ZoneWindow window in Windows.ToList())
            window.SyncFromModel();

        LayoutStore.Save(_layout);
    }

    public static IEnumerable<Rect> OtherRects(ZoneConfig zone) =>
        _layout.Zones
            .Where(z => !ReferenceEquals(z, zone))
            .Select(ToRect);

    public static Rect ToRect(ZoneConfig zone) =>
        new(zone.X, zone.Y, zone.Width, zone.Collapsed ? 38 : zone.Height);

    private static ZoneConfig NewZone() => new()
    {
        Title = "Nouveau tiroir",
        X = 56,
        Y = 120,
        Width = 360,
        Height = 250
    };

    private static void Log(string source, Exception? exception)
    {
        try
        {
            System.IO.Directory.CreateDirectory(LayoutStore.Directory);
            File.AppendAllText(
                Path.Combine(LayoutStore.Directory, "crash.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}{Environment.NewLine}" +
                $"{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // journaliser ne doit jamais faire planter
        }
    }
}
