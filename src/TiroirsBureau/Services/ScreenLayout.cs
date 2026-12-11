using System.Windows;
using TiroirsBureau.Models;

namespace TiroirsBureau.Services;

/// <summary>
/// Grille invisible qui maintient les tiroirs séparés.
/// Les positions sont alignées sur 24 px ; deux tiroirs peuvent se toucher mais
/// jamais se chevaucher (le chevauchement est strict : bordures accolées = OK).
/// </summary>
public static class ScreenLayout
{
    public const int GridSize = 24;
    public const double MinWidth = 200;
    public const double MinHeight = 70;

    public static Rect Snap(Rect rect) => new(
        Math.Round(rect.X / GridSize) * GridSize,
        Math.Round(rect.Y / GridSize) * GridSize,
        Math.Max(MinWidth, Math.Round(rect.Width / GridSize) * GridSize),
        Math.Max(MinHeight, Math.Round(rect.Height / GridSize) * GridSize));

    /// <summary>Vrai si les surfaces se recouvrent réellement.</summary>
    public static bool Overlaps(Rect a, Rect b) =>
        a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    /// <summary>Renvoie la position libre la plus proche de <paramref name="proposed"/>.</summary>
    public static Rect Resolve(Rect proposed, IEnumerable<Rect> others)
    {
        var taken = others.ToList();
        Rect candidate = Clamp(Snap(proposed));

        if (!taken.Any(t => Overlaps(candidate, t)))
            return candidate;

        for (int ring = 1; ring <= 40; ring++)
        {
            foreach (Point offset in Ring(ring))
            {
                Rect test = Clamp(new Rect(
                    candidate.X + offset.X * GridSize,
                    candidate.Y + offset.Y * GridSize,
                    candidate.Width,
                    candidate.Height));

                if (taken.Any(t => Overlaps(test, t)))
                    continue;

                return test;
            }
        }

        return candidate;
    }

    /// <summary>Range tous les tiroirs sans chevauchement, à partir de <paramref name="topInset"/>.</summary>
    public static void Tile(IReadOnlyList<ZoneConfig> zones, bool vertical, double topInset)
    {
        const double margin = 56;
        const double spacing = 16;

        double screenWidth = SystemParameters.PrimaryScreenWidth;
        double screenHeight = SystemParameters.PrimaryScreenHeight;

        if (!vertical)
        {
            double x = margin, y = topInset, rowHeight = 0;

            foreach (ZoneConfig zone in zones)
            {
                double height = zone.Collapsed ? 38 : zone.Height;

                if (x + zone.Width > screenWidth - margin)
                {
                    x = margin;
                    y += rowHeight + spacing;
                    rowHeight = 0;
                }

                zone.X = SnapValue(x);
                zone.Y = SnapValue(y);

                x += zone.Width + spacing;
                rowHeight = Math.Max(rowHeight, height);
            }

            return;
        }

        double cx = margin, cy = topInset, columnWidth = 0;

        foreach (ZoneConfig zone in zones)
        {
            double height = zone.Collapsed ? 38 : zone.Height;

            if (cy + height > screenHeight - margin)
            {
                cy = topInset;
                cx += columnWidth + spacing;
                columnWidth = 0;
            }

            zone.X = SnapValue(cx);
            zone.Y = SnapValue(cy);

            cy += height + spacing;
            columnWidth = Math.Max(columnWidth, zone.Width);
        }
    }

    private static double SnapValue(double value) =>
        Math.Round(value / GridSize) * GridSize;

    public static Rect Clamp(Rect rect)
    {
        double maxX = Math.Max(0, SystemParameters.PrimaryScreenWidth - rect.Width);
        double maxY = Math.Max(0, SystemParameters.PrimaryScreenHeight - rect.Height);

        return new Rect(
            Math.Clamp(rect.X, 0, maxX),
            Math.Clamp(rect.Y, 0, maxY),
            rect.Width,
            rect.Height);
    }

    private static IEnumerable<Point> Ring(int radius)
    {
        for (int dx = -radius; dx <= radius; dx++)
        {
            yield return new Point(dx, -radius);
            yield return new Point(dx, radius);
        }

        for (int dy = -radius + 1; dy <= radius - 1; dy++)
        {
            yield return new Point(-radius, dy);
            yield return new Point(radius, dy);
        }
    }
}
