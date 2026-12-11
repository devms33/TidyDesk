using System.Runtime.InteropServices;

namespace TiroirsBureau.Interop;

/// <summary>Interop Win32 pour poser une fenêtre sur la couche bureau.</summary>
internal static class Native
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    public static readonly IntPtr HWND_BOTTOM = new(1);

    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;

    public const int WM_SIZE = 0x0005;
    public const int WM_SYSCOMMAND = 0x0112;
    public const int WM_COMMAND = 0x0111;
    public const int WM_WINDOWPOSCHANGING = 0x0046;
    public const int WM_DROPFILES = 0x0233;

    public const int SC_MINIMIZE = 0xF020;
    public const int SIZE_MINIMIZED = 1;
    public const int SW_SHOWNOACTIVATE = 4;

    /// <summary>Commande shell « afficher/masquer les icônes du bureau ».</summary>
    public const int CMD_TOGGLE_DESKTOP_ICONS = 0x7402;

    [StructLayout(LayoutKind.Sequential)]
    public struct WINDOWPOS
    {
        public IntPtr hwnd;
        public IntPtr hwndInsertAfter;
        public int x;
        public int y;
        public int cx;
        public int cy;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("gdi32.dll")]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("shell32.dll")]
    public static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFile(IntPtr hDrop, uint iFile, System.Text.StringBuilder? lpszFile, uint cch);

    [DllImport("shell32.dll")]
    private static extern void DragFinish(IntPtr hDrop);

    /// <summary>
    /// Récupère les chemins d'un WM_DROPFILES puis libère la structure.
    /// On passe par WM_DROPFILES plutôt que par AllowDrop de WPF : ce dernier
    /// casse les clics droits sur la fenêtre.
    /// </summary>
    public static List<string> ReadDroppedFiles(IntPtr hDrop)
    {
        var paths = new List<string>();

        try
        {
            uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);

            for (uint i = 0; i < count; i++)
            {
                uint length = DragQueryFile(hDrop, i, null, 0);
                if (length == 0) continue;

                var buffer = new System.Text.StringBuilder((int)length + 1);
                if (DragQueryFile(hDrop, i, buffer, (uint)buffer.Capacity) == 0) continue;

                paths.Add(buffer.ToString());
            }
        }
        finally
        {
            DragFinish(hDrop);
        }

        return paths;
    }

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    public static string ClassNameOf(IntPtr hWnd)
    {
        var buffer = new System.Text.StringBuilder(256);
        GetClassName(hWnd, buffer, buffer.Capacity);
        return buffer.ToString();
    }

    /// <summary>
    /// Fenêtre qui héberge le fond d'écran, sur laquelle s'ancrer pour être
    /// visible « sur le bureau ».
    /// Windows 10/11 : Progman. Nouveau shell Win11 : WinUIDesktopWin32WindowClass.
    /// Repli : un WorkerW plein écran.
    /// </summary>
    public static IntPtr FindDesktopAnchor()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero) return progman;

        IntPtr anchor = IntPtr.Zero;

        EnumWindows((hWnd, _) =>
        {
            if (ClassNameOf(hWnd) != "WinUIDesktopWin32WindowClass") return true;
            anchor = hWnd;
            return false;
        }, IntPtr.Zero);

        if (anchor != IntPtr.Zero) return anchor;

        EnumWindows((hWnd, _) =>
        {
            if (ClassNameOf(hWnd) != "WorkerW") return true;
            if (!GetWindowRect(hWnd, out RECT r)) return true;
            if (r.Right - r.Left < 800 || r.Bottom - r.Top < 600) return true;
            anchor = hWnd;
            return false;
        }, IntPtr.Zero);

        return anchor;
    }

    /// <summary>Bascule les icônes du bureau. false si le shell est méconnaissable.</summary>
    public static bool ToggleDesktopIcons()
    {
        IntPtr defView = IntPtr.Zero;

        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
            defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);

        if (defView == IntPtr.Zero)
        {
            EnumWindows((hWnd, _) =>
            {
                IntPtr child = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (child == IntPtr.Zero) return true;
                defView = child;
                return false;
            }, IntPtr.Zero);
        }

        if (defView == IntPtr.Zero) return false;

        SendMessage(defView, WM_COMMAND, CMD_TOGGLE_DESKTOP_ICONS, IntPtr.Zero);
        return true;
    }
}
