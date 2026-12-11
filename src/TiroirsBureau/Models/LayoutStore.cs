using System.IO;
using System.Text.Json;

namespace TidyDesk.Models;

public static class LayoutStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static string Directory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TidyDesk");

    private static string LegacyDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TiroirsBureau");

    /// <summary>
    /// Reprend les données de l'ancien nom (TiroirsBureau) la première fois,
    /// pour ne pas repartir d'un bureau vide après le renommage.
    /// </summary>
    private static void MigrateLegacy()
    {
        try
        {
            if (System.IO.Directory.Exists(Directory)) return;
            if (!System.IO.Directory.Exists(LegacyDirectory)) return;

            CopyFolder(LegacyDirectory, Directory);
        }
        catch
        {
            // la migration est un confort, jamais un prérequis
        }
    }

    private static void CopyFolder(string source, string destination)
    {
        System.IO.Directory.CreateDirectory(destination);

        foreach (string file in System.IO.Directory.GetFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: false);

        foreach (string folder in System.IO.Directory.GetDirectories(source))
            CopyFolder(folder, Path.Combine(destination, Path.GetFileName(folder)));
    }

    public static string FilePath => Path.Combine(Directory, "layout.json");

    public static Layout Load()
    {
        MigrateLegacy();

        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                Layout? layout = JsonSerializer.Deserialize<Layout>(json, Options);
                if (layout is not null && layout.Zones.Count > 0) return layout;
            }
        }
        catch
        {
            // Fichier corrompu : on repart sur un layout neuf plutôt que de crasher.
            TryBackupBroken();
        }

        Layout fresh = CreateDefault();
        Save(fresh);
        return fresh;
    }

    public static void Save(Layout layout)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(layout, Options));
        }
        catch
        {
            // Ne jamais perdre l'UI à cause d'une écriture disque.
        }
    }

    /// <summary>Repart d'une disposition neuve (bouton « Défaut »).</summary>
    public static Layout Reset()
    {
        Layout fresh = CreateDefault();
        Save(fresh);
        return fresh;
    }

    // ------------------------------------------------------------- configurations

    public static string PresetDirectory => Path.Combine(Directory, "presets");

    public static IReadOnlyList<string> ListPresets()
    {
        try
        {
            if (!System.IO.Directory.Exists(PresetDirectory)) return Array.Empty<string>();

            return System.IO.Directory
                .GetFiles(PresetDirectory, "*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    public static bool SavePreset(string name, Layout layout)
    {
        try
        {
            string safe = Sanitize(name);
            if (string.IsNullOrWhiteSpace(safe)) return false;

            System.IO.Directory.CreateDirectory(PresetDirectory);
            File.WriteAllText(Path.Combine(PresetDirectory, safe + ".json"),
                JsonSerializer.Serialize(layout, Options));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static Layout? LoadPreset(string name)
    {
        try
        {
            string file = Path.Combine(PresetDirectory, Sanitize(name) + ".json");
            if (!File.Exists(file)) return null;

            Layout? layout = JsonSerializer.Deserialize<Layout>(File.ReadAllText(file), Options);
            return layout is { Zones.Count: > 0 } ? layout : null;
        }
        catch
        {
            return null;
        }
    }

    public static void DeletePreset(string name)
    {
        try
        {
            string file = Path.Combine(PresetDirectory, Sanitize(name) + ".json");
            if (File.Exists(file)) File.Delete(file);
        }
        catch
        {
            // sans importance
        }
    }

    private static string Sanitize(string name) =>
        string.Concat(name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c)));

    private static void TryBackupBroken()
    {
        try
        {
            string broken = FilePath + ".broken";
            if (File.Exists(broken)) File.Delete(broken);
            File.Move(FilePath, broken);
        }
        catch
        {
            // sans importance
        }
    }

    private static Layout CreateDefault()
    {
        var layout = new Layout();
        var shortcuts = Services.DesktopCatalog.Enumerate()
            .OrderBy(s => s.IsFolder)              // raccourcis d'abord, dossiers ensuite
            .ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var first = new ZoneConfig { Id = "dev", Title = "DÉVELOPPEMENT", X = 56, Y = 120, Width = 360 };
        first.Items.AddRange(shortcuts.Take(8).Select(s => new ItemConfig { Path = s.Path }));

        var second = new ZoneConfig { Id = "reste", Title = "À CLASSER", X = 444, Y = 120, Width = 360 };
        second.Items.AddRange(shortcuts.Skip(8).Take(8).Select(s => new ItemConfig { Path = s.Path }));

        layout.Zones.Add(first);
        layout.Zones.Add(second);
        return layout;
    }
}
