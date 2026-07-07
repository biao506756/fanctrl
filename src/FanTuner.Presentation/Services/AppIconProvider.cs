using FanTuner.Application.Runtime;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FanTuner.Presentation.Services;

public static class AppIconProvider
{
    private static ImageSource? _windowIcon;

    public static Icon GetTrayIcon(TrayIconKind kind = TrayIconKind.Normal)
        => TrayIconFactory.Get(kind);

    public static ImageSource? GetWindowIcon()
    {
        if (_windowIcon is not null)
            return _windowIcon;

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "FanTuner.ico");
        if (!File.Exists(path))
            return null;

        using var stream = File.OpenRead(path);
        var decoder = new IconBitmapDecoder(
            stream,
            BitmapCreateOptions.None,
            BitmapCacheOption.OnLoad);

        _windowIcon = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
        return _windowIcon;
    }

    public static void ApplyToWindow(Window window)
    {
        var icon = GetWindowIcon();
        if (icon is not null)
            window.Icon = icon;
    }
}
