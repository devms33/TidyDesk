using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TidyDesk.Models;
using TidyDesk.Services;

namespace TidyDesk.Views;

/// <summary>
/// Bande de gestion posée en haut du bureau. Elle pilote l'ensemble des
/// tiroirs. En mode réduit, elle ne garde que le nom et « Basculer ».
/// </summary>
public sealed class BarWindow : Window
{
    private const string NoDrag = "nodrag";

    private readonly DesktopLayer _layer;

    // TOUJOURS le layout courant : après un chargement de configuration ou une
    // réinitialisation, App remplace l'objet. Un champ figé pointerait sur
    // l'ancien et les réglages ne s'appliqueraient plus.
    private Layout _layout => App.CurrentLayout;

    private Popup? _popup;
    private bool _dragging;
    private bool _compact;
    private double _dragOffsetX;
    private double _dragOffsetY;
    private TrayIcon? _tray;

    private TextBlock? _clockText;
    private TextBlock? _clockDateText;
    private DispatcherTimer? _clockTimer;

    public BarWindow(Layout layout)
    {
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

        Top = layout.Settings.BarY;

        Rebuild(centerIfNeeded: true);

        Loaded += (_, _) =>
        {
            _layer.Attach();

            _tray = new TrayIcon(
                new System.Windows.Interop.WindowInteropHelper(this).Handle,
                ToggleVisibility,
                () =>
                {
                    Show();
                    Quit();
                });
        };

        Closed += (_, _) =>
        {
            _tray?.Dispose();
            _tray = null;
        };
    }

    /// <summary>Affiche ou masque complètement la bande (via l'icône de notification).</summary>
    public void ToggleVisibility()
    {
        if (IsVisible) Hide();
        else Show();
    }

    public void SetCompact(bool compact)
    {
        if (_compact == compact) return;

        _compact = compact;
        Rebuild(centerIfNeeded: false);
    }

    /// <summary>Reconstruit la barre (changement de langue).</summary>
    public void Reload() => Rebuild(centerIfNeeded: false);

    private void Rebuild(bool centerIfNeeded)
    {
        // On mémorise le CENTRE avant de changer de largeur : la bande doit
        // rester centrée quand elle passe en mode réduit puis revient.
        double oldCenter = double.IsNaN(Left) ? double.NaN : Left + Width / 2;

        _clockText = null;
        _clockDateText = null;

        FrameworkElement bar = BuildBar();

        bar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        double width = bar.DesiredSize.Width > 10 ? Math.Ceiling(bar.DesiredSize.Width) : 660;
        double height = bar.DesiredSize.Height > 10 ? Math.Ceiling(bar.DesiredSize.Height) : 46;

        Content = bar;
        Width = width;
        Height = height;

        double maxLeft = Math.Max(0, SystemParameters.PrimaryScreenWidth - width);

        double desired;
        if (double.IsNaN(oldCenter))
            desired = _layout.Settings.BarX >= 0 ? _layout.Settings.BarX : maxLeft / 2;
        else
            desired = oldCenter - width / 2;

        Left = Math.Clamp(desired, 0, maxLeft);

        StartClock();
    }

    // ------------------------------------------------------------- horloge

    private UIElement? BuildClock()
    {
        if (!_layout.Settings.ShowClock) return null;

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

        _clockText = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm:ss"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush(_layout.Settings.ClockColor),
            FontFamily = new FontFamily("Consolas, Segoe UI Variable Text"),
            HorizontalAlignment = HorizontalAlignment.Center
        };

        stack.Children.Add(_clockText);

        if (_layout.Settings.ShowDate)
        {
            _clockDateText = new TextBlock
            {
                Text = FormatDate(DateTime.Now),
                FontSize = 9,
                Foreground = ColorUtil.Brush(_layout.Settings.ClockColor, 0.65),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            };

            stack.Children.Add(_clockDateText);
        }

        return new Border
        {
            Child = stack,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent
        };
    }

    /// <summary>"Lun 11/12/16", dans la langue courante.</summary>
    private static string FormatDate(DateTime now)
    {
        string[] names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        string day = names[(int)now.DayOfWeek].TrimEnd('.', '.');

        if (day.Length > 0)
            day = char.ToUpper(day[0], CultureInfo.CurrentCulture) + day[1..];

        return $"{day} {now:dd/MM/yy}";
    }

    private void StartClock()
    {
        _clockTimer?.Stop();
        _clockTimer = null;

        if (!_layout.Settings.ShowClock) return;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();
    }

    private void UpdateClock()
    {
        if (_clockText is not null)
            _clockText.Text = DateTime.Now.ToString("HH:mm:ss");

        if (_clockDateText is not null)
            _clockDateText.Text = FormatDate(DateTime.Now);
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

        if (_compact)
        {
            content.Children.Add(VerticalRule());
            content.Children.Add(Chip(L.BarToggle, App.ToggleNativeIcons));
        }
        else
        {
            content.Children.Add(VerticalRule());
            content.Children.Add(Chip(L.BarNewDrawer, App.CreateZone, glyph: "\uE710"));
            content.Children.Add(Chip(L.BarSearch, ShowSearch, glyph: "\uE721"));
            content.Children.Add(Chip(L.BarCustomize, ShowGlobalOptions, glyph: "\uE790"));
            content.Children.Add(Chip(L.BarArrange, ShowArrangeMenu, glyph: "\uE8A9"));
            content.Children.Add(Chip(L.BarPresets, ShowPresetMenu, glyph: "\uE74E"));
            content.Children.Add(Chip(L.BarWindowsIcons, App.ToggleNativeIcons, glyph: "\uE890"));

            UIElement? clock = BuildClock();
            if (clock is not null) content.Children.Add(clock);

            content.Children.Add(VerticalRule());
            content.Children.Add(Chip(string.Empty, Quit, danger: true, glyph: "\uE711"));
        }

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

    private void ShowSearch()
    {
        ClosePopup();
        new SearchWindow().ShowDialog();
    }

    private void Quit()
    {
        if (!ConfirmDialog.Ask(
                L.QuitTitle,
                L.QuitMessage,
                L.QuitAction))
            return;

        Application.Current.Shutdown();
    }

    // ------------------------------------------------------------- menus

    private void ShowArrangeMenu()
    {
        var panel = new StackPanel();

        panel.Children.Add(MenuTitle(L.BarArrange));
        panel.Children.Add(MenuItem(L.ArrangeRows, () => App.Arrange(ArrangeMode.Rows)));
        panel.Children.Add(MenuItem(L.ArrangeColumns, () => App.Arrange(ArrangeMode.Columns)));
        panel.Children.Add(MenuSeparator());
        panel.Children.Add(MenuItem(L.ArrangeTop, () => App.Arrange(ArrangeMode.Top)));
        panel.Children.Add(MenuItem(L.ArrangeMiddle, () => App.Arrange(ArrangeMode.Middle)));
        panel.Children.Add(MenuItem(L.ArrangeBottom, () => App.Arrange(ArrangeMode.Bottom)));

        OpenPopup(panel, 190);
    }

    private void ShowPresetMenu()
    {
        var panel = new StackPanel();

        panel.Children.Add(MenuTitle(L.BarPresets));
        panel.Children.Add(MenuItem(L.PresetSave, () =>
        {
            ClosePopup();

            string? name = TextPromptDialog.Ask(
                L.PresetSaveTitle,
                L.PresetSavePrompt,
                DateTime.Now.ToString("dd/MM HH'h'mm"));

            if (name is null) return;

            LayoutStore.SavePreset(name, _layout);
            ShowPresetMenu();
        }));

        IReadOnlyList<string> presets = LayoutStore.ListPresets();

        if (presets.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = L.PresetNone,
                FontSize = 11.5,
                Foreground = ColorUtil.Brush("#FFFFFF", 0.45),
                Margin = new Thickness(8, 8, 8, 4),
                TextWrapping = TextWrapping.Wrap
            });
        }

        foreach (string preset in presets)
        {
            string name = preset;

            var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var load = MenuItem(name, () =>
            {
                ClosePopup();
                App.LoadPreset(name);
            });

            var delete = MenuItem("✕", () =>
            {
                if (!ConfirmDialog.Ask(L.PresetDeleteTitle, L.PresetDeleteMessage(name), L.Delete))
                    return;

                LayoutStore.DeletePreset(name);
                ClosePopup();
                ShowPresetMenu();
            }, danger: true);

            Grid.SetColumn(load, 0);
            Grid.SetColumn(delete, 1);
            row.Children.Add(load);
            row.Children.Add(delete);

            panel.Children.Add(row);
        }

        OpenPopup(panel, 250);
    }

    private static TextBlock MenuTitle(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        FontSize = 10,
        FontWeight = FontWeights.Bold,
        Foreground = ColorUtil.Brush("#A6E3A1", 0.9),
        Margin = new Thickness(8, 4, 8, 8)
    };

    private static Border MenuSeparator() => new()
    {
        Height = 1,
        Margin = new Thickness(4, 6, 4, 6),
        Background = ColorUtil.Brush("#FFFFFF", 0.10)
    };

    private UIElement MenuItem(string text, Action onClick, bool danger = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            Foreground = danger
                ? ColorUtil.Brush("#F38BA8", 0.95)
                : ColorUtil.Brush("#FFFFFF", 0.88)
        };

        var item = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 6, 9, 6),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Child = label,
            Tag = NoDrag
        };

        item.MouseEnter += (_, _) => item.Background = ColorUtil.Brush("#FFFFFF", 0.10);
        item.MouseLeave += (_, _) => item.Background = Brushes.Transparent;
        item.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return item;
    }

    private void OpenPopup(FrameworkElement content, double width)
    {
        ClosePopup();

        _popup = new Popup
        {
            Child = new Border
            {
                Width = width,
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(12),
                Background = ColorUtil.Brush("#111119", 0.98),
                BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
                BorderThickness = new Thickness(1),
                Child = content
            },
            PlacementTarget = this,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            VerticalOffset = 8
        };

        _popup.IsOpen = true;
        PopupAutoCloser.Attach(_popup, new System.Windows.Interop.WindowInteropHelper(this).Handle);
    }

    private void ClosePopup()
    {
        if (_popup is null) return;

        _popup.IsOpen = false;
        _popup = null;
    }

    private void ShowGlobalOptions()
    {
        if (_popup is { IsOpen: true })
        {
            ClosePopup();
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
            },
            reset: () =>
            {
                ClosePopup();

                if (!ConfirmDialog.Ask(
                        "Réinitialiser",
                        "Tous les tiroirs et réglages seront remplacés par la disposition d'origine.\n\nLes fichiers du bureau ne sont pas touchés.",
                        "Réinitialiser"))
                    return;

                App.ResetLayout();
            },
            barApply: () =>
            {
                App.SaveSettings();

                // On laisse le clic finir avant de reconstruire la barre.
                Dispatcher.BeginInvoke(new Action(() => App.ReloadBar()));
            });

        var scroll = new ScrollViewer
        {
            Content = panel,
            MaxHeight = 560,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        _popup = new Popup
        {
            Child = new Border
            {
                Width = 310,
                Padding = new Thickness(12),
                CornerRadius = new CornerRadius(12),
                Background = ColorUtil.Brush("#111119", 0.98),
                BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
                BorderThickness = new Thickness(1),
                Child = scroll
            },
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
        PopupAutoCloser.Attach(_popup, new System.Windows.Interop.WindowInteropHelper(this).Handle);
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
            Text = L.AppName,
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
            ToolTip = L.BarAbout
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

    private static UIElement Chip(string text, Action onClick, bool danger = false, string? glyph = null)
    {
        var brush = danger
            ? ColorUtil.Brush("#F38BA8", 0.95)
            : ColorUtil.Brush("#FFFFFF", 0.88);

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (!string.IsNullOrEmpty(glyph))
        {
            // Icône seule : le libellé apparaît au survol.
            row.Children.Add(new TextBlock
            {
                Text = glyph,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 13,
                Foreground = brush,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        else
        {
            row.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = brush,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var chip = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 6, 11, 6),
            Margin = new Thickness(0, 0, 3, 0),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Child = row,
            Tag = NoDrag,
            ToolTip = string.IsNullOrEmpty(glyph) ? null : text
        };

        ToolTipService.SetInitialShowDelay(chip, 120);
        ToolTipService.SetBetweenShowDelay(chip, 60);
        ToolTipService.SetShowDuration(chip, 8000);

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
}

