using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TidyDesk.Models;
using TidyDesk.Services;

namespace TidyDesk.Views;

/// <summary>
/// Panneau de personnalisation. Il peut viser un seul tiroir ou tous les
/// tiroirs à la fois : chaque réglage s'applique immédiatement (mode « live »).
/// </summary>
public sealed class OptionsPanel : StackPanel
{
    private readonly Layout _layout;
    private readonly IReadOnlyList<ZoneConfig> _zones;
    private readonly bool _single;
    private readonly Action _apply;
    private readonly Action? _addIcons;
    private readonly Action? _deleteZone;
    private readonly Action<string>? _rename;
    private readonly Action? _reset;
    private readonly Action? _barApply;

    public OptionsPanel(
        Layout layout,
        IReadOnlyList<ZoneConfig> zones,
        bool single,
        Action apply,
        Action? addIcons = null,
        Action? deleteZone = null,
        Action<string>? rename = null,
        Action? reset = null,
        Action? barApply = null)
    {
        _layout = layout;
        _zones = zones;
        _single = single;
        _apply = apply;
        _addIcons = addIcons;
        _deleteZone = deleteZone;
        _rename = rename;
        _reset = reset;
        _barApply = barApply;

        Build();
    }

    private void Build()
    {
        Children.Clear();

        Children.Add(Header(_single
            ? L.OptionsTitle
            : $"{L.OptionsAllTitle}  ·  {_zones.Count}"));

        if (_single && _rename is not null)
        {
            Children.Add(Label(L.OptName));

            var box = new TextBox
            {
                Text = _zones[0].Title,
                FontSize = 12,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 8),
                BorderThickness = new Thickness(1),
                BorderBrush = ColorUtil.Brush("#FFFFFF", 0.18),
                Background = ColorUtil.Brush("#000000", 0.35),
                Foreground = ColorUtil.Brush("#FFFFFF", 0.95),
                CaretBrush = ColorUtil.Brush("#FFFFFF", 0.95)
            };

            box.TextChanged += (_, _) => _rename(box.Text);
            Children.Add(box);
        }

        Children.Add(Label(L.OptTransparency));
        Children.Add(Row(
            Chip("40", All(z => z.Style.Opacity == 0.40), () => ApplyZoneStyle(s => s.Opacity = 0.40)),
            Chip("55", All(z => z.Style.Opacity == 0.55), () => ApplyZoneStyle(s => s.Opacity = 0.55)),
            Chip("70", All(z => z.Style.Opacity == 0.70), () => ApplyZoneStyle(s => s.Opacity = 0.70)),
            Chip("85", All(z => z.Style.Opacity == 0.85), () => ApplyZoneStyle(s => s.Opacity = 0.85)),
            Chip("100", All(z => z.Style.Opacity >= 0.99), () => ApplyZoneStyle(s => s.Opacity = 1.00))));

        Children.Add(Label(L.OptAccent));
        Children.Add(Row(
            Swatch("#89B4FA"), Swatch("#CBA6F7"), Swatch("#A6E3A1"),
            Swatch("#F9E2AF"), Swatch("#FAB387"), Swatch("#F38BA8"),
            Swatch("#94E2D5"), Swatch("#F5C2E7")));

        Children.Add(Label(L.OptBackground));
        Children.Add(Row(
            BackgroundSwatch("#101018"), BackgroundSwatch("#181822"),
            BackgroundSwatch("#101820"), BackgroundSwatch("#1A1420"),
            BackgroundSwatch("#12201A"), BackgroundSwatch("#201612"),
            BackgroundSwatch("#1E1020"), BackgroundSwatch("#0A0A0F")));

        Children.Add(Label(L.OptLayout));
        Children.Add(Row(
            Chip(L.GridMode, All(z => z.Layout.Mode == "grid"), () => Layout(l => l.Mode = "grid")),
            Chip(L.RowMode, All(z => z.Layout.Mode == "row"), () => Layout(l => l.Mode = "row")),
            Chip(L.ColumnMode, All(z => z.Layout.Mode == "column"), () => Layout(l => l.Mode = "column"))));

        Children.Add(Label(L.OptAlign));
        Children.Add(Row(
            Chip(L.AlignStart, All(z => z.Layout.Align == "start"), () => Layout(l => l.Align = "start")),
            Chip(L.AlignCenter, All(z => z.Layout.Align == "center"), () => Layout(l => l.Align = "center")),
            Chip(L.AlignEnd, All(z => z.Layout.Align == "end"), () => Layout(l => l.Align = "end"))));

        Children.Add(Label(L.OptWidth));
        Children.Add(Row(
            Chip(L.WidthNarrow, All(z => z.Width <= 280), () => SetWidth(280)),
            Chip(L.WidthMedium, All(z => Math.Abs(z.Width - 360) < 1), () => SetWidth(360)),
            Chip(L.WidthWide, All(z => Math.Abs(z.Width - 460) < 1), () => SetWidth(460)),
            Chip(L.WidthExtra, All(z => z.Width >= 560), () => SetWidth(560))));

        Children.Add(Label(L.OptOpening));
        Children.Add(Row(
            Chip(L.OpenSingle, _layout.Settings.Activation == "single", () => Activation("single")),
            Chip(L.OpenDouble, _layout.Settings.Activation == "double", () => Activation("double"))));

        Children.Add(Label(L.OptIconSize));
        Children.Add(Row(
            Chip("S", All(z => Math.Abs(z.Layout.IconSize - 28) < 0.5), () => IconSize(28)),
            Chip("M", All(z => Math.Abs(z.Layout.IconSize - 44) < 0.5), () => IconSize(44)),
            Chip("L", All(z => Math.Abs(z.Layout.IconSize - 56) < 0.5), () => IconSize(56)),
            Chip(L.WidthExtra, All(z => Math.Abs(z.Layout.IconSize - 72) < 0.5), () => IconSize(72))));

        Children.Add(Label(L.OptBehavior));
        Children.Add(Row(
            Chip(L.Locked, All(z => z.Locked), () =>
            {
                bool target = !All(z => z.Locked);
                foreach (ZoneConfig zone in _zones) zone.Locked = target;
                Commit();
            }),
            Chip(L.Shadow, All(z => z.Style.Shadow), () =>
            {
                bool target = !All(z => z.Style.Shadow);
                foreach (ZoneConfig zone in _zones) zone.Style.Shadow = target;
                Commit();
            }),
            Chip(L.Magnetic, _layout.Settings.MagnetAll, () =>
            {
                _layout.Settings.MagnetAll = !_layout.Settings.MagnetAll;
                Commit();
            })));

        if (!_single)
        {
            Children.Add(Label(L.OptLanguage));
            Children.Add(Row(
                LangChip("fr", L.LangFr),
                LangChip("en", L.LangEn),
                LangChip("es", L.LangEs)));

            if (_barApply is not null)
            {
                Children.Add(Label(L.OptClock));
                Children.Add(Row(
                    Chip(L.ClockShow, _layout.Settings.ShowClock, () =>
                    {
                        _layout.Settings.ShowClock = !_layout.Settings.ShowClock;
                        _barApply();
                        Commit();
                    }),
                    Chip(L.ClockDate, _layout.Settings.ShowDate, () =>
                    {
                        _layout.Settings.ShowDate = !_layout.Settings.ShowDate;
                        _barApply();
                        Commit();
                    })));

                Children.Add(Label(L.ClockColor));
                Children.Add(Row(
                    ClockSwatch("#FFFFFF"), ClockSwatch("#A6E3A1"),
                    ClockSwatch("#89B4FA"), ClockSwatch("#CBA6F7"),
                    ClockSwatch("#F9E2AF"), ClockSwatch("#F38BA8")));
            }
        }

        Children.Add(SeparatorLine());

        if (_single && _addIcons is not null)
            Children.Add(FullButton(L.BtnAddIcons, _addIcons));

        Children.Add(FullButton(
            _single ? L.BtnArrangeDrawers : L.BtnArrangeAll,
            () =>
            {
                List<ZoneConfig> all = _layout.Zones.ToList();
                Services.ScreenLayout.Tile(all, vertical: false, App.BarBottom + 16);
                Commit();
            }));

        if (_single && _deleteZone is not null)
            Children.Add(FullButton(L.BtnDeleteDrawer, _deleteZone, danger: true));

        if (_reset is not null)
            Children.Add(FullButton(L.BtnReset, _reset, danger: true));
    }

    // ------------------------------------------------------------- réglages

    private bool All(Func<ZoneConfig, bool> predicate) =>
        _zones.Count > 0 && _zones.All(predicate);

    private void ApplyZoneStyle(Action<ZoneStyle> mutate)
    {
        foreach (ZoneConfig zone in _zones) mutate(zone.Style);
        Commit();
    }

    private void Layout(Action<ZoneLayout> mutate)
    {
        foreach (ZoneConfig zone in _zones) mutate(zone.Layout);
        Commit();
    }

    private void SetWidth(double width)
    {
        foreach (ZoneConfig zone in _zones) zone.Width = width;
        Commit();
    }

    private void IconSize(double size)
    {
        foreach (ZoneConfig zone in _zones) zone.Layout.IconSize = size;
        Commit();
    }

    private void Activation(string mode)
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
                ? ColorUtil.Brush(_zones[0].Style.Accent, 1.0)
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

    private UIElement ClockSwatch(string hex)
    {
        bool active = string.Equals(_layout.Settings.ClockColor, hex, StringComparison.OrdinalIgnoreCase);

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
            _layout.Settings.ClockColor = hex;
            _barApply?.Invoke();
            Commit();
        };

        return swatch;
    }

    private UIElement LangChip(string code, string label)
    {
        bool active = string.Equals(_layout.Settings.Language, code, StringComparison.OrdinalIgnoreCase);

        var chip = new Border
        {
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 4, 9, 4),
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = Cursors.Hand,
            Background = active
                ? ColorUtil.Brush(_zones[0].Style.Accent, 1.0)
                : ColorUtil.Brush("#FFFFFF", 0.08),
            Child = new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                Foreground = active ? ColorUtil.Brush("#101018") : ColorUtil.Brush("#FFFFFF", 0.85)
            }
        };

        chip.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            App.SetLanguage(code);
        };

        return chip;
    }

    private UIElement BackgroundSwatch(string hex)
    {
        bool active = _zones.All(z =>
            string.Equals(z.Style.Background, hex, StringComparison.OrdinalIgnoreCase));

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
            foreach (ZoneConfig zone in _zones) zone.Style.Background = hex;
            Commit();
        };

        return swatch;
    }

    private UIElement Swatch(string hex)
    {
        bool active = _zones.Count > 0 &&
            _zones.All(z => string.Equals(z.Style.Accent, hex, StringComparison.OrdinalIgnoreCase));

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
            foreach (ZoneConfig zone in _zones) zone.Style.Accent = hex;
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
