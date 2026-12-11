using System.Windows.Media;

namespace TidyDesk.Models;

public sealed class Layout
{
    public int Version { get; set; } = 1;
    public AppSettings Settings { get; set; } = new();
    public List<ZoneConfig> Zones { get; set; } = new();
}

public sealed class AppSettings
{
    /// <summary>"double" ou "single".</summary>
    public string Activation { get; set; } = "double";

    public int SnapGrid { get; set; } = 8;
    public bool HideNativeIcons { get; set; } = true;

    /// <summary>Position de la bande de gestion. -1 = centrée au premier lancement.</summary>
    public double BarX { get; set; } = -1;
    public double BarY { get; set; } = 16;

    /// <summary>Déplacer un tiroir déplace tout le groupe.</summary>
    public bool MagnetAll { get; set; }

    /// <summary>Lancer automatiquement avec Windows.</summary>
    public bool StartWithWindows { get; set; } = true;

    /// <summary>"fr", "en" ou "es".</summary>
    public string Language { get; set; } = "fr";

    /// <summary>Horloge dans la barre du haut.</summary>
    public bool ShowClock { get; set; }
    public bool ShowDate { get; set; }
    public string ClockColor { get; set; } = "#FFFFFF";
}

public sealed class ZoneConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("n")[..8];
    public string Title { get; set; } = "Nouveau tiroir";
    public double X { get; set; } = 56;
    public double Y { get; set; } = 120;
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 250;
    public bool Locked { get; set; }
    public bool Collapsed { get; set; }

    public ZoneStyle Style { get; set; } = new();
    public ZoneLayout Layout { get; set; } = new();
    public List<ItemConfig> Items { get; set; } = new();
}

public sealed class ZoneStyle
{
    public string Background { get; set; } = "#181822";
    public double Opacity { get; set; } = 0.90;
    public double Radius { get; set; } = 16;
    public string BorderColor { get; set; } = "#89B4FA";
    public double BorderOpacity { get; set; } = 0.25;
    public double BorderWidth { get; set; } = 1;
    public string Accent { get; set; } = "#89B4FA";
    public string TitleColor { get; set; } = "#FFFFFF";

    /// <summary>Désactivée par défaut : DropShadowEffect coûte ~11 Mo de mémoire privée.</summary>
    public bool Shadow { get; set; }
}

public sealed class ZoneLayout
{
    /// <summary>"grid" | "row" | "column".</summary>
    public string Mode { get; set; } = "grid";

    /// <summary>"start" | "center" | "end".</summary>
    public string Align { get; set; } = "start";

    public int Columns { get; set; } = 4;
    public double IconSize { get; set; } = 44;
    public double Gap { get; set; } = 6;
    public double Padding { get; set; } = 14;
}

public sealed class ItemConfig
{
    public string Path { get; set; } = "";
    public string? Label { get; set; }
}

public static class ColorUtil
{
    public static Color Parse(string hex, double opacity = 1.0)
    {
        Color color;

        try
        {
            color = (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            color = Colors.Black;
        }

        byte alpha = (byte)Math.Clamp(Math.Round(255 * opacity), 0, 255);
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    public static SolidColorBrush Brush(string hex, double opacity = 1.0)
    {
        var brush = new SolidColorBrush(Parse(hex, opacity));
        brush.Freeze();
        return brush;
    }
}
