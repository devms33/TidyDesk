using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TiroirsSpike;

/// <summary>
/// Extraction d'icônes de haute qualité.
/// IShellItemImageFactory donne le rendu natif (cache du shell, bonnes tailles,
/// alpha correct) là où Icon.ExtractAssociatedIcon produit de la bouillie.
/// </summary>
internal static class IconExtractor
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [Flags]
    private enum SIIGBF
    {
        RESIZETOFIT = 0x00,
        BIGGERSIZEOK = 0x01,
        MEMORYONLY = 0x02,
        ICONONLY = 0x04,
        THUMBNAILONLY = 0x08,
        INCACHEONLY = 0x10
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;

    /// <summary>Icône carrée de <paramref name="sizePx"/> pixels physiques.</summary>
    public static BitmapSource? GetIcon(string path, int sizePx, bool allowBigger = true)
    {
        return FromShellItem(path, sizePx, allowBigger) ?? FromShellFileInfo(path, sizePx);
    }

    /// <summary>
    /// Variante « mémoire maîtrisée » : on copie les pixels dans un tableau
    /// managé de taille exacte, puis on jette tout ce que le shell a alloué.
    /// Aucune texture ni handle natif n'est conservé au-delà de l'appel.
    /// </summary>
    public static BitmapSource? GetIconOwned(string path, int sizePx)
    {
        BitmapSource? source = GetIcon(path, sizePx, allowBigger: false);
        if (source is null) return null;

        int width = source.PixelWidth;
        int height = source.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];

        BitmapSource readable = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

        readable.CopyPixels(pixels, stride, 0);

        var owned = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        owned.Freeze();
        return owned;
    }

    private static BitmapSource? FromShellItem(string path, int sizePx, bool allowBigger)
    {
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory);
            var size = new SIZE { cx = sizePx, cy = sizePx };

            SIIGBF flags = SIIGBF.ICONONLY;
            if (allowBigger) flags |= SIIGBF.BIGGERSIZEOK;

            int hr = factory.GetImage(size, flags, out hBitmap);
            if (hr != 0 || hBitmap == IntPtr.Zero)
                return null;

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
                Native.DeleteObject(hBitmap);
        }
    }

    private static BitmapSource? FromShellFileInfo(string path, int sizePx)
    {
        var info = new SHFILEINFO();
        try
        {
            IntPtr result = SHGetFileInfo(
                path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
                return null;

            var source = Imaging.CreateBitmapSourceFromHIcon(
                info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (info.hIcon != IntPtr.Zero)
                DestroyIcon(info.hIcon);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
