using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TiroirsBureau.Services;

/// <summary>
/// Icône dans la zone de notification, via Shell_NotifyIcon (pas de WinForms :
/// on économise l'assembly et donc de la mémoire).
/// Clic gauche : afficher/masquer la bande. Clic droit : menu.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;

    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const int WM_TRAY = 0x8000 + 42; // WM_APP + 42
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;

    private const uint MF_STRING = 0x00000000;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, out IntPtr large, out IntPtr small, uint count);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string text);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr owner, IntPtr reserved);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private readonly IntPtr _hwnd;
    private readonly Action _onToggle;
    private readonly Action _onQuit;
    private readonly HwndSource? _source;
    private IntPtr _icon;
    private bool _added;

    public TrayIcon(IntPtr hwnd, Action onToggle, Action onQuit)
    {
        _hwnd = hwnd;
        _onToggle = onToggle;
        _onQuit = onQuit;

        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(Hook);

        Add();
    }

    public void Add()
    {
        string? exe = Environment.ProcessPath;
        _icon = IntPtr.Zero;

        if (!string.IsNullOrEmpty(exe))
        {
            ExtractIconEx(exe, 0, out IntPtr large, out _, 1);
            _icon = large;
        }

        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAY,
            hIcon = _icon,
            szTip = "TiroirsBureau"
        };

        _added = Shell_NotifyIcon(NIM_ADD, ref data);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_TRAY) return IntPtr.Zero;

        handled = true;

        switch (lParam.ToInt32())
        {
            case WM_LBUTTONUP:
                _onToggle();
                break;

            case WM_RBUTTONUP:
                ShowMenu();
                break;
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        IntPtr menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        AppendMenu(menu, MF_STRING, new UIntPtr(1), "Afficher / masquer la bande");
        AppendMenu(menu, MF_STRING, new UIntPtr(2), "Quitter TiroirsBureau");

        GetCursorPos(out POINT point);

        // Sans premier plan, le menu se referme au premier clic.
        SetForegroundWindow(_hwnd);

        int command = TrackPopupMenuEx(menu,
            TPM_RETURNCMD | TPM_RIGHTBUTTON, point.X, point.Y, _hwnd, IntPtr.Zero);

        DestroyMenu(menu);

        if (command == 1) _onToggle();
        else if (command == 2) _onQuit();
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1
            };

            Shell_NotifyIcon(NIM_DELETE, ref data);
            _added = false;
        }

        if (_icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }

        _source?.RemoveHook(Hook);
    }
}
