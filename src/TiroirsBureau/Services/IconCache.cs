using System.Windows.Media.Imaging;
using TiroirsBureau.Interop;

namespace TiroirsBureau.Services;

/// <summary>
/// Cache d'icônes partagé. Sans lui, chaque rafraîchissement d'un tiroir
/// ré-extrayait toutes ses icônes : allocations, textures et GC inutiles.
/// C'est la première source de mémoire perdue de l'application.
/// </summary>
internal static class IconCache
{
    private const int Capacity = 400;

    private static readonly Dictionary<(string Path, int Size), BitmapSource?> Cache = new();

    public static BitmapSource? Get(string path, int size)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        var key = (path.ToLowerInvariant(), size);

        if (Cache.TryGetValue(key, out BitmapSource? cached))
            return cached;

        BitmapSource? icon;

        try
        {
            icon = IconExtractor.Get(path, size);
        }
        catch
        {
            icon = null;
        }

        // Éviction simple : au-delà de la capacité on repart à zéro.
        if (Cache.Count >= Capacity) Cache.Clear();

        Cache[key] = icon;
        return icon;
    }

    public static void Clear() => Cache.Clear();
}
