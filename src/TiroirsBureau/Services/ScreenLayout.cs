using System.Windows;

namespace TiroirsBureau.Services;

/// <summary>
/// Grille invisible qui empêche les tiroirs de se chevaucher.
/// Toute position est alignée sur une grille de 24 px, et une position qui
/// entre en collision est repoussée vers le créneau libre le plus proche.
/// </summary>
public static class ScreenLayout
{
    public const int GridSize = 24;
    public const double Gap = 12;

    public static Rect Snap(Rect rect) => new(
        Math.Round(rect.X / GridSize) * GridSize,
        Math.Round(rect.Y / GridSize) * GridSize,
        rect.Width,
        rect.Height);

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
                var test = new Rect(
                    candidate.X + offset.X * GridSize,
                    candidate.Y + offset.Y * GridSize,
                    candidate.Width,
                    candidate.Height);

                test = Clamp(test);

                if (taken.Any(t => Overlaps(test, t)))
                    continue;

                return test;
            }
        }

        // Écran plein : on rend la position d'origine plutôt que de bloquer l'utilisateur.
        return candidate;
    }

    /// <summary>Vrai si les deux rectangles se touchent, marge comprise.</summary>
    public static bool Overlaps(Rect a, Rect b) =>
        a.X < b.Right + Gap &&
        b.X < a.Right + Gap &&
        a.Y < b.Bottom + Gap &&
        b.Y < a.Bottom + Gap;

    private static Rect Clamp(Rect rect)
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
