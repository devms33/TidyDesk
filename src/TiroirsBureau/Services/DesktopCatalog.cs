using System.IO;

namespace TiroirsBureau.Services;

public sealed record ShortcutInfo(string Path, string Name, string Folder);

/// <summary>
/// Inventaire des raccourcis posés sur le bureau (utilisateur + public).
/// C'est la source de la liste cochable du bouton « + » : plus besoin de
/// glisser-déposer depuis le bureau, donc les icônes natives peuvent rester
/// masquées sans bloquer l'utilisateur.
/// </summary>
public static class DesktopCatalog
{
    private static readonly string[] Extensions = [".lnk", ".url", ".exe", ".appref-ms"];

    public static IReadOnlyList<ShortcutInfo> Enumerate()
    {
        var results = new List<ShortcutInfo>();

        foreach (string dir in Folders())
        {
            if (!Directory.Exists(dir)) continue;

            try
            {
                foreach (string file in Directory.EnumerateFiles(dir))
                {
                    if (!Extensions.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;

                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    results.Add(new ShortcutInfo(file, name, Path.GetFileName(dir)));
                }
            }
            catch
            {
                // dossier inaccessible : on continue
            }
        }

        return results
            .GroupBy(s => s.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static IEnumerable<string> Folders()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    }
}
