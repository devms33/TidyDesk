using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TiroirsBureau.Interop;

namespace TiroirsBureau.Services;

/// <summary>
/// Pose une fenêtre sur la couche bureau : au-dessus du fond d'écran, sous
/// toutes les applications, hors barre des tâches et hors Alt+Tab.
///
/// Deux réglages font tout le travail :
///  - WS_EX_NOACTIVATE  → « Afficher le bureau » (Win+D) ignore la fenêtre
///  - ancrage juste au-dessus de Progman → visible sur le bureau, jamais
///    au-dessus des apps (HWND_BOTTOM la cacherait DERRIÈRE le fond d'écran)
/// </summary>
internal sealed class DesktopLayer
{
    private readonly Window _window;
    private IntPtr _hwnd;
    private DispatcherTimer? _restore;

    public DesktopLayer(Window window) => _window = window;

    public void Attach(bool noActivate = true)
    {
        _hwnd = new WindowInteropHelper(_window).Handle;
        SetNoActivate(noActivate);

        var source = HwndSource.FromHwnd(_hwnd);
        source?.AddHook(WndProc);

        Anchor();
    }

    public void SetNoActivate(bool enabled)
    {
        if (_hwnd == IntPtr.Zero) return;

        long ex = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE).ToInt64();
        long value = enabled ? (ex | Native.WS_EX_NOACTIVATE) : (ex & ~Native.WS_EX_NOACTIVATE);
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, new IntPtr(value));
    }

    public void Anchor()
    {
        if (_hwnd == IntPtr.Zero) return;

        IntPtr anchor = Native.FindDesktopAnchor();
        if (anchor == IntPtr.Zero) return;

        Native.SetWindowPos(_hwnd, anchor, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case Native.WM_WINDOWPOSCHANGING:
            {
                var pos = Marshal.PtrToStructure<Native.WINDOWPOS>(lParam);
                if (pos.hwndInsertAfter == Native.HWND_BOTTOM)
                {
                    IntPtr anchor = Native.FindDesktopAnchor();
                    if (anchor != IntPtr.Zero)
                    {
                        pos.hwndInsertAfter = anchor;
                        pos.flags &= ~Native.SWP_NOZORDER;
                        Marshal.StructureToPtr(pos, lParam, false);
                    }
                }
                break;
            }

            case Native.WM_SIZE:
                if (wParam.ToInt32() == Native.SIZE_MINIMIZED) ScheduleRestore();
                break;

            case Native.WM_SYSCOMMAND:
                if ((wParam.ToInt32() & 0xFFF0) == Native.SC_MINIMIZE)
                {
                    handled = true;
                    return IntPtr.Zero;
                }
                break;
        }

        return IntPtr.Zero;
    }

    private void ScheduleRestore()
    {
        if (_restore is not null) return;

        _restore = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _restore.Tick += (_, _) =>
        {
            _restore?.Stop();
            _restore = null;

            if (_hwnd == IntPtr.Zero) return;
            Native.ShowWindow(_hwnd, Native.SW_SHOWNOACTIVATE);
            Anchor();
        };
        _restore.Start();
    }
}
