using System.IO;

namespace TiroirsBureau.Services;

/// <summary>Tout ce qui est posé sur le bureau : raccourcis, fichiers et dossiers.</summary>
public sealed record DesktopEntry(string Path, string Name, bool IsFolder);

/// <summary>
/// Inventaire complet du bureau (utilisateur + public). Dossiers inclus :
/// un dossier posé sur le bureau doit pouvoir être rangé dans un tiroir comme
/// n'importe quel raccourci.
/// </summary>
public static class DesktopCatalog
{
    public static IReadOnlyList<DesktopEntry> Enumerate()
    {
        var results = new List<DesktopEntry>();

        foreach (string dir in Folders())
        {
            if (!Directory.Exists(dir)) continue;

            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    if (IsHidden(entry)) continue;

                    bool isFolder = Directory.Exists(entry);
                    string name = isFolder
                        ? Path.GetFileName(entry)
                        : Path.GetFileNameWithoutExtension(entry);

                    if (string.IsNullOrWhiteSpace(name)) continue;

                    results.Add(new DesktopEntry(entry, name, isFolder));
                }
            }
            catch
            {
                // dossier inaccessible : on continue
            }
        }

        return results
            .GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderByDescending(e => e.IsFolder)
            .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static IEnumerable<string> Folders()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
    }

    /// <summary>Raccourcis du menu Démarrer : les applications installées.</summary>
    public static IReadOnlyList<DesktopEntry> EnumerateInstalled(int limit = 400)
    {
        var results = new List<DesktopEntry>();

        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
        ];

        foreach (string root in roots)
        {
            if (!System.IO.Directory.Exists(root)) continue;

            try
            {
                foreach (string file in System.IO.Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories))
                {
                    if (IsHidden(file)) continue;

                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    // Les raccourcis de désinstallation/réparation ne sont pas des apps.
                    if (name.Contains("uninstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("désinstall", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("readme", StringComparison.OrdinalIgnoreCase))
                        continue;

                    results.Add(new DesktopEntry(file, name, false));
                }
            }
            catch
            {
                // dossier inaccessible : on continue
            }
        }

        return results
            .GroupBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private static bool IsHidden(string path)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            return attributes.HasFlag(FileAttributes.Hidden) || attributes.HasFlag(FileAttributes.System);
        }
        catch
        {
            return true;
        }
    }
}
