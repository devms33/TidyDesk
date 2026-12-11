using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TiroirsBureau.Models;

namespace TiroirsBureau.Views;

/// <summary>
/// Panneau de personnalisation d'un tiroir. Chaque réglage s'applique
/// immédiatement (mode « live ») : on clique, on voit, on ajuste.
/// </summary>
public sealed class OptionsPanel : StackPanel
{
    private readonly Layout _layout;
    private readonly ZoneConfig _zone;
    private readonly Action _apply;
    private readonly Action _addIcons;
    private readonly Action _createZone;
    private readonly Action _deleteZone;

    public OptionsPanel(
        Layout layout,
        ZoneConfig zone,
        Action apply,
        Action addIcons,
        Action createZone,
        Action deleteZone)
    {
        _layout = layout;
        _zone = zone;
        _apply = apply;
        _addIcons = addIcons;
        _createZone = createZone;
        _deleteZone = deleteZone;

        Build();
    }

    private void Build()
    {
        Children.Clear();

        Children.Add(Header("PERSONNALISATION"));

        Children.Add(Label("Transparence"));
        Children.Add(Row(
            Chip("40", _zone.Style.Opacity == 0.40, () => Set(s => s.Opacity = 0.40)),
            Chip("55", _zone.Style.Opacity == 0.55, () => Set(s => s.Opacity = 0.55)),
            Chip("70", _zone.Style.Opacity == 0.70, () => Set(s => s.Opacity = 0.70)),
            Chip("85", _zone.Style.Opacity == 0.85, () => Set(s => s.Opacity = 0.85)),
            Chip("100", _zone.Style.Opacity >= 0.99, () => Set(s => s.Opacity = 1.00))));

        Children.Add(Label("Couleur d'accent"));
        Children.Add(Row(
            Swatch("#89B4FA"), Swatch("#CBA6F7"), Swatch("#A6E3A1"),
            Swatch("#F9E2AF"), Swatch("#FAB387"), Swatch("#F38BA8"),
            Swatch("#94E2D5"), Swatch("#F5C2E7")));

        Children.Add(Label("Disposition"));
        Children.Add(Row(
            Chip("Grille", _zone.Layout.Mode == "grid", () => SetLayout(l => l.Mode = "grid")),
            Chip("Rangée", _zone.Layout.Mode == "row", () => SetLayout(l => l.Mode = "row")),
            Chip("Colonne", _zone.Layout.Mode == "column", () => SetLayout(l => l.Mode = "column"))));

        Children.Add(Label("Alignement"));
        Children.Add(Row(
            Chip("Début", _zone.Layout.Align == "start", () => SetLayout(l => l.Align = "start")),
            Chip("Centre", _zone.Layout.Align == "center", () => SetLayout(l => l.Align = "center")),
            Chip("Fin", _zone.Layout.Align == "end", () => SetLayout(l => l.Align = "end"))));

        Children.Add(Label("Largeur"));
        Children.Add(Row(
            Chip("Étroit", _zone.Width <= 280, () => SetWidth(280)),
            Chip("Moyen", Math.Abs(_zone.Width - 360) < 1, () => SetWidth(360)),
            Chip("Large", Math.Abs(_zone.Width - 460) < 1, () => SetWidth(460)),
            Chip("XL", _zone.Width >= 560, () => SetWidth(560))));

        Children.Add(Label("Ouverture"));
        Children.Add(Row(
            Chip("Simple clic", _layout.Settings.Activation == "single", () => SetActivation("single")),
            Chip("Double-clic", _layout.Settings.Activation == "double", () => SetActivation("double"))));

        Children.Add(Label("Comportement"));
        Children.Add(Row(
            Chip("Verrouillé", _zone.Locked, () =>
            {
                _zone.Locked = !_zone.Locked;
                Commit();
            }),
            Chip("Ombre", _zone.Style.Shadow, () =>
            {
                _zone.Style.Shadow = !_zone.Style.Shadow;
                Commit();
            })));

        Children.Add(SeparatorLine());

        Children.Add(FullButton("＋   Ajouter des icônes", () =>
        {
            _addIcons();
        }));

        Children.Add(FullButton("＋   Nouveau tiroir", () =>
        {
            _createZone();
        }));

        Children.Add(FullButton("Supprimer ce tiroir", _deleteZone, danger: true));
        Children.Add(FullButton("Quitter TiroirsBureau", () => Application.Current.Shutdown()));
    }

    // ------------------------------------------------------------- réglages

    private void Set(Action<ZoneStyle> mutate)
    {
        mutate(_zone.Style);
        Commit();
    }

    private void SetLayout(Action<ZoneLayout> mutate)
    {
        mutate(_zone.Layout);
        Commit();
    }

    private void SetWidth(double width)
    {
        _zone.Width = width;
        Commit();
    }

    private void SetActivation(string mode)
    {
        _layout.Settings.Activation = mode;
        Commit();
    }

    private void Commit()
    {
        _apply();
        Build();
    }

    // ------------------------------------------------------------- widgets

    private static TextBlock Header(string text) => new()
    {
        Text = text,
        FontSize = 10.5,
        FontWeight = FontWeights.Bold,
        Foreground = ColorUtil.Brush("#A6E3A1", 0.9),
        Margin = new Thickness(2, 0, 0, 10)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 10.5,
        Foreground = ColorUtil.Brush("#FFFFFF", 0.45),
        Margin = new Thickness(2, 6, 0, 5)
    };

    private static Separator SeparatorLine() => new()
    {
        Margin = new Thickness(0, 10, 0, 8),
        Background = ColorUtil.Brush("#FFFFFF", 0.10),
        Height = 1
    };

    private static WrapPanel Row(params UIElement[] children)
    {
        var panel = new WrapPanel();
        foreach (UIElement child in children) panel.Children.Add(child);
        return panel;
    }

    private UIElement Chip(string text, bool active, Action onClick)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            Foreground = active ? ColorUtil.Brush("#101018") : ColorUtil.Brush("#FFFFFF", 0.85)
        };

        var chip = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 4, 9, 4),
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
            onClick();
        };

        return chip;
    }

    private UIElement Swatch(string hex)
    {
        bool active = string.Equals(_zone.Style.Accent, hex, StringComparison.OrdinalIgnoreCase);

        var swatch = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Margin = new Thickness(0, 0, 6, 6),
            Background = ColorUtil.Brush(hex),
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(2),
            BorderBrush = active
                ? ColorUtil.Brush("#FFFFFF", 0.9)
                : ColorUtil.Brush("#000000", 0.0)
        };

        swatch.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            _zone.Style.Accent = hex;
            Commit();
        };

        return swatch;
    }

    private UIElement FullButton(string text, Action onClick, bool danger = false)
    {
        var label = new TextBlock
        {
            Text = text,
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = danger
                ? ColorUtil.Brush("#F38BA8", 0.95)
                : ColorUtil.Brush("#FFFFFF", 0.90)
        };

        var button = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 3, 0, 3),
            Cursor = Cursors.Hand,
            Background = ColorUtil.Brush("#FFFFFF", 0.07),
            Child = label
        };

        button.MouseEnter += (_, _) => button.Background = ColorUtil.Brush("#FFFFFF", 0.12);
        button.MouseLeave += (_, _) => button.Background = ColorUtil.Brush("#FFFFFF", 0.07);

        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };

        return button;
    }
}
