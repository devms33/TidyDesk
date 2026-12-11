using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TiroirsBureau.Interop;
using TiroirsBureau.Models;
using TiroirsBureau.Services;

namespace TiroirsBureau.Views;

/// <summary>
/// Un tiroir = une fenêtre. C'est ce qui divise l'empreinte mémoire par deux :
/// on ne paie que la surface réellement occupée, pas un canevas plein écran.
/// </summary>
public sealed class ZoneWindow : Window
{
    private const double TitleBarHeight = 38;

    private readonly Layout _layout;
    private readonly ZoneConfig _zone;
    private readonly Action _onChanged;
    private readonly DesktopLayer _layer;

    private readonly Border _frame;
    private readonly TextBlock _title;
    private readonly TextBlock _chevron;
    private readonly Border _plusButton;
    private readonly System.Windows.Shapes.Rectangle _accent;
    private readonly Grid _content;
    private readonly Grid _itemsHost;
    private readonly StackPanel _rootPanel;

    private Panel _itemsPanel;
    private bool _dragging;
    private Point _dragOffset;
    private Popup? _addPopup;

    public ZoneWindow(Layout layout, ZoneConfig zone, Action onChanged)
    {
        _layout = layout;
        _zone = zone;
        _onChanged = onChanged;
        _layer = new DesktopLayer(this);

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Topmost = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = zone.Width;
        Height = zone.Collapsed ? TitleBarHeight : zone.Height;
        Left = zone.X;
        Top = zone.Y;
        Title = zone.Title;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        // ---- barre de titre ------------------------------------------------
        _plusButton = BuildPlusButton();

        _accent = new System.Windows.Shapes.Rectangle
        {
            Width = 3,
            Height = 14,
            RadiusX = 1.5,
            RadiusY = 1.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(9, 0, 0, 0)
        };

        _title = new TextBlock
        {
            Text = zone.Title.ToUpperInvariant(),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 0, 6, 0)
        };

        _chevron = new TextBlock
        {
            Text = zone.Collapsed ? "›" : "⌄",
            FontSize = 15,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Padding = new Thickness(6, 0, 0, 0)
        };
        _chevron.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            _zone.Collapsed = !_zone.Collapsed;
            ApplyCollapsed();
            Save();
        };

        var titleLeft = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleLeft.Children.Add(_plusButton);
        titleLeft.Children.Add(_accent);
        titleLeft.Children.Add(_title);

        var titleBar = new Grid { Height = TitleBarHeight, Margin = new Thickness(12, 0, 12, 0) };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(titleLeft, 0);
        Grid.SetColumn(_chevron, 2);
        titleBar.Children.Add(titleLeft);
        titleBar.Children.Add(_chevron);

        titleBar.MouseLeftButtonDown += OnTitleMouseDown;
        titleBar.MouseMove += OnTitleMouseMove;
        titleBar.MouseLeftButtonUp += OnTitleMouseUp;

        // ---- contenu -------------------------------------------------------
        _itemsPanel = CreateItemsPanel();
        _itemsHost = new Grid();
        _itemsHost.Children.Add(_itemsPanel);

        _content = new Grid();
        _content.Children.Add(new ScrollViewer
        {
            Content = _itemsHost,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false
        });

        _rootPanel = new StackPanel();
        _rootPanel.Children.Add(titleBar);
        _rootPanel.Children.Add(_content);

        _frame = new Border { Child = _rootPanel, BorderThickness = new Thickness(1) };
        _frame.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowContextMenu();
        };

        Content = _frame;

        ApplyStyle();
        ApplyCollapsed();
        RefreshItems();

        Loaded += (_, _) => _layer.Attach();
    }

    // ------------------------------------------------------------- apparence

    private Border BuildPlusButton()
    {
        var text = new TextBlock
        {
            Text = "+",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, -2, 0, 0)
        };

        var button = new Border
        {
            Width = 20,
            Height = 20,
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Child = text
        };

        button.MouseEnter += (_, _) => button.Background = ColorUtil.Brush("#FFFFFF", 0.16);
        button.MouseLeave += (_, _) => button.Background = Brushes.Transparent;
        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowAddPopup(button);
        };

        return button;
    }

    private void ApplyStyle()
    {
        ZoneStyle style = _zone.Style;

        _frame.CornerRadius = new CornerRadius(style.Radius);
        _frame.Background = ColorUtil.Brush(style.Background, style.Opacity);
        _frame.BorderBrush = ColorUtil.Brush(style.BorderColor, style.BorderOpacity);
        _frame.BorderThickness = new Thickness(style.BorderWidth);

        // L'ombre reste optionnelle : +11 Mo de mémoire privée pour un effet cosmétique.
        _frame.Effect = style.Shadow
            ? new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 26,
                ShadowDepth = 0,
                Opacity = 0.5,
                Color = Colors.Black
            }
            : null;

        _title.Foreground = ColorUtil.Brush(style.TitleColor, 0.95);
        _chevron.Foreground = ColorUtil.Brush(style.TitleColor, 0.55);
        ((TextBlock)_plusButton.Child).Foreground = ColorUtil.Brush(style.Accent, 0.95);
        _accent.Fill = ColorUtil.Brush(style.Accent, 0.95);

        _content.Margin = new Thickness(
            _zone.Layout.Padding, 0, _zone.Layout.Padding, _zone.Layout.Padding);
    }

    private Panel CreateItemsPanel() => _zone.Layout.Mode switch
    {
        "row" => new StackPanel { Orientation = Orientation.Horizontal },
        "column" => new StackPanel { Orientation = Orientation.Vertical },
        _ => new WrapPanel()
    };

    private static string ModeOf(Panel panel) => panel switch
    {
        WrapPanel => "grid",
        StackPanel { Orientation: Orientation.Horizontal } => "row",
        StackPanel { Orientation: Orientation.Vertical } => "column",
        _ => "grid"
    };

    private void ApplyCollapsed()
    {
        _content.Visibility = _zone.Collapsed ? Visibility.Collapsed : Visibility.Visible;
        _chevron.Text = _zone.Collapsed ? "›" : "⌄";
        Height = _zone.Collapsed ? TitleBarHeight : _zone.Height;
    }

    // ------------------------------------------------------------- icônes

    public void RefreshItems()
    {
        if (ModeOf(_itemsPanel) != _zone.Layout.Mode)
        {
            _itemsHost.Children.Clear();
            _itemsPanel = CreateItemsPanel();
            _itemsHost.Children.Add(_itemsPanel);
        }

        PopulatePanel(_itemsPanel);
    }

    private void PopulatePanel(Panel panel)
    {
        panel.Children.Clear();

        foreach (ItemConfig item in _zone.Items)
            panel.Children.Add(BuildTile(item));

        (HorizontalAlignment horizontal, VerticalAlignment vertical) = _zone.Layout.Align switch
        {
            "center" => (HorizontalAlignment.Center, VerticalAlignment.Center),
            "end" => (HorizontalAlignment.Right, VerticalAlignment.Bottom),
            _ => (HorizontalAlignment.Left, VerticalAlignment.Top)
        };

        panel.HorizontalAlignment = horizontal;
        panel.VerticalAlignment = vertical;
    }

    private FrameworkElement BuildTile(ItemConfig item)
    {
        double iconSize = _zone.Layout.IconSize;
        double tileWidth = Math.Max(72, iconSize + 26);

        BitmapSource? icon = null;
        try
        {
            if (File.Exists(item.Path) || Directory.Exists(item.Path))
                icon = IconExtractor.Get(item.Path, (int)Math.Round(iconSize * 1.5));
        }
        catch
        {
            // icône illisible : on garde la tuile, juste sans image
        }

        var image = new Image
        {
            Source = icon,
            Width = iconSize,
            Height = iconSize,
            Stretch = Stretch.Uniform,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        string label = item.Label ?? Path.GetFileNameWithoutExtension(item.Path);

        var text = new TextBlock
        {
            Text = label,
            FontSize = 10.5,
            Foreground = ColorUtil.Brush(_zone.Style.TitleColor, 0.88),
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = tileWidth,
            Margin = new Thickness(0, 5, 0, 0)
        };

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(image);
        stack.Children.Add(text);

        var tile = new Border
        {
            Width = tileWidth,
            CornerRadius = new CornerRadius(9),
            Background = Brushes.Transparent,
            Child = stack,
            Cursor = Cursors.Hand,
            ToolTip = item.Path,
            Margin = new Thickness(_zone.Layout.Gap / 2),
            Padding = new Thickness(2, 6, 2, 6)
        };

        tile.MouseEnter += (_, _) => tile.Background = ColorUtil.Brush("#FFFFFF", 0.10);
        tile.MouseLeave += (_, _) => tile.Background = Brushes.Transparent;

        if (_layout.Settings.Activation == "single")
        {
            tile.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Launch(item);
            };
        }
        else
        {
            tile.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount != 2) return;
                e.Handled = true;
                Launch(item);
            };
        }

        return tile;
    }

    private static void Launch(ItemConfig item)
    {
        try
        {
            Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
        }
        catch
        {
            // cible supprimée ou non exécutable
        }
    }

    // ------------------------------------------------------------- déplacement

    private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_zone.Locked) return;

        _dragging = true;
        _dragOffset = e.GetPosition(this);
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void OnTitleMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;

        Point screen = PointToScreen(e.GetPosition(this));
        DpiScale dpi = VisualTreeHelper.GetDpi(this);

        double left = screen.X / dpi.DpiScaleX - _dragOffset.X;
        double top = screen.Y / dpi.DpiScaleY - _dragOffset.Y;

        int grid = Math.Max(1, _layout.Settings.SnapGrid);
        Left = Math.Round(left / grid) * grid;
        Top = Math.Round(top / grid) * grid;
    }

    private void OnTitleMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;

        _dragging = false;
        ((UIElement)sender).ReleaseMouseCapture();

        _zone.X = Left;
        _zone.Y = Top;
        Save();
    }

    // ------------------------------------------------------------- menu

    private void ShowContextMenu()
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("＋  Ajouter des icônes…", () => ShowAddPopup(_plusButton)));

        var lockItem = new MenuItem
        {
            Header = "Verrouiller la position",
            IsCheckable = true,
            IsChecked = _zone.Locked
        };
        lockItem.Click += (_, _) =>
        {
            _zone.Locked = lockItem.IsChecked;
            Save();
        };
        menu.Items.Add(lockItem);

        menu.Items.Add(Line());

        menu.Items.Add(Submenu("Transparence", new (string, Action)[]
        {
            ("40 %", () => SetOpacity(0.40)),
            ("55 %", () => SetOpacity(0.55)),
            ("70 %", () => SetOpacity(0.70)),
            ("85 %", () => SetOpacity(0.85)),
            ("100 %", () => SetOpacity(1.00))
        }));

        menu.Items.Add(Submenu("Disposition", new (string, Action)[]
        {
            ("Grille", () => SetMode("grid")),
            ("Rangée", () => SetMode("row")),
            ("Colonne", () => SetMode("column"))
        }));

        menu.Items.Add(Submenu("Alignement", new (string, Action)[]
        {
            ("Début", () => SetAlign("start")),
            ("Centre", () => SetAlign("center")),
            ("Fin", () => SetAlign("end"))
        }));

        menu.Items.Add(Submenu("Couleur d'accent", new (string, Action)[]
        {
            ("Bleu", () => SetAccent("#89B4FA")),
            ("Mauve", () => SetAccent("#CBA6F7")),
            ("Vert", () => SetAccent("#A6E3A1")),
            ("Jaune", () => SetAccent("#F9E2AF")),
            ("Orange", () => SetAccent("#FAB387")),
            ("Rouge", () => SetAccent("#F38BA8"))
        }));

        menu.Items.Add(Submenu("Largeur", new (string, Action)[]
        {
            ("Étroit (280)", () => SetWidth(280)),
            ("Moyen (360)", () => SetWidth(360)),
            ("Large (460)", () => SetWidth(460)),
            ("Très large (560)", () => SetWidth(560))
        }));

        menu.Items.Add(Submenu("Ouverture au clic", new (string, Action)[]
        {
            ("Double-clic", () => SetActivation("double")),
            ("Simple clic", () => SetActivation("single"))
        }));

        menu.Items.Add(Line());
        menu.Items.Add(Item("Replier / déplier", () =>
        {
            _zone.Collapsed = !_zone.Collapsed;
            ApplyCollapsed();
            Save();
        }));

        menu.Items.Add(Item("Nouveau tiroir", App.CreateZone));
        menu.Items.Add(Line());
        menu.Items.Add(Item("Quitter TiroirsBureau", () => Application.Current.Shutdown()));

        menu.PlacementTarget = _frame;
        menu.IsOpen = true;
    }

    private static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private static Separator Line() => new();

    private static MenuItem Submenu(string header, (string Label, Action Action)[] entries)
    {
        var parent = new MenuItem { Header = header };
        foreach ((string label, Action action) in entries)
            parent.Items.Add(Item(label, action));
        return parent;
    }

    private void SetOpacity(double value)
    {
        _zone.Style.Opacity = value;
        ApplyStyle();
        Save();
    }

    private void SetAccent(string hex)
    {
        _zone.Style.Accent = hex;
        ApplyStyle();
        Save();
    }

    private void SetMode(string mode)
    {
        _zone.Layout.Mode = mode;
        RefreshItems();
        Save();
    }

    private void SetAlign(string align)
    {
        _zone.Layout.Align = align;
        RefreshItems();
        Save();
    }

    private void SetWidth(double width)
    {
        _zone.Width = width;
        Width = width;
        Save();
    }

    private void SetActivation(string mode)
    {
        _layout.Settings.Activation = mode;
        RefreshItems();
        _onChanged();
    }

    // ------------------------------------------------------------- popup « + »

    private void ShowAddPopup(FrameworkElement anchor)
    {
        if (_addPopup is { IsOpen: true })
        {
            _addPopup.IsOpen = false;
            return;
        }

        // La recherche du popup a besoin du clavier : on rend la fenêtre
        // activable le temps de l'édition, puis on rétablit NOACTIVATE.
        _layer.SetNoActivate(false);

        IReadOnlyList<ShortcutInfo> all = DesktopCatalog.Enumerate();
        var inZone = new HashSet<string>(
            _zone.Items.Select(i => i.Path), StringComparer.OrdinalIgnoreCase);

        var search = new TextBox
        {
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 8),
            BorderThickness = new Thickness(1),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.18),
            Background = ColorUtil.Brush("#000000", 0.35),
            Foreground = Brushes.White,
            CaretBrush = Brushes.White,
            FontSize = 12
        };

        var list = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = list,
            MaxHeight = 340,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        FrameworkElement BuildRow(ShortcutInfo shortcut)
        {
            BitmapSource? icon = null;
            try { icon = IconExtractor.Get(shortcut.Path, 28); } catch { }

            var content = new StackPanel { Orientation = Orientation.Horizontal };

            if (icon is not null)
                content.Children.Add(new Image
                {
                    Source = icon,
                    Width = 18,
                    Height = 18,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });

            content.Children.Add(new TextBlock
            {
                Text = shortcut.Name,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });

            var check = new CheckBox
            {
                Content = content,
                IsChecked = inZone.Contains(shortcut.Path),
                Margin = new Thickness(2, 3, 2, 3),
                Foreground = Brushes.White
            };

            check.Click += (_, _) =>
            {
                if (check.IsChecked == true)
                {
                    if (inZone.Add(shortcut.Path))
                        _zone.Items.Add(new ItemConfig { Path = shortcut.Path });
                }
                else
                {
                    if (inZone.Remove(shortcut.Path))
                        _zone.Items.RemoveAll(i =>
                            i.Path.Equals(shortcut.Path, StringComparison.OrdinalIgnoreCase));
                }

                RefreshItems();
                Save();
            };

            return check;
        }

        void Rebuild()
        {
            list.Children.Clear();
            string filter = search.Text.Trim();

            foreach (ShortcutInfo shortcut in all)
            {
                if (filter.Length > 0 &&
                    !shortcut.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
                    continue;

                list.Children.Add(BuildRow(shortcut));
            }

            if (list.Children.Count == 0)
                list.Children.Add(new TextBlock
                {
                    Text = "Aucun raccourci trouvé.",
                    Foreground = ColorUtil.Brush("#FFFFFF", 0.5),
                    FontSize = 11.5,
                    Margin = new Thickness(4, 8, 4, 8)
                });
        }

        search.TextChanged += (_, _) => Rebuild();
        Rebuild();

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "Ajouter au tiroir",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.9),
            Margin = new Thickness(2, 0, 0, 10)
        });
        panel.Children.Add(search);
        panel.Children.Add(scroll);

        var body = new Border
        {
            Width = 320,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            Background = ColorUtil.Brush("#111119", 0.98),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = panel
        };

        _addPopup = new Popup
        {
            Child = body,
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            VerticalOffset = 6
        };

        _addPopup.Closed += (_, _) =>
        {
            _layer.SetNoActivate(true);
            _addPopup = null;
        };

        _addPopup.IsOpen = true;
        search.Focus();
    }

    private void Save() => _onChanged();
}
