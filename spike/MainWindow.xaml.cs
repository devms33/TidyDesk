using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TiroirsSpike;

public partial class MainWindow : Window
{
    private const int IconPx = 64;
    private static readonly Color Accent = Color.FromRgb(0x89, 0xB4, 0xFA);

    private readonly bool _hideIconsOnStart;
    private readonly List<string> _shortcuts = new();

    private IntPtr _hwnd;
    private HwndSource? _source;
    private DispatcherTimer? _restoreTimer;
    private DispatcherTimer? _watchdog;
    private DispatcherTimer? _statsTimer;

    private bool _iconsHiddenByUs;
    private bool _iconsToggleSupported = true;
    private int _restores;
    private int _launches;
    private int _iconsOk;
    private int _iconsTotal;

    private TextBlock? _diagText;
    private TextBlock? _iconsStateText;

    private TimeSpan _lastCpu;
    private DateTime _lastCpuAt = DateTime.UtcNow;
    private int _statTicks;

    public MainWindow()
    {
        InitializeComponent();

        _hideIconsOnStart = Environment.GetCommandLineArgs()
            .Any(a => a.Equals("--hide-icons", StringComparison.OrdinalIgnoreCase));

        // Couvre l'écran principal. À 125 % de DPI, SystemParameters renvoie des DIP.
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        // Hors barre des tâches, hors Alt+Tab, et jamais activée :
        // cliquer une tuile ne doit pas faire remonter la couche au-dessus des apps.
        long exStyle = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE,
            new IntPtr(exStyle | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));

        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);

        PushToBottom();

        BuildUi();

        if (_hideIconsOnStart)
        {
            bool ok = Native.ToggleDesktopIcons();
            _iconsHiddenByUs = ok;
            Log($"hide icons on start -> ok={ok}");
        }

        // Filet de sécurité : si Windows cache la fenêtre (Win+D, etc.), on la remet.
        _watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _watchdog.Tick += (_, _) => EnsureVisible();
        _watchdog.Start();

        _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statsTimer.Tick += (_, _) => UpdateDiagnostics();
        _statsTimer.Start();

        Log($"startup hwnd=0x{_hwnd.ToInt64():X} dip={Width}x{Height} dpi={VisualTreeHelper.GetDpi(this).PixelsPerDip:0.00}");
        UpdateDiagnostics();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _watchdog?.Stop();
        _statsTimer?.Stop();
        _restoreTimer?.Stop();
        _source?.RemoveHook(WndProc);

        if (_iconsHiddenByUs)
            Native.ToggleDesktopIcons();

        Log("closed");
    }

    private void PushToBottom()
    {
        if (_hwnd == IntPtr.Zero) return;

        // Se placer JUSTE AU-DESSUS de la fenêtre du bureau.
        // HWND_BOTTOM nous enverrait DERRIÈRE le fond d'écran : invisible.
        IntPtr anchor = Native.FindDesktopAnchor();
        if (anchor == IntPtr.Zero)
        {
            Log("anchor introuvable : z-order laissé tel quel");
            return;
        }

        Native.SetWindowPos(_hwnd, anchor, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);

        Log($"anchor = {Native.ClassNameOf(anchor)} (0x{anchor.ToInt64():X})");
    }

    private void EnsureVisible()
    {
        if (_hwnd == IntPtr.Zero) return;

        bool hidden = !Native.IsWindowVisible(_hwnd) || Native.IsIconic(_hwnd);
        if (!hidden) return;

        Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
        PushToBottom();
        _restores++;
        Log($"watchdog restore #{_restores}");
        UpdateDiagnostics();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            // Empêche la couche de tomber derrière le fond d'écran.
            case Native.WM_WINDOWPOSCHANGING:
            {
                var pos = Marshal.PtrToStructure<Native.WINDOWPOS>(lParam);
                if (pos.hwndInsertAfter == Native.HWND_BOTTOM)
                {
                    IntPtr anchor = Native.FindDesktopAnchor();
                    if (anchor != IntPtr.Zero)
                    {
                        pos.hwndInsertAfter = anchor;
                        pos.flags &= ~Native.SWP_NOZORDER;
                        Marshal.StructureToPtr(pos, lParam, false);
                    }
                }
                break;
            }

            // Win+D minimise la fenêtre : on la réaffiche juste après.
            case Native.WM_SIZE:
                if (wParam.ToInt32() == Native.SIZE_MINIMIZED)
                    ScheduleRestore();
                break;

            // On bloque la minimisation manuelle.
            case Native.WM_SYSCOMMAND:
                if ((wParam.ToInt32() & 0xFFF0) == Native.SC_MINIMIZE)
                {
                    handled = true;
                    return IntPtr.Zero;
                }
                break;
        }

        return IntPtr.Zero;
    }

    private void ScheduleRestore()
    {
        if (_restoreTimer is not null) return;

        _restoreTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _restoreTimer.Tick += (_, _) =>
        {
            _restoreTimer?.Stop();
            _restoreTimer = null;

            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            PushToBottom();
            _restores++;
            Log($"Win+D restore #{_restores}");
            UpdateDiagnostics();
        };
        _restoreTimer.Start();
    }

    // ---------------------------------------------------------------- UI

    private void BuildUi()
    {
        LoadShortcuts();

        var dev = _shortcuts.Take(10).ToList();
        var media = _shortcuts.Skip(10).Take(10).ToList();

        Root.Children.Add(CreateZone("DÉVELOPPEMENT", dev, 56, 120));
        Root.Children.Add(CreateZone("À CLASSER", media, 640, 120));
        Root.Children.Add(CreateDiagnosticsPanel(Width - 384, 120));
    }

    private void LoadShortcuts()
    {
        string[] dirs =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        ];

        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir)) continue;

            try
            {
                var found = Directory.EnumerateFiles(dir)
                    .Where(f =>
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        return ext is ".lnk" or ".url" or ".exe";
                    })
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);

                _shortcuts.AddRange(found);
            }
            catch (Exception ex)
            {
                Log($"scan '{dir}' failed: {ex.Message}");
            }
        }

        Log($"desktop scan: {_shortcuts.Count} raccourcis");
    }

    private FrameworkElement CreateZone(string title, IReadOnlyList<string> items, double x, double y)
    {
        var content = new WrapPanel
        {
            Margin = new Thickness(14, 0, 12, 16),
            ItemWidth = 96,
            ItemHeight = 96
        };

        foreach (string path in items)
            content.Children.Add(CreateTile(path));

        var accent = new Border
        {
            Width = 4,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Accent),
            VerticalAlignment = VerticalAlignment.Center
        };

        var titleText = new TextBlock
        {
            Text = title,
            Foreground = new SolidColorBrush(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF)),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0)
        };

        var collapse = new TextBlock
        {
            Text = "⌄",
            Foreground = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Padding = new Thickness(6, 0, 2, 0)
        };

        collapse.MouseLeftButtonDown += (_, _) =>
        {
            content.Visibility = content.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
            collapse.Text = content.Visibility == Visibility.Visible ? "⌄" : "›";
        };

        var titleLeft = new StackPanel { Orientation = Orientation.Horizontal };
        titleLeft.Children.Add(accent);
        titleLeft.Children.Add(titleText);

        var titleBar = new Grid { Margin = new Thickness(16, 0, 14, 0), Height = 40 };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(titleLeft, 0);
        Grid.SetColumn(collapse, 1);
        titleBar.Children.Add(titleLeft);
        titleBar.Children.Add(collapse);

        var stack = new StackPanel();
        stack.Children.Add(titleBar);
        stack.Children.Add(content);

        var zone = new Border
        {
            Width = 552,
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x18, 0x18, 0x22)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x89, 0xB4, 0xFA)),
            BorderThickness = new Thickness(1),
            Child = stack,
            Effect = new DropShadowEffect
            {
                BlurRadius = 30,
                ShadowDepth = 0,
                Opacity = 0.55,
                Color = Colors.Black
            }
        };

        Canvas.SetLeft(zone, x);
        Canvas.SetTop(zone, y);
        return zone;
    }

    private FrameworkElement CreateTile(string path)
    {
        _iconsTotal++;

        BitmapSource? icon = IconExtractor.GetIcon(path, IconPx);
        if (icon is not null) _iconsOk++;

        var image = new Image
        {
            Source = icon,
            Width = 44,
            Height = 44,
            Stretch = Stretch.Uniform,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        var label = new TextBlock
        {
            Text = Path.GetFileNameWithoutExtension(path),
            FontSize = 10.5,
            Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF)),
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 88,
            Margin = new Thickness(0, 6, 0, 0)
        };

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(image);
        stack.Children.Add(label);

        var tile = new Border
        {
            Width = 90,
            Height = 88,
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Child = stack,
            Cursor = Cursors.Hand,
            ToolTip = path
        };

        tile.MouseEnter += (_, _) =>
            tile.Background = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));

        tile.MouseLeave += (_, _) => tile.Background = Brushes.Transparent;

        tile.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 2) return;

            e.Handled = true;
            try
            {
                ShortcutReader.Launch(path);
                _launches++;
                Log($"launch ok: {path}");
            }
            catch (Exception ex)
            {
                Log($"launch failed: {path} -> {ex.Message}");
            }

            UpdateDiagnostics();
        };

        return tile;
    }

    private FrameworkElement CreateDiagnosticsPanel(double x, double y)
    {
        var header = new TextBlock
        {
            Text = "SPIKE — VÉRIFICATIONS",
            Foreground = new SolidColorBrush(Color.FromRgb(0xA6, 0xE3, 0xA1)),
            FontSize = 11,
            FontWeight = FontWeights.Bold
        };

        _diagText = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromArgb(0xEE, 0xFF, 0xFF, 0xFF)),
            FontSize = 11.5,
            Margin = new Thickness(0, 12, 0, 0),
            LineHeight = 21,
            TextWrapping = TextWrapping.Wrap
        };

        _iconsStateText = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
            FontSize = 11,
            Margin = new Thickness(0, 14, 0, 0)
        };

        var toggleIcons = new Button
        {
            Content = "Basculer les icônes Windows",
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(10, 7, 10, 7),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        toggleIcons.Click += (_, _) =>
        {
            bool ok = Native.ToggleDesktopIcons();
            if (ok)
            {
                _iconsHiddenByUs = !_iconsHiddenByUs;
                Log($"toggle desktop icons -> hidden={_iconsHiddenByUs}");
            }
            else
            {
                _iconsToggleSupported = false;
                Log("toggle desktop icons -> non supporté (DefView introuvable)");
            }

            UpdateDiagnostics();
        };

        var quit = new Button
        {
            Content = "Quitter",
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(10, 7, 10, 7),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        quit.Click += (_, _) => Close();

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_diagText);
        stack.Children.Add(_iconsStateText);
        stack.Children.Add(toggleIcons);
        stack.Children.Add(quit);

        var panel = new Border
        {
            Width = 328,
            Padding = new Thickness(18),
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(0xF0, 0x0C, 0x0C, 0x12)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 0xA6, 0xE3, 0xA1)),
            BorderThickness = new Thickness(1),
            Child = stack
        };

        Canvas.SetLeft(panel, x);
        Canvas.SetTop(panel, y);
        return panel;
    }

    private void UpdateDiagnostics()
    {
        if (_diagText is null) return;

        using var process = Process.GetCurrentProcess();
        double ramMb = process.WorkingSet64 / 1024.0 / 1024.0;

        TimeSpan cpuNow = process.TotalProcessorTime;
        DateTime now = DateTime.UtcNow;
        double elapsedMs = (now - _lastCpuAt).TotalMilliseconds;

        double cpuPct = 0;
        if (elapsedMs > 200)
        {
            cpuPct = (cpuNow - _lastCpu).TotalMilliseconds
                     / (elapsedMs * Environment.ProcessorCount) * 100.0;
            _lastCpu = cpuNow;
            _lastCpuAt = now;
        }

        bool visible = Native.IsWindowVisible(_hwnd);

        _diagText.Text = string.Join(Environment.NewLine,
            $"H1  couche bureau   {(visible ? "visible" : "cachée")} · ancrée au-dessus de Progman",
            $"H2  Win+D           {_restores} restauration(s)",
            $"H3  clics           {_launches} lancement(s)",
            $"H4  icônes          {_iconsOk}/{_iconsTotal} extraites ({IconPx} px)",
            $"H5  coût            {ramMb:0} Mo RAM · {cpuPct:0.0} % CPU");

        if (_iconsStateText is not null)
            _iconsStateText.Text = _iconsToggleSupported
                ? $"Icônes Windows : {(_iconsHiddenByUs ? "masquées" : "visibles")}"
                : "Icônes Windows : bascule non supportée sur ce build";

        if (++_statTicks % 10 == 0)
            Log($"stats ram={ramMb:0.0}MB cpu={cpuPct:0.0}% restores={_restores} launches={_launches} icons={_iconsOk}/{_iconsTotal}");
    }

    // ---------------------------------------------------------------- log

    private static readonly object LogLock = new();
    private static string LogPath => Path.Combine(AppContext.BaseDirectory, "spike-run.log");

    private static void Log(string message)
    {
        try
        {
            lock (LogLock)
            {
                File.AppendAllText(LogPath, $"{DateTime.Now:HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Un spike ne doit jamais mourir à cause de son log.
        }
    }
}
