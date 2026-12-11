using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TiroirsBureau.Models;

namespace TiroirsBureau.Views;

/// <summary>Fenêtre « À propos », accessible depuis la bande de gestion.</summary>
public sealed class AboutWindow : Window
{
    public AboutWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        var panel = new StackPanel();

        panel.Children.Add(new TextBlock
        {
            Text = "TIROIRS BUREAU",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = ColorUtil.Brush("#89B4FA", 0.95)
        });

        panel.Children.Add(new TextBlock
        {
            Text = "Range ton bureau comme un écran Android",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0)
        });

        panel.Children.Add(new TextBlock
        {
            Text = $"Version {Version}",
            FontSize = 11.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.45),
            Margin = new Thickness(0, 4, 0, 0)
        });

        panel.Children.Add(Rule());

        panel.Children.Add(Row("Auteur", "Gicoth SINGBE"));
        panel.Children.Add(Row("Rôle", "Développeur"));
        panel.Children.Add(Row("Licence", "MIT"));
        panel.Children.Add(Row("Techno", ".NET 8 · WPF"));

        panel.Children.Add(new TextBlock
        {
            Text = "Les fichiers ne quittent jamais le bureau : l'application n'est qu'une vue. " +
                   "La désinstaller remet tout comme avant.",
            FontSize = 11.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.55),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 14, 0, 0),
            LineHeight = 17
        });

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };

        buttons.Children.Add(Link("Dépôt GitHub", "https://github.com/"));
        buttons.Children.Add(Link("Fermer", null, primary: true));

        panel.Children.Add(buttons);

        Content = new Border
        {
            Width = 420,
            Padding = new Thickness(24),
            CornerRadius = new CornerRadius(16),
            Background = ColorUtil.Brush("#13131C", 0.99),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = panel
        };

        var frame = (Border)Content;
        frame.Measure(new Size(420, double.PositiveInfinity));
        Width = 420;
        Height = Math.Ceiling(frame.DesiredSize.Height);

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (IsNoDrag(e.OriginalSource)) return;
            DragMove();
        };

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }

    public static string Version =>
        Assembly.GetExecutingAssembly().GetName().Version is { } version
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : "0.0.0";

    private static UIElement Rule() => new Border
    {
        Height = 1,
        Margin = new Thickness(0, 16, 0, 14),
        Background = ColorUtil.Brush("#FFFFFF", 0.10)
    };

    private static UIElement Row(string label, string value)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var left = new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.40)
        };

        var right = new TextBlock
        {
            Text = value,
            FontSize = 11.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.85)
        };

        Grid.SetColumn(left, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);

        return grid;
    }

    private UIElement Link(string text, string? url, bool primary = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = primary ? ColorUtil.Brush("#0E1410") : ColorUtil.Brush("#FFFFFF", 0.85)
        };

        var button = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16, 8, 16, 8),
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = Cursors.Hand,
            Background = primary
                ? ColorUtil.Brush("#A6E3A1")
                : ColorUtil.Brush("#FFFFFF", 0.08),
            Child = label,
            Tag = "nodrag"
        };

        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;

            if (url is null)
            {
                Close();
                return;
            }

            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        };

        return button;
    }

    private static bool IsNoDrag(object? source)
    {
        var current = source as DependencyObject;

        while (current is not null)
        {
            if (current is FrameworkElement { Tag: string tag } && tag == "nodrag")
                return true;

            if (current is Window) return false;

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }
}
