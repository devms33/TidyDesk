using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TiroirsBureau.Services;

/// <summary>
/// Affiche le véritable menu contextuel de l'Explorateur Windows pour un
/// fichier ou un dossier, puis ajoute l'action « Retirer cette icône ».
///
/// On récupère IContextMenu via IShellFolder.GetUIObjectOf : c'est exactement
/// ce que fait l'Explorateur, donc ouvrir, envoyer vers, propriétés, 7-Zip,
/// Git… fonctionnent nativement.
/// </summary>
internal static class ShellContextMenu
{
    private const uint CMF_NORMAL = 0x00000000;
    private const uint CMF_EXTENDEDVERBS = 0x00000100;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_LEFTALIGN = 0x0000;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_TOPALIGN = 0x0000;

    private const uint MF_SEPARATOR = 0x00000800;
    private const uint MF_STRING = 0x00000000;
    private const uint MF_BYPOSITION = 0x00000400;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool InsertMenu(IntPtr hMenu, uint uPosition, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

    private const uint WM_INITMENUPOPUP = 0x0117;
    private const uint WM_DRAWITEM = 0x002B;
    private const uint WM_MEASUREITEM = 0x002C;
    private const uint WM_MENUCHAR = 0x0120;
    private const uint MF_BYCOMMAND = 0x00000000;

    private const uint OUR_COMMAND = 0xE000;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [ComImport]
    [Guid("000214E6-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFolder
    {
        void ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, out uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);
        void EnumObjects(IntPtr hwnd, uint grfFlags, out IntPtr ppenumIDList);
        void BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        void BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        void CreateViewObject(IntPtr hwndOwner, ref Guid riid, out IntPtr ppv);
        void GetAttributesOf(uint cidl, IntPtr apidl, ref uint rgfInOut);
        void GetUIObjectOf(IntPtr hwndOwner, uint cidl, IntPtr apidl, ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);
        void GetDisplayNameOf(IntPtr pidl, uint uFlags, IntPtr pName);
        void SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName, uint uFlags, out IntPtr ppidlOut);
    }

    [ComImport]
    [Guid("000214e4-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        int InvokeCommand(IntPtr pici);

        [PreserveSig]
        int GetCommandString(IntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
    }

    [ComImport]
    [Guid("000214f4-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu2
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(IntPtr pici);
        [PreserveSig] int GetCommandString(IntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [ComImport]
    [Guid("000214f5-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig] int InvokeCommand(IntPtr pici);
        [PreserveSig] int GetCommandString(IntPtr idCmd, uint uType, IntPtr pReserved, IntPtr pszName, uint cchMax);
        [PreserveSig] int HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
        [PreserveSig] int HandleMenuMsg2(uint uMsg, IntPtr wParam, IntPtr lParam, out IntPtr plResult);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        // MAKEINTRESOURCE(cmd) : un ENTIER déguisé en pointeur, jamais une chaîne.
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public uint dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public POINT ptInvoke;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszName,
        IntPtr pbc,
        out IntPtr ppidl,
        uint sfgaoIn,
        out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHBindToParent(
        IntPtr pidl,
        ref Guid riid,
        out IntPtr ppv,
        out IntPtr ppidlLast);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hWnd);

    /// <summary>
    /// Un menu contextuel n'accepte les clics que si sa fenêtre propriétaire
    /// est au premier plan. Sinon le premier clic le referme sans rien choisir.
    /// On force donc le premier plan, y compris quand Windows le refuse.
    /// </summary>
    private static void ForceForeground(IntPtr hwnd)
    {
        if (GetForegroundWindow() == hwnd) return;

        uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        uint ourThread = GetCurrentThreadId();

        if (foregroundThread != ourThread)
            AttachThreadInput(ourThread, foregroundThread, true);

        SetForegroundWindow(hwnd);
        SetFocus(hwnd);

        if (foregroundThread != ourThread)
            AttachThreadInput(ourThread, foregroundThread, false);
    }

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT pt);

    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(IntPtr pv);

    private static void Log(string message)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Models.LayoutStore.Directory);
            File.AppendAllText(Path.Combine(Models.LayoutStore.Directory, "shellmenu.log"),
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch { }
    }

    /// <summary>
    /// Ouvre le menu contextuel Windows à la position du curseur.
    /// </summary>
    /// <returns>true si l'utilisateur a choisi « Retirer cette icône ».</returns>
    public static bool Show(string path, IntPtr ownerHwnd, IContextMenuSuppressor? hook = null)
    {
        Log("show " + path);
        IntPtr pidl = IntPtr.Zero;
        IntPtr hMenu = IntPtr.Zero;
        IContextMenu? contextMenu = null;

        try
        {
            if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out _) != 0 || pidl == IntPtr.Zero)

            {

                Log("parse FAILED");

                return false;

            }

            Log("parse ok");

            Guid iidShellFolder = typeof(IShellFolder).GUID;
            int hr = SHBindToParent(pidl, ref iidShellFolder, out IntPtr folderPtr, out IntPtr childPidl);

            if (hr != 0 || folderPtr == IntPtr.Zero)
            {
                Log($"bind FAILED hr=0x{hr:X8} ptr=0x{folderPtr.ToInt64():X}");
                return false;
            }

            var folder = (IShellFolder)Marshal.GetObjectForIUnknown(folderPtr);
            Log("bind ok");

            Guid iidContextMenu = typeof(IContextMenu).GUID;

            // apidl est un TABLEAU de PIDL : il faut lui passer l'adresse
            // d'un pointeur, pas le pointeur lui-même.
            IntPtr apidl = Marshal.AllocHGlobal(IntPtr.Size);
            IntPtr ptr = IntPtr.Zero;

            try
            {
                Marshal.WriteIntPtr(apidl, childPidl);
                folder.GetUIObjectOf(ownerHwnd, 1, apidl, ref iidContextMenu, IntPtr.Zero, out ptr);
            }
            finally
            {
                Marshal.FreeHGlobal(apidl);
            }

            if (ptr == IntPtr.Zero)
            {
                Log("getuiobject FAILED");
                return false;
            }

            Log("getuiobject ok");

            contextMenu = (IContextMenu)Marshal.GetObjectForIUnknown(ptr);

            hMenu = CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return false;

            // L'Explorateur numérote ses commandes à partir de 1.
            contextMenu.QueryContextMenu(hMenu, 0, 1, 0x7FFF,
                CMF_NORMAL | CMF_EXTENDEDVERBS);

            // Notre entrée passe EN TÊTE, avant les verbes de l'Explorateur.
            InsertMenu(hMenu, 0, MF_BYPOSITION | MF_STRING, new UIntPtr(OUR_COMMAND), "Retirer cette icône du tiroir");
            InsertMenu(hMenu, 1, MF_BYPOSITION | MF_SEPARATOR, UIntPtr.Zero, string.Empty);

            hook?.Attach(contextMenu);
            Log("menu construit");

            GetCursorPos(out POINT pt);
            ForceForeground(ownerHwnd);
            Log($"foreground ok={GetForegroundWindow() == ownerHwnd}");

            Log("track...");
            int command = TrackPopupMenuEx(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_LEFTALIGN | TPM_TOPALIGN,
                pt.X, pt.Y, ownerHwnd, IntPtr.Zero);

            PostMessage(ownerHwnd, 0x0000, IntPtr.Zero, IntPtr.Zero);
            Log("command=" + command);

            if (command == 0) return false;
            if (command == OUR_COMMAND) return true;

            var info = new CMINVOKECOMMANDINFOEX
            {
                cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                fMask = 0,
                hwnd = ownerHwnd,
                lpVerb = new IntPtr(command - 1),
                nShow = 1
            };

            IntPtr buffer = Marshal.AllocHGlobal(info.cbSize);
            try
            {
                Marshal.StructureToPtr(info, buffer, false);
                contextMenu.InvokeCommand(buffer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            return false;
        }
        catch (Exception ex)
        {
            Log($"EX {ex.GetType().Name}: {ex.Message} | HRESULT=0x{ex.HResult:X8}");
            return false;
        }
        finally
        {
            hook?.Detach();
            if (hMenu != IntPtr.Zero) DestroyMenu(hMenu);
            if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
            if (contextMenu is not null) Marshal.ReleaseComObject(contextMenu);
        }
    }

    /// <summary>Relais des messages nécessaires aux entrées owner-draw du menu.</summary>
    internal interface IContextMenuSuppressor
    {
        void Attach(IContextMenu menu);
        void Detach();
    }

    /// <summary>Transmet WM_INITMENUPOPUP/WM_DRAWITEM à IContextMenu2/3.</summary>
    internal sealed class MenuMessageHook : IContextMenuSuppressor
    {
        private readonly IntPtr _hwnd;
        private IContextMenu? _menu;
        private IContextMenu2? _menu2;
        private IContextMenu3? _menu3;

        public MenuMessageHook(IntPtr hwnd) => _hwnd = hwnd;

        public void Attach(IContextMenu menu)
        {
            _menu = menu;
            _menu2 = menu as IContextMenu2;
            _menu3 = menu as IContextMenu3;

            var source = System.Windows.Interop.HwndSource.FromHwnd(_hwnd);
            source?.AddHook(Hook);
        }

        public void Detach()
        {
            var source = System.Windows.Interop.HwndSource.FromHwnd(_hwnd);
            source?.RemoveHook(Hook);

            _menu = null;
            _menu2 = null;
            _menu3 = null;
        }

        private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_menu is null) return IntPtr.Zero;

            uint message = (uint)msg;
            if (message is not (WM_INITMENUPOPUP or WM_DRAWITEM or WM_MEASUREITEM or WM_MENUCHAR))
                return IntPtr.Zero;

            if (_menu3 is not null)
            {
                _menu3.HandleMenuMsg2(message, wParam, lParam, out IntPtr result);
                handled = true;
                return result;
            }

            if (_menu2 is not null)
            {
                _menu2.HandleMenuMsg(message, wParam, lParam);
                handled = true;
                return IntPtr.Zero;
            }

            return IntPtr.Zero;
        }
    }
}



