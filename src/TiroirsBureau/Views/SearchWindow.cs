using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TidyDesk.Interop;
using TidyDesk.Models;
using TidyDesk.Services;

namespace TidyDesk.Views;

/// <summary>
/// Recherche globale : filtre en direct les icônes de TOUS les tiroirs.
/// Entrée lance le premier résultat, Échap ferme.
/// </summary>
public sealed class SearchWindow : Window
{
    private readonly TextBox _box;
    private readonly StackPanel _results;
    private readonly List<(ItemConfig Item, string Zone)> _all = new();
    private readonly bool _everything;
    private readonly List<string> _computerHits = new();
    private bool _closing;

    public SearchWindow()
    {
        _everything = EverythingSearch.Available;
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

        if (_everything)
        {
            var note = new TextBlock
            {
                Text = "Ordinateur inclus  ·  via Everything",
                FontSize = 10,
                Foreground = ColorUtil.Brush("#A6E3A1", 0.75),
                Margin = new Thickness(4, 6, 0, 0)
            };

            DockPanel.SetDock(note, Dock.Top);
            layout.Children.Add(note);
        }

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
        Deactivated += (_, _) =>
        {
            if (_closing) return;

            _closing = true;
            try { Close(); } catch { }
        };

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
        _computerHits.Clear();

        string query = _box.Text.Trim();

        IEnumerable<(ItemConfig Item, string Zone)> matches = query.Length == 0
            ? _all.Take(12)
            : _all.Where(e => Name(e.Item).Contains(query, StringComparison.CurrentCultureIgnoreCase)
                              || e.Zone.Contains(query, StringComparison.CurrentCultureIgnoreCase));

        List<(ItemConfig Item, string Zone)> tiroirs = matches.Take(40).ToList();

        foreach ((ItemConfig item, string zone) in tiroirs)
            _results.Children.Add(Row(item, zone));

        // Portée « ordinateur », uniquement si Everything est disponible.
        if (_everything && query.Length >= 2)
        {
            IReadOnlyList<string> found = EverythingSearch.Search(query, 12);

            if (found.Count > 0)
            {
                if (tiroirs.Count > 0)
                    _results.Children.Add(SectionTitle("ORDINATEUR  ·  Everything"));

                foreach (string path in found)
                {
                    _computerHits.Add(path);
                    _results.Children.Add(ComputerRow(path));
                }
            }
        }

        if (_results.Children.Count == 0)
            _results.Children.Add(new TextBlock
            {
                Text = "Aucun résultat.",
                FontSize = 12,
                Foreground = ColorUtil.Brush("#FFFFFF", 0.45),
                Margin = new Thickness(6, 10, 6, 0)
            });
    }

    private static UIElement SectionTitle(string text) => new TextBlock
    {
        Text = text,
        FontSize = 9.5,
        FontWeight = FontWeights.Bold,
        Foreground = ColorUtil.Brush("#FFFFFF", 0.35),
        Margin = new Thickness(8, 14, 8, 6)
    };

    private UIElement ComputerRow(string path)
    {
        BitmapSource? icon = null;
        try { icon = IconCache.Get(path, 32); } catch { }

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
            Text = Path.GetFileName(path),
            FontSize = 12.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.92),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 400
        });
        texts.Children.Add(new TextBlock
        {
            Text = Path.GetDirectoryName(path) ?? string.Empty,
            FontSize = 10,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.40),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 400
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
            LaunchPath(path);
        };

        return row;
    }

    private void LaunchPath(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            Close();
        }
        catch
        {
            // fichier disparu ou non exécutable
        }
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

        if (first is not null)
        {
            Launch(first.Value.Item);
            return;
        }

        if (_computerHits.Count > 0)
            LaunchPath(_computerHits[0]);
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
