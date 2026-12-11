using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TidyDesk.Models;
using TidyDesk.Services;

namespace TidyDesk.Views;

/// <summary>Petite boîte de saisie de texte (nommer une configuration).</summary>
public sealed class TextPromptDialog : Window
{
    private TextPromptDialog()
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

    public static string? Ask(string title, string label, string initial = "")
    {
        var dialog = new TextPromptDialog();
        string? result = null;

        var box = new TextBox
        {
            Text = initial,
            FontSize = 12.5,
            Padding = new Thickness(9, 6, 9, 6),
            Margin = new Thickness(0, 10, 0, 0),
            BorderThickness = new Thickness(1),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.18),
            Background = ColorUtil.Brush("#000000", 0.35),
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
            CaretBrush = ColorUtil.Brush("#FFFFFF", 0.95)
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };

        buttons.Children.Add(Button(L.Cancel, false, () => dialog.Close()));

        void Accept()
        {
            result = box.Text.Trim();
            dialog.Close();
        }

        buttons.Children.Add(Button(L.Validate, true, Accept));

        var content = new StackPanel();
        content.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.95)
        });
        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 11.5,
            Foreground = ColorUtil.Brush("#FFFFFF", 0.55),
            Margin = new Thickness(0, 6, 0, 0)
        });
        content.Children.Add(box);
        content.Children.Add(buttons);

        var frame = new Border
        {
            Width = 380,
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(16),
            Background = ColorUtil.Brush("#13131C", 0.99),
            BorderBrush = ColorUtil.Brush("#FFFFFF", 0.12),
            BorderThickness = new Thickness(1),
            Child = content
        };

        frame.Measure(new Size(380, double.PositiveInfinity));
        dialog.Width = 380;
        dialog.Height = Math.Ceiling(frame.DesiredSize.Height);
        dialog.Content = frame;

        dialog.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (IsNoDrag(e.OriginalSource)) return;
            dialog.DragMove();
        };

        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { e.Handled = true; Accept(); }
            else if (e.Key == Key.Escape) { e.Handled = true; dialog.Close(); }
        };

        dialog.Loaded += (_, _) =>
        {
            try { box.Focus(); box.SelectAll(); } catch { }
        };

        dialog.ShowDialog();
        return string.IsNullOrWhiteSpace(result) ? null : result;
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
