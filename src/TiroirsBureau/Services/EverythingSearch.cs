using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TidyDesk.Services;

/// <summary>
/// Recherche sur tout l'ordinateur via le SDK d'Everything (voidtools).
///
/// Rien n'est embarqué : si Everything n'est pas installé et lancé, la
/// fonctionnalité disparaît complètement (pas de repli par scan de disque,
/// qui serait lent et trompeur).
/// </summary>
internal static class EverythingSearch
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate void SetSearchFn(string text);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void SetMaxFn(uint max);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate bool QueryFn(bool wait);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void ResetFn();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NumResultsFn();

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate bool ResultPathFn(uint index, StringBuilder buffer, uint max);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate bool IsDbLoadedFn();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string path);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);

    [DllImport("kernel32.dll")]
    private static extern bool FreeLibrary(IntPtr module);

    private static bool _tried;
    private static SetSearchFn? _setSearch;
    private static SetMaxFn? _setMax;
    private static QueryFn? _query;
    private static ResetFn? _reset;
    private static NumResultsFn? _numResults;
    private static ResultPathFn? _resultPath;
    private static IsDbLoadedFn? _isDbLoaded;

    private static void EnsureInitialized()
    {
        if (_tried) return;
        _tried = true;

        foreach (string candidate in Candidates())
        {
            IntPtr module = IntPtr.Zero;

            try { module = LoadLibrary(candidate); }
            catch { continue; }

            if (module == IntPtr.Zero) continue;

            IntPtr setSearch = GetProcAddress(module, "Everything_SetSearchW");
            IntPtr setMax = GetProcAddress(module, "Everything_SetMax");
            IntPtr query = GetProcAddress(module, "Everything_QueryW");
            IntPtr reset = GetProcAddress(module, "Everything_Reset");
            IntPtr numResults = GetProcAddress(module, "Everything_GetNumResults");
            IntPtr resultPath = GetProcAddress(module, "Everything_GetResultFullPathNameW");
            IntPtr isDbLoaded = GetProcAddress(module, "Everything_IsDBLoaded");

            if (setSearch == IntPtr.Zero || setMax == IntPtr.Zero || query == IntPtr.Zero ||
                reset == IntPtr.Zero || numResults == IntPtr.Zero || resultPath == IntPtr.Zero ||
                isDbLoaded == IntPtr.Zero)
            {
                FreeLibrary(module);
                continue;
            }

            _setSearch = Marshal.GetDelegateForFunctionPointer<SetSearchFn>(setSearch);
            _setMax = Marshal.GetDelegateForFunctionPointer<SetMaxFn>(setMax);
            _query = Marshal.GetDelegateForFunctionPointer<QueryFn>(query);
            _reset = Marshal.GetDelegateForFunctionPointer<ResetFn>(reset);
            _numResults = Marshal.GetDelegateForFunctionPointer<NumResultsFn>(numResults);
            _resultPath = Marshal.GetDelegateForFunctionPointer<ResultPathFn>(resultPath);
            _isDbLoaded = Marshal.GetDelegateForFunctionPointer<IsDbLoadedFn>(isDbLoaded);
            return;
        }
    }

    private static IEnumerable<string> Candidates()
    {
        // D'abord la DLL livrée avec l'application.
        yield return System.IO.Path.Combine(AppContext.BaseDirectory, "Everything64.dll");

        yield return "Everything64.dll";
        yield return @"C:\Program Files\Everything\Everything64.dll";
        yield return @"C:\Program Files (x86)\Everything\Everything64.dll";

        foreach (string root in new[] { @"SOFTWARE\voidtools\Everything", @"SOFTWARE\WOW6432Node\voidtools\Everything" })
        {
            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                string? location = null;

                try
                {
                    using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
                    using RegistryKey? key = baseKey.OpenSubKey(root);
                    location = key?.GetValue("InstallLocation") as string
                               ?? key?.GetValue(string.Empty) as string;
                }
                catch
                {
                    // clé absente
                }

                if (!string.IsNullOrWhiteSpace(location))
                    yield return System.IO.Path.Combine(location!, "Everything64.dll");
            }
        }
    }

    /// <summary>Vrai si Everything est installé ET en cours d'exécution.</summary>
    public static bool Available
    {
        get
        {
            EnsureInitialized();
            if (_isDbLoaded is null) return false;

            try { return _isDbLoaded(); }
            catch { return false; }
        }
    }

    public static IReadOnlyList<string> Search(string query, int limit)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2) return Array.Empty<string>();
        if (!Available) return Array.Empty<string>();

        try
        {
            _reset!();
            _setSearch!(query.Trim());
            _setMax!((uint)limit);

            if (!_query!(true)) return Array.Empty<string>();

            uint count = _numResults!();
            var results = new List<string>();
            var buffer = new StringBuilder(2048);

            for (uint i = 0; i < count && results.Count < limit; i++)
            {
                buffer.Clear();

                if (_resultPath!(i, buffer, (uint)buffer.Capacity) && buffer.Length > 0)
                    results.Add(buffer.ToString());
            }

            return results;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
