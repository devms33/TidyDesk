using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using TiroirsBureau.Models;
using TiroirsBureau.Services;

namespace TiroirsBureau.Views;

/// <summary>
/// Bande de gestion posée en haut du bureau. Elle pilote l'ensemble des
/// tiroirs : création, personnalisation globale, rangement, icônes, sortie.
/// </summary>
public sealed class BarWindow : Window
{
    private const string NoDrag = "nodrag";

    private readonly Layout _layout;
    private readonly DesktopLayer _layer;

    private Popup? _popup;
    private bool _dragging;
    private double _dragOffsetX;
    private double _dragOffsetY;

    public BarWindow(Layout layout)
    {
        _layout = layout;
        _layer = new DesktopLayer(this);

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        FrameworkElement bar = BuildBar();

        bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = bar.DesiredSize.Width > 10 ? Math.Ceiling(bar.DesiredSize.Width) : 660;
        double height = bar.DesiredSize.Height > 10 ? Math.Ceiling(bar.DesiredSize.Height) : 46;

        Width = width;
        Height = height;
        Top = layout.Settings.BarY;
        Left = layout.Settings.BarX >= 0
            ? layout.Settings.BarX
            : Math.Max(0, (SystemParameters.PrimaryScreenWidth - width) / 2);

        Content = bar;

        Loaded += (_, _) => _layer.Attach();
    }

    private FrameworkElement BuildBar()
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        content.Children.Add(Dot());
        content.Children.Add(Brand());
        content.Children.Add(VerticalRule());

        content.Children.Add(Chip("＋  Tiroir", App.CreateZone));
        content.Children.Add(Chip("🎨  Tout personnaliser", ShowGlobalOptions));
        content.Children.Add(Chip("▤  Ranger", () => Tile(vertical: false)));
        content.Children.Add(Chip("▥  Ranger", () => Tile(vertical: true)));
        content.Children.Add(Chip("👁  Icônes Windows", App.ToggleNativeIcons));
        content.Children.Add(Chip("↺  Défaut", ResetAll));

        content.Children.Add(VerticalRule());
        content.Children.Add(Chip("✕", Quit, danger: true));

        var frame = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 6, 10, 6),
            Background = ColorUtil.Brush("#111119", 0.94),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.10),
            BorderThickness = new Thickness(1),
            Child = content
        };

        frame.MouseLeftButtonDown += OnBarMouseDown;
        frame.MouseMove += OnBarMouseMove;
        frame.MouseLeftButtonUp += OnBarMouseUp;

        return frame;
    }

    // ------------------------------------------------------------- actions

    private static void Log(string message)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Models.LayoutStore.Directory);
            System.IO.File.AppendAllText(
                System.IO.Path.Combine(Models.LayoutStore.Directory, "bar.log"),
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch { }
    }

    private void Tile(bool vertical)
    {
        Services.ScreenLayout.Tile(_layout.Zones.ToList(), vertical, App.BarBottom + 40);
        App.ApplyLayout();
    }

    private void ResetAll()
    {
        if (!ConfirmDialog.Ask(
                "Réinitialiser",
                "Tous les tiroirs, positions et réglages seront remplacés par la disposition d'origine.\n\nLes fichiers du bureau ne sont pas touchés.",
                "Réinitialiser"))
            return;

        App.ResetLayout();
    }

    private void Quit()
    {
        if (!ConfirmDialog.Ask(
                "Quitter TiroirsBureau",
                "Fermer l'application ?\n\nLes icônes Windows seront rétablies.",
                "Quitter"))
            return;

        Application.Current.Shutdown();
    }

    // ------------------------------------------------------------- éléments

    private static UIElement Dot() => new Border
    {
        Width = 8,
        Height = 8,
        CornerRadius = new CornerRadius(4),
        Background = ColorUtil.Brush("#89B4FA"),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(2, 0, 7, 0),
        IsHitTestVisible = false
    };

    private UIElement Brand()
    {
        var label = new TextBlock
        {
            Text = "TIROIRS BUREAU",
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.65),
            VerticalAlignment = VerticalAlignment.Center
        };

        var brand = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(3, 2, 6, 2),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Child = label,
            Tag = NoDrag,
            ToolTip = "À propos"
        };

        brand.MouseEnter += (_, _) => label.Foreground = ColorUtil.Brush("#FFFFFF", 0.95);
        brand.MouseLeave += (_, _) => label.Foreground = ColorUtil.Brush("#FFFFFF", 0.65);
        brand.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            new AboutWindow().ShowDialog();
        };

        return brand;
    }

    private static UIElement VerticalRule() => new Border
    {
        Width = 1,
        Height = 18,
        Background = ColorUtil.Brush("#FFFFFF", 0.12),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(6, 0, 8, 0)
    };

    private static UIElement Chip(string text, Action onClick, bool danger = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Foreground = danger
                ? ColorUtil.Brush("#F38BA8", 0.95)
                : ColorUtil.Brush("#FFFFFF", 0.88)
        };

        var chip = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 5, 0),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Child = label,
            Tag = NoDrag
        };

        chip.MouseEnter += (_, _) => chip.Background = ColorUtil.Brush("#FFFFFF", 0.10);
        chip.MouseLeave += (_, _) => chip.Background = Brushes.Transparent;
        chip.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return chip;
    }

    // ------------------------------------------------------------- déplacement

    private static bool IsNoDrag(object? source)
    {
        var current = source as DependencyObject;
        while (current is not null)
        {
            if (current is FrameworkElement { Tag: string tag } && tag == NoDrag) return true;
            if (current is Border { Child: StackPanel }) break;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }
        return false;
    }

    private void OnBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (IsNoDrag(e.OriginalSource)) return;

        _dragging = true;
        _dragOffsetX = e.GetPosition(this).X;
        _dragOffsetY = e.GetPosition(this).Y;
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void OnBarMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;

        Point screen = PointToScreen(e.GetPosition(this));
        DpiScale dpi = VisualTreeHelper.GetDpi(this);

        Left = Math.Round(screen.X / dpi.DpiScaleX - _dragOffsetX);
        Top = Math.Round(screen.Y / dpi.DpiScaleY - _dragOffsetY);
    }

    private void OnBarMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;

        _dragging = false;
        ((UIElement)sender).ReleaseMouseCapture();

        _layout.Settings.BarX = Left;
        _layout.Settings.BarY = Top;
        LayoutStore.Save(_layout);
    }

    // ------------------------------------------------------------- global

    private void ShowGlobalOptions()
    {
        if (_popup is { IsOpen: true })
        {
            _popup.IsOpen = false;
            return;
        }

        List<ZoneConfig> zones = _layout.Zones.ToList();
        if (zones.Count == 0) return;

        _layer.SetNoActivate(false);

        var panel = new OptionsPanel(
            _layout,
            zones,
            single: false,
            apply: () =>
            {
                App.ApplyLayout();
                LayoutStore.Save(_layout);
            });

        var body = new Border
        {
            Width = 310,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            Background = ColorUtil.Brush("#111119", 0.98),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 560,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            }
        };

        _popup = new Popup
        {
            Child = body,
            PlacementTarget = this,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            VerticalOffset = 8
        };

        _popup.Closed += (_, _) =>
        {
            _layer.SetNoActivate(true);
            _popup = null;
        };

        _popup.IsOpen = true;
    }
}


