using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TiroirsBureau.Models;

namespace TiroirsBureau.Views;

/// <summary>
/// Boîte de dialogue à choix multiple. Renvoie l'index du bouton cliqué,
/// ou -1 si la fenêtre a été fermée autrement. Le dernier bouton est le
/// bouton principal (mis en avant).
/// </summary>
public sealed class ChoiceDialog : Window
{
    private ChoiceDialog()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
    }

    public static int Ask(string title, string message, params string[] options)
    {
        var dialog = new ChoiceDialog();
        int result = -1;

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };

        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            bool primary = i == options.Length - 1;

            buttons.Children.Add(Button(options[i], primary, () =>
            {
                result = index;
                dialog.Close();
            }));
        }

        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 12,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.65),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 18,
            Margin = new Thickness(0, 8, 0, 0)
        });
        content.Children.Add(buttons);

        var frame = new Border
        {
            Width = 400,
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(16),
            Background = ColorUtil.Brush("#13131C", 0.99),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = content
        };

        frame.Measure(new Size(400, double.PositiveInfinity));
        dialog.Width = 400;
        dialog.Height = Math.Ceiling(frame.DesiredSize.Height);
        dialog.Content = frame;

        dialog.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (IsNoDrag(e.OriginalSource)) return;
            dialog.DragMove();
        };

        dialog.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) dialog.Close();
        };

        dialog.ShowDialog();
        return result;
    }

    private static UIElement Button(string text, bool primary, Action onClick)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = primary ? ColorUtil.Brush("#0E1410") : ColorUtil.Brush("#FFFFFF", 0.85)
        };

        var button = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16, 8, 16, 8),
            Margin = new Thickness(8, 0, 0, 0),
            Cursor = Cursors.Hand,
            Background = primary ? ColorUtil.Brush("#A6E3A1") : ColorUtil.Brush("#FFFFFF", 0.08),
            Child = label,
            Tag = "nodrag"
        };

        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return button;
    }

    private static bool IsNoDrag(object? source)
    {
        var current = source as DependencyObject;

        while (current is not null)
        {
            if (current is FrameworkElement { Tag: string tag } && tag == "nodrag") return true;
            if (current is Window) return false;

            current = current is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }
}
