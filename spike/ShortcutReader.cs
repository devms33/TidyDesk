using System.Diagnostics;
using System.IO;

namespace TiroirsSpike;

/// <summary>Lecture et lancement des raccourcis du bureau.</summary>
internal static class ShortcutReader
{
    /// <summary>
    /// Cible d'un .lnk via WScript.Shell (IDispatch).
    /// Renvoie null si le raccourci est cassé ou si le COM échoue :
    /// l'appelant peut quand même lancer le fichier directement.
    /// </summary>
    public static string? GetTarget(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;

            dynamic shell = Activator.CreateInstance(type)!;
            dynamic shortcut = shell.CreateShortcut(path);
            string target = shortcut.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : target;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Lance via le shell, comme un double-clic Explorer.</summary>
    public static void Launch(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            throw new FileNotFoundException("Cible introuvable", path);

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
