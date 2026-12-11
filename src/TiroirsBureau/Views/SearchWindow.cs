using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TiroirsBureau.Interop;
using TiroirsBureau.Models;
using TiroirsBureau.Services;

namespace TiroirsBureau.Views;

/// <summary>
/// Recherche globale : filtre en direct les icônes de TOUS les tiroirs.
/// Entrée lance le premier résultat, Échap ferme.
/// </summary>
public sealed class SearchWindow : Window
{
    private readonly TextBox _box;
    private readonly StackPanel _results;
    private readonly List<(ItemConfig Item, string Zone)> _all = new();

    public SearchWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Width = 520;
        Height = 460;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        foreach (ZoneConfig zone in App.CurrentLayout.Zones)
            foreach (ItemConfig item in zone.Items)
                _all.Add((item, zone.Title));

        _box = new TextBox
        {
            FontSize = 15,
            Padding = new Thickness(10, 8, 10, 8),
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            CaretBrush = ColorUtil.Brush("#FFFFFF", 0.95)
        };

        _box.TextChanged += (_, _) => Refresh();

        var header = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = ColorUtil.Brush("#000000", 0.35),
            BorderThickness = new Thickness(1),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            Child = _box
        };

        _results = new StackPanel();

        var scroll = new ScrollViewer
        {
            Content = _results,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 10, 0, 0)
        };

        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(scroll);

        Content = new Border
        {
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(16),
            Background = ColorUtil.Brush("#13131C", 0.99),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.14),
            BorderThickness = new Thickness(1),
            Child = layout
        };

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            else if (e.Key == Key.Enter) { e.Handled = true; LaunchFirst(); }
        };

        // Un clic ailleurs (bureau compris) désactive la fenêtre : on ferme.
        Deactivated += (_, _) => Close();

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && !IsInteractive(e.OriginalSource))
                DragMove();
        };

        Loaded += (_, _) => { try { _box.Focus(); } catch { } };

        Refresh();
    }

    private static bool IsInteractive(object? source)
    {
        var current = source as DependencyObject;

        while (current is not null)
        {
            if (current is TextBox or ScrollViewer or Border { Child: StackPanel }) return true;
            if (current is Window) return false;
            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void Refresh()
    {
        _results.Children.Clear();

        string query = _box.Text.Trim();

        IEnumerable<(ItemConfig Item, string Zone)> matches = query.Length == 0
            ? _all.Take(12)
            : _all.Where(e => Name(e.Item).Contains(query, StringComparison.CurrentCultureIgnoreCase)
                              || e.Zone.Contains(query, StringComparison.CurrentCultureIgnoreCase));

        foreach ((ItemConfig item, string zone) in matches.Take(40))
            _results.Children.Add(Row(item, zone));

        if (_results.Children.Count == 0)
            _results.Children.Add(new TextBlock
            {
                Text = "Aucun résultat.",
                FontSize = 12,
                Foreground = ColorUtil.Brush("#FFFFFF", 0.45),
                Margin = new Thickness(6, 10, 6, 0)
            });
    }

    private static string Name(ItemConfig item) =>
        item.Label ?? Path.GetFileNameWithoutExtension(item.Path);

    private void LaunchFirst()
    {
        string query = _box.Text.Trim();

        IEnumerable<(ItemConfig Item, string Zone)> matches = query.Length == 0
            ? _all
            : _all.Where(e => Name(e.Item).Contains(query, StringComparison.CurrentCultureIgnoreCase));

        (ItemConfig Item, string Zone)? first = matches.Cast<(ItemConfig, string)?>().FirstOrDefault();
        if (first is null) return;

        Launch(first.Value.Item);
    }

    private UIElement Row(ItemConfig item, string zone)
    {
        BitmapSource? icon = null;
        try
        {
            if (File.Exists(item.Path) || Directory.Exists(item.Path))
                icon = IconCache.Get(item.Path, 32);
        }
        catch { }

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (icon is not null)
            content.Children.Add(new Image
            {
                Source = icon,
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock
        {
            Text = Name(item),
            FontSize = 12.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.92)
        });
        texts.Children.Add(new TextBlock
        {
            Text = zone,
            FontSize = 10,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.40)
        });

        content.Children.Add(texts);

        var row = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 2),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Child = content
        };

        row.MouseEnter += (_, _) => row.Background = ColorUtil.Brush("#FFFFFF", 0.08);
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Launch(item);
        };

        return row;
    }

    private void Launch(ItemConfig item)
    {
        try
        {
            Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
            Close();
        }
        catch
        {
            // cible disparue
        }
    }
}
