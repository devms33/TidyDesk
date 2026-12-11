using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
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
    private const string NoDrag = "nodrag";

    private readonly Layout _layout;
    private readonly ZoneConfig _zone;
    private readonly Action _onChanged;
    private readonly DesktopLayer _layer;

    private readonly Border _frame;
    private readonly TextBlock _title;
    private readonly TextBlock _chevron;
    private readonly Border _plusButton;
    private readonly Border _optionsButton;
    private readonly System.Windows.Shapes.Rectangle _accent;
    private readonly Grid _content;
    private readonly ScrollViewer _itemsScroll;
    private readonly Grid _itemsHost;

    private Panel _itemsPanel;
    private bool _dragging;
    private Point _dragOffset;
    private Popup? _addPopup;
    private Popup? _optionsPopup;
    private Popup? _sizePopup;

    private StackPanel _titleHost = null!;
    private Border _titleBorder = null!;
    private bool _renaming;
    private DateTime _lastTitleClick = DateTime.MinValue;
    private double _dragStartX;
    private double _dragStartY;
    private IReadOnlyDictionary<ZoneConfig, Point>? _magnetSnapshot;

    private ItemConfig? _pressItem;
    private ItemConfig? _dragItem;
    private Point _pressPoint;
    private bool _pressing;
    private string _itemsFingerprint = "";

    [Flags]
    private enum Edges
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8
    }

    private bool _resizing;
    private Edges _resizeEdges;
    private Point _resizeStart;
    private Rect _resizeRect;

    public ZoneConfig Zone => _zone;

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
        _plusButton = BuildIconButton("+", "Ajouter des icônes", 15, () => ShowAddPopup(_plusButton));
        _optionsButton = BuildIconButton("⚙", "Personnaliser", 13, () => ShowOptions(_optionsButton));

        _accent = new System.Windows.Shapes.Rectangle
        {
            Width = 3,
            Height = 14,
            RadiusX = 1.5,
            RadiusY = 1.5,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
            IsHitTestVisible = false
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
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var chevronButton = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Tag = NoDrag,
            Background = Brushes.Transparent,
            Child = _chevron,
            ToolTip = "Replier / déplier"
        };

        chevronButton.MouseEnter += (_, _) => chevronButton.Background = ColorUtil.Brush("#FFFFFF", 0.16);
        chevronButton.MouseLeave += (_, _) => chevronButton.Background = Brushes.Transparent;
        chevronButton.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            _zone.Collapsed = !_zone.Collapsed;
            ApplyCollapsed();
            Save();
        };

        _titleBorder = new Border
        {
            Background = Brushes.Transparent,
            Child = _title,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Double-clic pour renommer"
        };

        _titleBorder.MouseLeftButtonDown += (_, e) =>
        {
            // Détection maison : le ClickCount de WPF n'est pas fiable dans une
            // fenêtre non activable.
            DateTime now = DateTime.UtcNow;
            bool doubleClick = (now - _lastTitleClick).TotalMilliseconds < 450;
            _lastTitleClick = doubleClick ? DateTime.MinValue : now;

            if (!doubleClick) return;

            e.Handled = true;
            BeginRename();
        };

        var titleLeft = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent
        };
        titleLeft.Children.Add(_plusButton);
        titleLeft.Children.Add(_accent);
        titleLeft.Children.Add(_titleBorder);
        _titleHost = titleLeft;

        var titleRight = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent
        };
        titleRight.Children.Add(_optionsButton);
        titleRight.Children.Add(chevronButton);

        var titleBar = new Grid { Height = TitleBarHeight, Margin = new Thickness(10, 0, 10, 0), Background = Brushes.Transparent };
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(titleLeft, 0);
        Grid.SetColumn(titleRight, 1);
        titleBar.Children.Add(titleLeft);
        titleBar.Children.Add(titleRight);

        // Toute la largeur de la barre déplace la fenêtre, sauf les boutons.
        titleBar.MouseLeftButtonDown += OnTitleMouseDown;
        titleBar.MouseMove += OnTitleMouseMove;
        titleBar.MouseLeftButtonUp += OnTitleMouseUp;

        // ---- contenu -------------------------------------------------------
        _itemsPanel = CreateItemsPanel();
        _itemsHost = new Grid();
        _itemsHost.Children.Add(_itemsPanel);

        _itemsScroll = new ScrollViewer
        {
            Content = _itemsHost,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            PanningMode = PanningMode.VerticalOnly
        };

        // La molette doit fonctionner même sans focus clavier.
        _itemsScroll.PreviewMouseWheel += (_, e) =>
        {
            _itemsScroll.ScrollToVerticalOffset(_itemsScroll.VerticalOffset - e.Delta / 3.0);
            e.Handled = true;
        };

        _content = new Grid();
        _content.Children.Add(_itemsScroll);

        // Une Grid (et non un StackPanel) : le cadre doit remplir toute la
        // hauteur de la fenêtre, sinon le bas devient transparent et les clics
        // traversent vers le bureau.
        var rootGrid = new Grid();
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        Grid.SetRow(titleBar, 0);
        Grid.SetRow(_content, 1);
        rootGrid.Children.Add(titleBar);
        rootGrid.Children.Add(_content);

        _frame = new Border { Child = rootGrid, BorderThickness = new Thickness(1) };

        // Clic droit = même panneau que l'engrenage (pas de ContextMenu natif :
        // il ne se comporte pas correctement sur une fenêtre non activable).
        _frame.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowOptions(_optionsButton);
        };

        var windowRoot = new Grid();
        windowRoot.Children.Add(_frame);
        windowRoot.Children.Add(BuildResizeOverlay());
        Content = windowRoot;

        ApplyStyle();
        ApplyCollapsed();
        RefreshItems();

        Loaded += (_, _) =>
        {
            _layer.Attach();
            EnableNativeDrop();
        };

        MouseMove += OnWindowMouseMove;
        MouseLeftButtonUp += OnWindowMouseUp;
    }

    // ------------------------------------------------------------- glisser entre tiroirs

    private void OnWindowMouseMove(object sender, MouseEventArgs e)
    {
        if (!_pressing || _pressItem is null || _dragItem is not null) return;

        Point position = e.GetPosition(this);

        if (Math.Abs(position.X - _pressPoint.X) < 8 && Math.Abs(position.Y - _pressPoint.Y) < 8)
            return;

        _dragItem = _pressItem;
        Cursor = Cursors.SizeAll;
        CaptureMouse();
    }

    private void OnWindowMouseUp(object sender, MouseButtonEventArgs e)
    {
        _pressing = false;
        _pressItem = null;

        if (_dragItem is null) return;

        ItemConfig dragged = _dragItem;
        _dragItem = null;

        ReleaseMouseCapture();
        Cursor = Cursors.Arrow;

        try
        {
            Point screen = PointToScreen(e.GetPosition(this));
            IntPtr hwnd = Native.WindowFromPoint(new Native.POINT
            {
                X = (int)screen.X,
                Y = (int)screen.Y
            });

            ZoneWindow? target = App.ZoneWindowAt(hwnd);

            if (target is null || ReferenceEquals(target, this)) return;

            target.AcceptDrop(dragged);

            _zone.Items.Remove(dragged);
            RefreshItems();
            Save();
        }
        catch
        {
            // un dépôt raté ne doit rien casser
        }
    }

    /// <summary>Reçoit une icône glissée depuis un autre tiroir.</summary>
    public void AcceptDrop(ItemConfig item)
    {
        if (_zone.Items.Any(i => i.Path.Equals(item.Path, StringComparison.OrdinalIgnoreCase)))
            return;

        _zone.Items.Add(item);
        RefreshItems();
        AutoGrow();
        Save();
    }

    /// <summary>
    /// Accepte le glisser-déposer depuis l'Explorateur via WM_DROPFILES.
    /// N'utilise pas AllowDrop : celui-ci empêche les clics droits.
    /// </summary>
    private void EnableNativeDrop()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        Native.DragAcceptFiles(hwnd, true);

        HwndSource? source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(DropProc);
    }

    private IntPtr DropProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != Native.WM_DROPFILES) return IntPtr.Zero;

        handled = true;

        try
        {
            AddPaths(Native.ReadDroppedFiles(wParam));
        }
        catch
        {
            // un dépôt raté ne doit pas casser la fenêtre
        }

        return IntPtr.Zero;
    }

    private void AddPaths(IEnumerable<string> paths)
    {
        bool added = false;

        foreach (string path in paths)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            if (_zone.Items.Any(i => i.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;

            _zone.Items.Add(new ItemConfig { Path = path });
            added = true;
        }

        if (!added) return;

        RefreshItems();
        AutoGrow();
        Save();
    }

    /// <summary>Agrandit le tiroir quand des icônes sont ajoutées.</summary>
    private void AutoGrow()
    {
        if (_zone.Collapsed) return;

        double available = Math.Max(80, ActualWidth - 2 * _zone.Layout.Padding - 12);
        _itemsPanel.Measure(new Size(available, double.PositiveInfinity));

        double needed = TitleBarHeight + _zone.Layout.Padding + _itemsPanel.DesiredSize.Height + 4;
        double maxHeight = SystemParameters.PrimaryScreenHeight - Top - 60;

        needed = Math.Min(needed, Math.Max(120, maxHeight));

        if (needed <= Height + 1) return;

        Height = Math.Round(needed);
        _zone.Height = Height;
    }

    // ------------------------------------------------------------- apparence

    private Border BuildIconButton(string glyph, string tooltip, double fontSize, Action onClick)
    {
        var text = new TextBlock
        {
            Text = glyph,
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        var button = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(6),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Child = text,
            ToolTip = tooltip,
            Tag = NoDrag,
            Background = Brushes.Transparent
        };

        button.MouseEnter += (_, _) => button.Background = ColorUtil.Brush("#FFFFFF", 0.16);
        button.MouseLeave += (_, _) => button.Background = Brushes.Transparent;
        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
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
        ((TextBlock)_optionsButton.Child).Foreground = ColorUtil.Brush(style.TitleColor, 0.65);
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
        _itemsFingerprint = Fingerprint();
    }

    /// <summary>
    /// Empreinte du contenu : si seule la couleur change, on n'a aucune raison
    /// de reconstruire les tuiles (et donc de réextraire les icônes).
    /// </summary>
    private string Fingerprint() =>
        $"{_zone.Layout.Mode}|{_zone.Layout.Align}|{_zone.Layout.IconSize}|" +
        $"{_zone.Layout.Gap}|{_zone.Layout.Padding}|" +
        string.Join(';', _zone.Items.Select(i => i.Path));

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
            if (File.Exists(item.Path) || System.IO.Directory.Exists(item.Path))
                icon = IconCache.Get(item.Path, (int)Math.Round(iconSize * 1.5));
        }
        catch
        {
            // icône illisible : la tuile reste utilisable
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

        string label = item.Label ?? System.IO.Path.GetFileNameWithoutExtension(item.Path);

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

        // Double-clic sur le nom = régler la taille des icônes.
        DateTime lastLabelClick = DateTime.MinValue;
        text.Background = Brushes.Transparent;

        text.MouseLeftButtonDown += (_, e) =>
        {
            DateTime now = DateTime.UtcNow;
            bool doubleClick = (now - lastLabelClick).TotalMilliseconds < 450;
            lastLabelClick = doubleClick ? DateTime.MinValue : now;

            if (!doubleClick) return;

            e.Handled = true;
            ShowIconSizePopup(tile);
        };

        // Clic droit = vrai menu contextuel de l'Explorateur + « Retirer ».
        tile.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowItemMenu(item);
        };

        // Suivi de l'appui : sert à détecter un glissement vers un autre tiroir.
        tile.MouseLeftButtonDown += (_, e) =>
        {
            if (IsDescendantOf(e.OriginalSource, text)) return;

            _pressItem = item;
            _pressPoint = e.GetPosition(this);
            _pressing = true;
        };

        DateTime lastTileClick = DateTime.MinValue;

        if (_layout.Settings.Activation == "single")
        {
            tile.MouseLeftButtonUp += (_, e) =>
            {
                if (_dragItem is not null) return;
                if (IsDescendantOf(e.OriginalSource, text)) return;
                e.Handled = true;
                Launch(item);
            };
        }
        else
        {
            tile.MouseLeftButtonDown += (_, e) =>
            {
                if (_dragItem is not null) return;
                if (IsDescendantOf(e.OriginalSource, text)) return;

                DateTime now = DateTime.UtcNow;
                bool doubleClick = (now - lastTileClick).TotalMilliseconds < 450;
                lastTileClick = doubleClick ? DateTime.MinValue : now;

                if (!doubleClick) return;

                e.Handled = true;
                Launch(item);
            };
        }

        return tile;
    }

    private static bool IsApplication(DesktopEntry entry)
    {
        if (entry.IsFolder) return false;

        string extension = System.IO.Path.GetExtension(entry.Path).ToLowerInvariant();
        return extension is ".lnk" or ".exe" or ".url" or ".appref-ms" or ".msi" or ".bat" or ".cmd";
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

    private static bool IsNoDrag(object? source)
    {
        var current = source as DependencyObject;

        while (current is not null)
        {
            if (current is FrameworkElement { Tag: string tag } && tag == NoDrag)
                return true;

            if (current is Grid) break; // on est remonté jusqu'à la barre

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void OnTitleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_zone.Locked) return;
        if (IsNoDrag(e.OriginalSource)) return;

        _dragging = true;
        _dragOffset = e.GetPosition(this);
        _dragStartX = Left;
        _dragStartY = Top;
        _magnetSnapshot = _layout.Settings.MagnetAll ? App.SnapshotPositions() : null;
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void OnTitleMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;

        Point screen = PointToScreen(e.GetPosition(this));
        DpiScale dpi = VisualTreeHelper.GetDpi(this);

        double targetLeft = screen.X / dpi.DpiScaleX - _dragOffset.X;
        double targetTop = screen.Y / dpi.DpiScaleY - _dragOffset.Y;

        // Mode aimanté : le groupe entier suit le mouvement.
        if (_magnetSnapshot is not null)
        {
            Left = targetLeft;
            Top = targetTop;
            App.OffsetOthers(_zone, Left - _dragStartX, Top - _dragStartY, _magnetSnapshot);
            return;
        }

        List<Rect> others = App.OtherRects(_zone).ToList();

        // Déjà en chevauchement (après un redimensionnement, une création…) :
        // on laisse sortir librement, sinon le tiroir serait prisonnier.
        if (others.Any(o => ScreenLayout.Overlaps(new Rect(Left, Top, Width, Height), o)))
        {
            Left = targetLeft;
            Top = targetTop;
            return;
        }

        // Blocage axe par axe : on glisse le long de l'autre tiroir au lieu
        // de le traverser.
        if (!Collides(targetLeft, Top)) Left = targetLeft;
        if (!Collides(Left, targetTop)) Top = targetTop;
    }

    private bool Collides(double left, double top) =>
        App.OtherRects(_zone).Any(o =>
            ScreenLayout.Overlaps(new Rect(left, top, Width, Height), o));

    private static double SnapEdge(double value) =>
        Math.Round(value / ScreenLayout.GridSize) * ScreenLayout.GridSize;

    private void OnTitleMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;

        _dragging = false;
        bool magnetic = _magnetSnapshot is not null;
        _magnetSnapshot = null;

        ((UIElement)sender).ReleaseMouseCapture();

        if (magnetic)
        {
            // Le groupe a bougé d'un bloc : rien à résoudre, on aligne juste.
            _zone.X = Left;
            _zone.Y = Top;
            App.SnapGroup();
            Save();
            return;
        }

        // On ne lâche pas le tiroir n'importe où : la grille invisible
        // cherche le créneau libre le plus proche.
        var proposed = new Rect(Left, Top, Width, Height);
        Rect resolved = ScreenLayout.Resolve(proposed, App.OtherRects(_zone));

        Left = resolved.X;
        Top = resolved.Y;
        _zone.X = resolved.X;
        _zone.Y = resolved.Y;

        Save();
    }

    // ------------------------------------------------------------- redimension

    private FrameworkElement BuildResizeOverlay()
    {
        var overlay = new Grid();

        Border Strip(Edges edges, Cursor cursor, double width, double height,
            HorizontalAlignment horizontal, VerticalAlignment vertical, Thickness margin)
        {
            var strip = new Border
            {
                Width = width,
                Height = height,
                HorizontalAlignment = horizontal,
                VerticalAlignment = vertical,
                Margin = margin,
                Background = Brushes.Transparent,
                Cursor = cursor
            };

            strip.MouseLeftButtonDown += (_, e) => BeginResize(edges, e);
            strip.MouseMove += OnResizeMove;
            strip.MouseLeftButtonUp += OnResizeEnd;

            return strip;
        }

        const double edge = 5;
        const double corner = 14;

        overlay.Children.Add(Strip(Edges.Top, Cursors.SizeNS, double.NaN, edge, HorizontalAlignment.Stretch, VerticalAlignment.Top, new Thickness(14, 0, 14, 0)));
        overlay.Children.Add(Strip(Edges.Bottom, Cursors.SizeNS, double.NaN, edge, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, new Thickness(14, 0, 14, 0)));
        overlay.Children.Add(Strip(Edges.Left, Cursors.SizeWE, edge, double.NaN, HorizontalAlignment.Left, VerticalAlignment.Stretch, new Thickness(0, 14, 0, 14)));
        overlay.Children.Add(Strip(Edges.Right, Cursors.SizeWE, edge, double.NaN, HorizontalAlignment.Right, VerticalAlignment.Stretch, new Thickness(0, 14, 0, 14)));

        overlay.Children.Add(Strip(Edges.Top | Edges.Left, Cursors.SizeNWSE, corner, corner, HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(0)));
        overlay.Children.Add(Strip(Edges.Top | Edges.Right, Cursors.SizeNESW, corner, corner, HorizontalAlignment.Right, VerticalAlignment.Top, new Thickness(0)));
        overlay.Children.Add(Strip(Edges.Bottom | Edges.Left, Cursors.SizeNESW, corner, corner, HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(0)));
        overlay.Children.Add(Strip(Edges.Bottom | Edges.Right, Cursors.SizeNWSE, corner, corner, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0)));

        return overlay;
    }

    private void BeginResize(Edges edges, MouseButtonEventArgs e)
    {
        if (_zone.Collapsed && (edges & (Edges.Top | Edges.Bottom)) != 0)
        {
            _zone.Collapsed = false;
            ApplyCollapsed();
        }

        _resizing = true;
        _resizeEdges = edges;
        _resizeStart = PointToScreen(e.GetPosition(this));
        _resizeRect = new Rect(Left, Top, Width, Height);

        ((UIElement)e.Source).CaptureMouse();
        e.Handled = true;
    }

    private void OnResizeMove(object sender, MouseEventArgs e)
    {
        if (!_resizing) return;

        Point screen = PointToScreen(e.GetPosition(this));
        DpiScale dpi = VisualTreeHelper.GetDpi(this);

        double dx = (screen.X - _resizeStart.X) / dpi.DpiScaleX;
        double dy = (screen.Y - _resizeStart.Y) / dpi.DpiScaleY;

        Rect rect = _resizeRect;

        if (_resizeEdges.HasFlag(Edges.Left)) { rect.X += dx; rect.Width -= dx; }
        if (_resizeEdges.HasFlag(Edges.Top)) { rect.Y += dy; rect.Height -= dy; }
        if (_resizeEdges.HasFlag(Edges.Right)) rect.Width += dx;
        if (_resizeEdges.HasFlag(Edges.Bottom)) rect.Height += dy;

        if (rect.Width < ScreenLayout.MinWidth)
        {
            if (_resizeEdges.HasFlag(Edges.Left))
                rect.X = _resizeRect.Right - ScreenLayout.MinWidth;
            rect.Width = ScreenLayout.MinWidth;
        }

        if (rect.Height < ScreenLayout.MinHeight)
        {
            if (_resizeEdges.HasFlag(Edges.Top))
                rect.Y = _resizeRect.Bottom - ScreenLayout.MinHeight;
            rect.Height = ScreenLayout.MinHeight;
        }

        // On n'aligne que les bords réellement tirés : sinon un étirement
        // horizontal décalerait aussi la hauteur.
        double left = rect.X;
        double top = rect.Y;
        double right = rect.X + rect.Width;
        double bottom = rect.Y + rect.Height;

        if (_resizeEdges.HasFlag(Edges.Left)) left = SnapEdge(left);
        if (_resizeEdges.HasFlag(Edges.Right)) right = SnapEdge(right);
        if (_resizeEdges.HasFlag(Edges.Top)) top = SnapEdge(top);
        if (_resizeEdges.HasFlag(Edges.Bottom)) bottom = SnapEdge(bottom);

        rect = new Rect(left, top, Math.Max(ScreenLayout.MinWidth, right - left), Math.Max(ScreenLayout.MinHeight, bottom - top));

        // On ne s'étire pas dans un voisin.
        if (App.OtherRects(_zone).Any(o => ScreenLayout.Overlaps(rect, o)))
            return;

        Left = rect.X;
        Top = rect.Y;
        Width = rect.Width;
        Height = rect.Height;
    }

    private void OnResizeEnd(object sender, MouseButtonEventArgs e)
    {
        if (!_resizing) return;

        _resizing = false;
        ((UIElement)sender).ReleaseMouseCapture();

        _zone.X = Left;
        _zone.Y = Top;
        _zone.Width = Width;
        if (!_zone.Collapsed) _zone.Height = Height;

        Save();
    }

    // ------------------------------------------------------------- panneaux

    // ------------------------------------------------------------- renommage

    private void BeginRename()
    {
        if (_renaming) return;
        _renaming = true;

        // Une fenêtre non activable ne reçoit pas le clavier : on l'active
        // le temps de la saisie.
        _layer.SetNoActivate(false);
        try { Activate(); } catch { }

        var box = new TextBox
        {
            Text = _zone.Title,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            Background = ColorUtil.Brush("#000000", 0.45),
            BorderThickness = new Thickness(1),
            BorderBrush = ColorUtil.Brush(_zone.Style.Accent, 0.7),
            Padding = new Thickness(5, 1, 5, 1),
            MinWidth = 110,
            MaxWidth = 240
        };

        int index = _titleHost.Children.IndexOf(_titleBorder);
        if (index < 0) { _renaming = false; return; }

        _titleBorder.Child = box;

        bool closed = false;
        void Finish(bool save)
        {
            if (closed) return;
            closed = true;
            _renaming = false;

            if (save && !string.IsNullOrWhiteSpace(box.Text))
            {
                _zone.Title = box.Text.Trim();
                Title = _zone.Title;
            }

            _title.Text = _zone.Title.ToUpperInvariant();
            _titleBorder.Child = _title;
            _layer.SetNoActivate(true);
            Save();
        }

        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Finish(true); }
            else if (e.Key == Key.Escape) { e.Handled = true; Finish(false); }
        };

        box.LostFocus += (_, _) => Finish(true);

        try { box.Focus(); box.SelectAll(); } catch { }
    }

    // ------------------------------------------------------------- menu d'icône

    private void ShowItemMenu(ItemConfig item)
    {
        if (!File.Exists(item.Path) && !System.IO.Directory.Exists(item.Path))
        {
            // La cible a disparu : on propose simplement de retirer la tuile.
            if (!ConfirmDialog.Ask("Icône introuvable", $"{item.Label ?? item.Path}\n\nLe fichier n'existe plus. Retirer la tuile ?", "Retirer"))
                return;

            _zone.Items.Remove(item);
            RefreshItems();
            Save();
            return;
        }

        IntPtr hwnd = new WindowInteropHelper(this).Handle;

        // Le menu natif a besoin d'une fenêtre au premier plan pour se fermer
        // correctement au clic extérieur.
        _layer.SetNoActivate(false);

        try
        {
            var hook = new ShellContextMenu.MenuMessageHook(hwnd);
            bool remove = ShellContextMenu.Show(item.Path, hwnd, hook);

            if (remove)
            {
                int index = _zone.Items.IndexOf(item);
                _zone.Items.Remove(item);
                RefreshItems();
                Save();

                App.PushUndo(() =>
                {
                    _zone.Items.Insert(Math.Clamp(index, 0, _zone.Items.Count), item);
                    RefreshItems();
                    Save();
                });
            }
        }
        finally
        {
            _layer.SetNoActivate(true);
        }
    }

    // ------------------------------------------------------------- taille

    private void ShowIconSizePopup(FrameworkElement anchor)
    {
        if (_sizePopup is { IsOpen: true })
        {
            _sizePopup.IsOpen = false;
            return;
        }

        ClosePopups();

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "Taille des icônes",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.9),
            Margin = new Thickness(2, 0, 0, 10)
        });

        var row = new WrapPanel();

        foreach (double size in new[] { 28.0, 36, 44, 52, 64, 80 })
        {
            double value = size;
            bool active = Math.Abs(_zone.Layout.IconSize - value) < 0.5;

            var label = new TextBlock
            {
                Text = $"{value:0}",
                FontSize = 11.5,
                Foreground = active ? ColorUtil.Brush("#101018") : ColorUtil.Brush("#FFFFFF", 0.85)
            };

            var chip = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                Background = active
                    ? ColorUtil.Brush(_zone.Style.Accent, 1.0)
                    : ColorUtil.Brush("#FFFFFF", 0.08),
                Child = label
            };

            chip.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _zone.Layout.IconSize = value;
                RefreshItems();
                Save();
                ShowIconSizePopup(anchor);
            };

            row.Children.Add(chip);
        }

        panel.Children.Add(row);

        _sizePopup = BuildPopup(anchor, new Border { Width = 220, Child = panel });
        _sizePopup.Closed += (_, _) => _sizePopup = null;
        _sizePopup.IsOpen = true;
        PopupAutoCloser.Attach(_sizePopup, new WindowInteropHelper(this).Handle);
    }

    private static bool IsDescendantOf(object? source, DependencyObject ancestor)
    {
        var current = source as DependencyObject;

        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor)) return true;

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void ClosePopups()
    {
        if (_addPopup is not null) _addPopup.IsOpen = false;
        if (_optionsPopup is not null) _optionsPopup.IsOpen = false;
        if (_sizePopup is not null) _sizePopup.IsOpen = false;
    }

    private Popup BuildPopup(FrameworkElement anchor, FrameworkElement content)
    {
        var body = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(12),
            Background = ColorUtil.Brush("#111119", 0.98),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = content
        };

        return new Popup
        {
            Child = body,
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            VerticalOffset = 6
        };
    }

    private void ShowOptions(FrameworkElement anchor)
    {
        if (_optionsPopup is { IsOpen: true })
        {
            _optionsPopup.IsOpen = false;
            return;
        }

        ClosePopups();

        // Les contrôles ont besoin du clavier : on rend la fenêtre activable
        // le temps du panneau, puis on rétablit NOACTIVATE.
        _layer.SetNoActivate(false);

        var panel = new OptionsPanel(
            _layout,
            new[] { _zone },
            single: true,
            apply: ApplyAll,
            addIcons: () =>
            {
                ClosePopups();
                ShowAddPopup(_plusButton);
            },
            deleteZone: () => App.DeleteZone(_zone),
            rename: name =>
            {
                _zone.Title = name;
                _title.Text = name.ToUpperInvariant();
                Title = name;
                Save();
            });

        var scroll = new ScrollViewer
        {
            Content = panel,
            MaxHeight = 560,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        _optionsPopup = BuildPopup(anchor, new Border
        {
            Width = 296,
            Child = scroll
        });

        _optionsPopup.Closed += (_, _) =>
        {
            _layer.SetNoActivate(true);
            _optionsPopup = null;
        };

        _optionsPopup.IsOpen = true;
        PopupAutoCloser.Attach(_optionsPopup, new WindowInteropHelper(this).Handle);
    }

    private void ShowAddPopup(FrameworkElement anchor)
    {
        if (_addPopup is { IsOpen: true })
        {
            _addPopup.IsOpen = false;
            return;
        }

        ClosePopups();
        _layer.SetNoActivate(false);

        IReadOnlyList<DesktopEntry> onDesktop = DesktopCatalog.Enumerate();
        IReadOnlyList<DesktopEntry> installed = Array.Empty<DesktopEntry>();
        string category = "all";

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

        FrameworkElement BuildRow(DesktopEntry shortcut)
        {
            BitmapSource? icon = null;
            try { icon = IconCache.Get(shortcut.Path, 28); } catch { }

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
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = shortcut.IsFolder ? FontWeights.SemiBold : FontWeights.Normal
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
                AutoGrow();
                Save();
            };

            return check;
        }

        IEnumerable<DesktopEntry> Visible()
        {
            IEnumerable<DesktopEntry> source = category switch
            {
                "folders" => onDesktop.Where(e => e.IsFolder),
                "apps" => onDesktop.Where(IsApplication),
                "files" => onDesktop.Where(e => !e.IsFolder && !IsApplication(e)),
                "installed" => installed,
                _ => onDesktop
            };

            string query = search.Text.Trim();

            return query.Length == 0
                ? source
                : source.Where(e => e.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        }

        void Rebuild()
        {
            list.Children.Clear();

            foreach (DesktopEntry shortcut in Visible())
                list.Children.Add(BuildRow(shortcut));

            if (list.Children.Count == 0)
                list.Children.Add(new TextBlock
                {
                    Text = "Aucun élément trouvé.",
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

        var filterRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };

        void BuildFilters()
        {
            filterRow.Children.Clear();

            (string Key, string Label)[] filters =
            [
                ("all", "Tout"),
                ("folders", "Dossiers"),
                ("apps", "Applications"),
                ("installed", "Apps installées"),
                ("files", "Fichiers")
            ];

            foreach ((string key, string label) in filters)
            {
                string chosen = key;
                bool active = category == chosen;

                var chip = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 0, 5, 5),
                    Cursor = Cursors.Hand,
                    Background = active
                        ? ColorUtil.Brush(_zone.Style.Accent, 1.0)
                        : ColorUtil.Brush("#FFFFFF", 0.08),
                    Child = new TextBlock
                    {
                        Text = label,
                        FontSize = 11,
                        Foreground = active
                            ? ColorUtil.Brush("#101018")
                            : ColorUtil.Brush("#FFFFFF", 0.85)
                    }
                };

                chip.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    category = chosen;

                    if (chosen == "installed" && installed.Count == 0)
                        installed = DesktopCatalog.EnumerateInstalled();

                    BuildFilters();
                    Rebuild();
                };

                filterRow.Children.Add(chip);
            }
        }

        BuildFilters();

        var selectAll = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 8, 0, 0),
            Cursor = Cursors.Hand,
            Background = ColorUtil.Brush("#FFFFFF", 0.07),
            Child = new TextBlock
            {
                Text = "Tout sélectionner",
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = ColorUtil.Brush("#FFFFFF", 0.85)
            }
        };

        selectAll.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;

            foreach (DesktopEntry entry in Visible().ToList())
                if (inZone.Add(entry.Path))
                    _zone.Items.Add(new ItemConfig { Path = entry.Path });

            RefreshItems();
            AutoGrow();
            Save();
            Rebuild();
        };

        panel.Children.Add(filterRow);
        panel.Children.Add(search);
        panel.Children.Add(scroll);
        panel.Children.Add(selectAll);

        _addPopup = BuildPopup(anchor, new Border { Width = 320, Child = panel });

        _addPopup.Closed += (_, _) =>
        {
            _layer.SetNoActivate(true);
            _addPopup = null;
        };

        _addPopup.IsOpen = true;
        PopupAutoCloser.Attach(_addPopup, new WindowInteropHelper(this).Handle);

        // Le focus peut échouer sur une fenêtre non activable : ce n'est pas fatal.
        try { search.Focus(); } catch { }
    }

    private void ApplyAll()
    {
        _title.Text = _zone.Title.ToUpperInvariant();
        Title = _zone.Title;
        ApplyStyle();

        // Reconstruire les tuiles uniquement si le contenu a changé.
        if (Fingerprint() != _itemsFingerprint)
            RefreshItems();

        if (!_zone.Collapsed) _zone.Height = Height;
        Save();
    }

    /// <summary>Réapplique le modèle au tiroir (après un rangement global, par exemple).</summary>
    public void SyncFromModel()
    {
        Width = _zone.Width;
        Height = _zone.Collapsed ? TitleBarHeight : _zone.Height;
        Left = _zone.X;
        Top = _zone.Y;

        _title.Text = _zone.Title.ToUpperInvariant();
        Title = _zone.Title;

        ApplyStyle();
        ApplyCollapsed();
        RefreshItems();
    }

    /// <summary>Déplacement léger, sans reconstruire le contenu (mode aimanté).</summary>
    public void MoveTo(double x, double y)
    {
        Left = x;
        Top = y;
    }

    private void Save() => _onChanged();
}
