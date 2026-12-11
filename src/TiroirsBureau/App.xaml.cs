using System.IO;
using System.Windows;
using TidyDesk.Models;
using TidyDesk.Services;
using TidyDesk.Views;

namespace TidyDesk;

public enum ArrangeMode
{
    Rows,
    Columns,
    Top,
    Middle,
    Bottom
}

public partial class App : Application
{
    private static readonly List<ZoneWindow> Windows = new();
    private static Layout _layout = null!;
    private static BarWindow? _bar;
    private static Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Une seule instance : sinon le démarrage auto + un lancement manuel
        // créent des tiroirs en double.
        _instanceMutex = new Mutex(true, @"Local\TidyDesk.SingleInstance", out bool isFirst);

        if (!isFirst)
        {
            Shutdown();
            return;
        }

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
        Loc.Set(_layout.Settings.Language);

        if (_layout.Zones.Count == 0)
            _layout.Zones.Add(NewZone());

        foreach (ZoneConfig zone in _layout.Zones.ToList())
            OpenZone(zone);

        _bar = new BarWindow(_layout);
        _bar.Show();

        if (_layout.Settings.HideNativeIcons)
            DesktopIcons.Hide();

        // Démarrage avec Windows : idempotent, écrit la clé Run si nécessaire.
        Autostart.Set(_layout.Settings.StartWithWindows);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DesktopIcons.Restore();

        try { _instanceMutex?.ReleaseMutex(); } catch { }
        _instanceMutex?.Dispose();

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

        int index = _layout.Zones.IndexOf(zone);

        _layout.Zones.Remove(zone);
        LayoutStore.Save(_layout);

        PushUndo(() =>
        {
            _layout.Zones.Insert(Math.Clamp(index, 0, _layout.Zones.Count), zone);
            OpenZone(zone);
            LayoutStore.Save(_layout);
        });

        ZoneWindow? window = Windows.FirstOrDefault(w => ReferenceEquals(w.Zone, zone));
        if (window is null) return;

        Windows.Remove(window);
        window.Close();
    }

    public static void ResetLayout()
    {
        SwapLayout(LayoutStore.Reset());
    }

    /// <summary>Réapplique le modèle à toutes les fenêtres (après un réglage global).</summary>
    public static void ApplyLayout()
    {
        foreach (ZoneWindow window in Windows.ToList())
            window.SyncFromModel();

        LayoutStore.Save(_layout);
    }

    // ------------------------------------------------------------- annuler

    private static readonly Stack<Action> UndoStack = new();

    public static void PushUndo(Action apply) => UndoStack.Push(apply);

    public static bool CanUndo => UndoStack.Count > 0;

    public static void Undo()
    {
        if (UndoStack.Count == 0) return;

        Action action = UndoStack.Pop();

        try { action(); }
        catch { /* une annulation ratée ne doit rien casser */ }
    }

    // ------------------------------------------------------------- rangement

    public static void Arrange(ArrangeMode mode)
    {
        List<ZoneConfig> zones = _layout.Zones.ToList();
        if (zones.Count == 0) return;

        if (mode is ArrangeMode.Rows or ArrangeMode.Columns)
        {
            ScreenLayout.Tile(zones, mode == ArrangeMode.Columns, BarBottom + 16);
            ApplyLayout();
            return;
        }

        double minX = zones.Min(z => z.X);
        double minY = zones.Min(z => z.Y);
        double width = zones.Max(z => z.X + z.Width) - minX;
        double height = zones.Max(z => z.Y + (z.Collapsed ? 38 : z.Height)) - minY;

        double targetY = mode switch
        {
            ArrangeMode.Top => BarBottom + 16,
            ArrangeMode.Bottom => Math.Max(BarBottom + 16, SystemParameters.PrimaryScreenHeight - height - 24),
            _ => Math.Max(BarBottom + 16, (SystemParameters.PrimaryScreenHeight - height) / 2)
        };

        double targetX = Math.Max(16, (SystemParameters.PrimaryScreenWidth - width) / 2);
        double dx = targetX - minX;
        double dy = targetY - minY;

        foreach (ZoneConfig zone in zones)
        {
            zone.X = Math.Round((zone.X + dx) / ScreenLayout.GridSize) * ScreenLayout.GridSize;
            zone.Y = Math.Round((zone.Y + dy) / ScreenLayout.GridSize) * ScreenLayout.GridSize;
        }

        ApplyLayout();
    }

    // ------------------------------------------------------------- configurations

    public static void LoadPreset(string name)
    {
        // On ne remplace jamais une disposition sans proposer de la garder.
        int choice = ChoiceDialog.Ask(
            $"Charger « {name} »",
            "La disposition actuelle va être remplacée.\nTu peux l'enregistrer d'abord.",
            "Annuler",
            "Remplacer",
            "Enregistrer puis charger");

        if (choice < 0 || choice == 0) return;

        if (choice == 2)
        {
            string? saveAs = TextPromptDialog.Ask(
                "Enregistrer la disposition actuelle",
                "Nom de la configuration à conserver :",
                DateTime.Now.ToString("dd/MM HH'h'mm"));

            if (saveAs is not null)
                LayoutStore.SavePreset(saveAs, _layout);
        }

        Layout? preset = LayoutStore.LoadPreset(name);
        if (preset is null) return;

        // Les réglages propres à la machine restent à l'utilisateur.
        preset.Settings.BarX = _layout.Settings.BarX;
        preset.Settings.BarY = _layout.Settings.BarY;
        preset.Settings.StartWithWindows = _layout.Settings.StartWithWindows;
        preset.Settings.HideNativeIcons = _layout.Settings.HideNativeIcons;
        preset.Settings.MagnetAll = _layout.Settings.MagnetAll;

        SwapLayout(preset);
    }

    public static void SwapLayout(Layout next)
    {
        foreach (ZoneWindow window in Windows.ToList())
        {
            Windows.Remove(window);
            window.Close();
        }

        _layout = next;

        if (_layout.Zones.Count == 0)
            _layout.Zones.Add(NewZone());

        foreach (ZoneConfig zone in _layout.Zones.ToList())
            OpenZone(zone);

        LayoutStore.Save(_layout);
    }

    public static Layout CurrentLayout => _layout;

    public static void SetBarCompact(bool compact) => _bar?.SetCompact(compact);

    // ------------------------------------------------------------- langue

    public static void SetLanguage(string language)
    {
        if (string.Equals(_layout.Settings.Language, language, StringComparison.OrdinalIgnoreCase))
            return;

        _layout.Settings.Language = language;
        Loc.Set(language);
        LayoutStore.Save(_layout);
        RebuildUi();
    }

    /// <summary>Reconstruit toute l'interface (changement de langue).</summary>
    public static void RebuildUi()
    {
        foreach (ZoneWindow window in Windows.ToList())
        {
            Windows.Remove(window);
            window.Close();
        }

        foreach (ZoneConfig zone in _layout.Zones.ToList())
            OpenZone(zone);

        _bar?.Reload();
    }

    /// <summary>Retrouve un tiroir à partir de son handle (glisser-déposer).</summary>
    public static ZoneWindow? ZoneWindowAt(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;

        foreach (ZoneWindow window in Windows)
            if (new System.Windows.Interop.WindowInteropHelper(window).Handle == hwnd)
                return window;

        return null;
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
            SetBarCompact(true);
        }
        else
        {
            DesktopIcons.Hide();
            SetZonesVisible(true);
            SetBarCompact(false);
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
