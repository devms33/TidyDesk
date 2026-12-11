using System.IO;
using Microsoft.Win32;

namespace TidyDesk.Services;

/// <summary>
/// Démarrage automatique avec Windows, via la clé Run de l'utilisateur.
/// Pas de tâche planifiée : moins de privilèges, plus simple à désinstaller.
/// </summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TidyDesk";
    private const string LegacyValueName = "TiroirsBureau";

    public static string? ExecutablePath => Environment.ProcessPath;

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string value && File.Exists(value.Trim('"'));
            }
            catch
            {
                return false;
            }
        }
    }

    public static void Set(bool enabled)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key is null) return;

            // Nettoyage de l'ancien nom pour ne pas lancer deux applications.
            if (key.GetValue(LegacyValueName) is not null)
                key.DeleteValue(LegacyValueName, false);

            if (!enabled)
            {
                if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName, false);
                return;
            }

            string? exe = ExecutablePath;
            if (string.IsNullOrWhiteSpace(exe)) return;

            key.SetValue(ValueName, $"\"{exe}\"");
        }
        catch
        {
            // registre verrouillé : on n'empêche pas l'application de tourner
        }
    }
}
