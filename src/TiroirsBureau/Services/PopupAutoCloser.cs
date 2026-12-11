using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TiroirsBureau.Services;

/// <summary>
/// Ferme un popup quand on clique ailleurs — y compris sur le bureau.
///
/// Le <c>StaysOpen = false</c> de WPF ne suffit pas : nos fenêtres ne sont pas
/// activables, donc un clic sur le bureau ne revient jamais à l'application.
/// On surveille donc le bouton gauche au niveau du système.
/// </summary>
internal static class PopupAutoCloser
{
    private const int VK_LBUTTON = 0x01;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    private const uint GA_ROOT = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    public static void Attach(Popup popup, IntPtr anchorHwnd)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        bool armed = false;

        timer.Tick += (_, _) =>
        {
            if (!popup.IsOpen)
            {
                timer.Stop();
                return;
            }

            bool down = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;

            // On attend que le bouton soit relâché après le clic d'ouverture.
            if (!down)
            {
                armed = true;
                return;
            }

            if (!armed) return;

            if (!GetCursorPos(out POINT point)) return;

            IntPtr under = GetAncestor(WindowFromPoint(point), GA_ROOT);
            IntPtr popupHwnd = PopupHandle(popup);

            if (under == anchorHwnd) return;
            if (popupHwnd != IntPtr.Zero && under == popupHwnd) return;

            popup.IsOpen = false;
            timer.Stop();
        };

        timer.Start();
    }

    private static IntPtr PopupHandle(Popup popup)
    {
        if (popup.Child is null) return IntPtr.Zero;

        var source = PresentationSource.FromVisual(popup.Child) as HwndSource;
        return source?.Handle ?? IntPtr.Zero;
    }
}
