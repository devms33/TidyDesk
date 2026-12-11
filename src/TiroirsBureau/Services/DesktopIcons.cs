using System.IO;
using Microsoft.Win32;
using TiroirsBureau.Interop;
using TiroirsBureau.Models;

namespace TiroirsBureau.Services;

/// <summary>
/// Masque les icônes natives du bureau tant que l'application tourne, et les
/// rétablit ensuite.
///
/// On ne bascule jamais à l'aveugle : l'état réel est lu dans le registre, et
/// un fichier marqueur sert de preuve qu'on est l'auteur du masquage. Sans ce
/// marqueur, tuer l'application laisserait définitivement le bureau vide.
/// </summary>
public static class DesktopIcons
{
    private const string AdvancedKey =
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";

    private static string Marker => Path.Combine(LayoutStore.Directory, "icons-hidden-by-app");

    public static bool AreHidden
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(AdvancedKey);
                return Convert.ToInt32(key?.GetValue("HideIcons") ?? 0) == 1;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>Vrai si un précédent lancement (même tué) a masqué les icônes.</summary>
    public static bool WeOwnTheState => File.Exists(Marker);

    public static void Hide()
    {
        if (AreHidden) return;
        if (!Native.ToggleDesktopIcons()) return;

        try
        {
            Directory.CreateDirectory(LayoutStore.Directory);
            File.WriteAllText(Marker, DateTime.Now.ToString("O"));
        }
        catch
        {
            // sans marqueur on ne pourra pas restaurer : mieux vaut ne pas masquer
            Native.ToggleDesktopIcons();
        }
    }

    public static void Restore()
    {
        if (!WeOwnTheState) return;

        if (AreHidden)
            Native.ToggleDesktopIcons();

        try { File.Delete(Marker); } catch { }
    }
}
