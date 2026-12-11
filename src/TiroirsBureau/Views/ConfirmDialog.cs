using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TidyDesk.Models;
using TidyDesk.Services;

namespace TidyDesk.Views;

/// <summary>
/// Boîte de confirmation maison : elle doit pouvoir prendre le focus, donc
/// c'est une fenêtre normale (les tiroirs, eux, sont non activables).
/// </summary>
public sealed class ConfirmDialog : Window
{
    private ConfirmDialog()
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

    public static bool Ask(
        string title,
        string message,
        string confirmLabel = "Confirmer",
        bool danger = true)
    {
        var dialog = new ConfirmDialog();
        bool confirmed = false;

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            TextWrapping = TextWrapping.Wrap
        };

        var messageBlock = new TextBlock
        {
            Text = message,
            FontSize = 12,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.65),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
            LineHeight = 18
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 20, 0, 0)
        };

        buttons.Children.Add(Button(L.Cancel, false, () => dialog.Close()));

        buttons.Children.Add(Button(confirmLabel, true, () =>
        {
            confirmed = true;
            dialog.Close();
        }, danger));

        var content = new StackPanel();
        content.Children.Add(titleBlock);
        content.Children.Add(messageBlock);
        content.Children.Add(buttons);

        dialog.Content = new Border
        {
            Width = 380,
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(16),
            Background = ColorUtil.Brush("#13131C", 0.99),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = content
        };

        var frame = (Border)dialog.Content;
        frame.Measure(new Size(380, double.PositiveInfinity));
        dialog.Width = 380;
        dialog.Height = Math.Ceiling(frame.DesiredSize.Height);

        dialog.MouseLeftButtonDown += (_, e) =>
        {
            // DragMove capture la souris et avale le clic : il ne doit
            // s'appliquer qu'au fond, jamais sur un bouton.
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (IsNoDrag(e.OriginalSource)) return;
            dialog.DragMove();
        };

        dialog.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) dialog.Close();
        };

        dialog.ShowDialog();
        return confirmed;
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

    private static UIElement Button(string text, bool primary, Action onClick, bool danger = false)
    {
        var foreground = primary
            ? (danger ? ColorUtil.Brush("#1A0E12") : ColorUtil.Brush("#0E1410"))
            : ColorUtil.Brush("#FFFFFF", 0.85);

        var background = primary
            ? (danger ? ColorUtil.Brush("#F38BA8") : ColorUtil.Brush("#A6E3A1"))
            : ColorUtil.Brush("#FFFFFF", 0.08);

        var label = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = foreground
        };

        var button = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(16, 8, 16, 8),
            Margin = new Thickness(8, 0, 0, 0),
            Background = background,
            Cursor = Cursors.Hand,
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
}
