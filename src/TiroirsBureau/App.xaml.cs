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
    private static BarWindow? _bar;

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

        _bar = new BarWindow(_layout);
        _bar.Show();

        if (_layout.Settings.HideNativeIcons)
            DesktopIcons.Hide();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DesktopIcons.Restore();
        base.OnExit(e);
    }

    /// <summary>Bas de la bande de gestion : les rangements commencent en dessous.</summary>
    public static double BarBottom => _bar is null ? 100 : _bar.Top + _bar.Height;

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
        string label = string.IsNullOrWhiteSpace(zone.Title) ? "ce tiroir" : $"« {zone.Title} »";

        // Confirmation systématique, vide ou rempli.
        if (!ConfirmDialog.Ask(
                "Supprimer le tiroir",
                $"Supprimer {label} ?\n\n{zone.Items.Count} élément(s) seront simplement oubliés — " +
                "les fichiers restent sur le bureau.",
                "Supprimer"))
            return;

        _layout.Zones.Remove(zone);
        LayoutStore.Save(_layout);

        ZoneWindow? window = Windows.FirstOrDefault(w => ReferenceEquals(w.Zone, zone));
        if (window is null) return;

        Windows.Remove(window);
        window.Close();
    }

    public static void ResetLayout()
    {
        foreach (ZoneWindow window in Windows.ToList())
        {
            Windows.Remove(window);
            window.Close();
        }

        _layout = LayoutStore.Reset();

        if (_layout.Zones.Count == 0)
            _layout.Zones.Add(NewZone());

        foreach (ZoneConfig zone in _layout.Zones.ToList())
            OpenZone(zone);

        LayoutStore.Save(_layout);
    }

    /// <summary>Réapplique le modèle à toutes les fenêtres (après un réglage global).</summary>
    public static void ApplyLayout()
    {
        foreach (ZoneWindow window in Windows.ToList())
            window.SyncFromModel();

        LayoutStore.Save(_layout);
    }

    // ------------------------------------------------------------- aimant

    public static IReadOnlyDictionary<ZoneConfig, Point> SnapshotPositions()
    {
        var map = new Dictionary<ZoneConfig, Point>();
        foreach (ZoneConfig zone in _layout.Zones)
            map[zone] = new Point(zone.X, zone.Y);
        return map;
    }

    public static void OffsetOthers(
        ZoneConfig source,
        double dx,
        double dy,
        IReadOnlyDictionary<ZoneConfig, Point> snapshot)
    {
        foreach ((ZoneConfig zone, Point origin) in snapshot)
        {
            if (ReferenceEquals(zone, source)) continue;

            zone.X = origin.X + dx;
            zone.Y = origin.Y + dy;

            WindowOf(zone)?.MoveTo(zone.X, zone.Y);
        }
    }

    /// <summary>Aligne l'ensemble sur la grille après un déplacement groupé.</summary>
    public static void SnapGroup()
    {
        foreach (ZoneConfig zone in _layout.Zones)
        {
            zone.X = Math.Round(zone.X / ScreenLayout.GridSize) * ScreenLayout.GridSize;
            zone.Y = Math.Round(zone.Y / ScreenLayout.GridSize) * ScreenLayout.GridSize;
            WindowOf(zone)?.MoveTo(zone.X, zone.Y);
        }

        LayoutStore.Save(_layout);
    }

    // ------------------------------------------------------------- icônes

    /// <summary>
    /// Icônes Windows visibles → nos tiroirs se cachent ; icônes masquées →
    /// les tiroirs reviennent. Les deux ne s'affichent jamais ensemble.
    /// </summary>
    public static void ToggleNativeIcons()
    {
        if (DesktopIcons.AreHidden)
        {
            Interop.Native.ToggleDesktopIcons();
            SetZonesVisible(false);
        }
        else
        {
            DesktopIcons.Hide();
            SetZonesVisible(true);
        }
    }

    public static void SetZonesVisible(bool visible)
    {
        foreach (ZoneWindow window in Windows)
        {
            if (visible) window.Show();
            else window.Hide();
        }

        // La bande de gestion reste TOUJOURS visible : c'est le seul moyen de
        // faire revenir les tiroirs. La cacher enfermerait l'utilisateur.
        if (_bar is { IsVisible: false })
            _bar.Show();
    }

    // ------------------------------------------------------------- outils

    public static IEnumerable<Rect> OtherRects(ZoneConfig zone) =>
        _layout.Zones
            .Where(z => !ReferenceEquals(z, zone))
            .Select(ToRect);

    public static Rect ToRect(ZoneConfig zone) =>
        new(zone.X, zone.Y, zone.Width, zone.Collapsed ? 38 : zone.Height);

    private static ZoneWindow? WindowOf(ZoneConfig zone) =>
        Windows.FirstOrDefault(w => ReferenceEquals(w.Zone, zone));

    private static ZoneConfig NewZone() => new()
    {
        Title = "Nouveau tiroir",
        X = 56,
        Y = 160,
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
