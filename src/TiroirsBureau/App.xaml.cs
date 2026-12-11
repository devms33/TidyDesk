using System.Windows;
using TiroirsBureau.Interop;
using TiroirsBureau.Models;
using TiroirsBureau.Views;

namespace TiroirsBureau;

public partial class App : Application
{
    private static Layout _layout = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnLastWindowClose;

        _layout = LayoutStore.Load();

        if (_layout.Zones.Count == 0)
            _layout.Zones.Add(new ZoneConfig());

        foreach (ZoneConfig zone in _layout.Zones)
            OpenZone(zone);

        if (_layout.Settings.HideNativeIcons)
            Native.ToggleDesktopIcons();
    }

    private static void OpenZone(ZoneConfig zone)
    {
        var window = new ZoneWindow(_layout, zone, () => LayoutStore.Save(_layout));
        window.Show();
    }

    public static void CreateZone()
    {
        var zone = new ZoneConfig
        {
            Title = "Nouveau tiroir",
            X = 140,
            Y = 180 + (_layout.Zones.Count % 5) * 28,
            Width = 360
        };

        _layout.Zones.Add(zone);
        LayoutStore.Save(_layout);
        OpenZone(zone);
    }
}
