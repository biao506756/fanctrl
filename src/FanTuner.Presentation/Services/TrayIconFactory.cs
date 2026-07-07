using FanTuner.Application.Runtime;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace FanTuner.Presentation.Services;

internal static class TrayIconFactory
{
    private static readonly Dictionary<TrayIconKind, Icon> Cache = new();

    public static Icon Get(TrayIconKind kind)
    {
        if (Cache.TryGetValue(kind, out var cached))
            return cached;

        var icon = kind switch
        {
            TrayIconKind.Warning => CreateTintedIcon(250, 179, 135, 0.42f),
            TrayIconKind.Suspended => CreateGrayscaleIcon(0.55f),
            TrayIconKind.Active => CreateTintedIcon(148, 226, 213, 0.18f),
            _ => LoadBaseIcon()
        };

        Cache[kind] = icon;
        return icon;
    }

    private static Icon LoadBaseIcon()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "FanTuner.ico");
        if (File.Exists(path))
            return new Icon(path);

        return SystemIcons.Application;
    }

    private static Icon CreateTintedIcon(byte r, byte g, byte b, float amount)
    {
        using var bitmap = LoadSourceBitmap(32);
        ApplyTint(bitmap, r, g, b, amount);
        return BitmapToIcon(bitmap);
    }

    private static Icon CreateGrayscaleIcon(float dimming)
    {
        using var bitmap = LoadSourceBitmap(32);
        ApplyGrayscale(bitmap, dimming);
        return BitmapToIcon(bitmap);
    }

    private static Bitmap LoadSourceBitmap(int size)
    {
        var pngPath = Path.Combine(AppContext.BaseDirectory, "Assets", "FanTuner_icon_256.png");
        if (!File.Exists(pngPath))
            return new Bitmap(size, size);

        using var source = Image.FromFile(pngPath);
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.DrawImage(source, 0, 0, size, size);
        return bitmap;
    }

    private static void ApplyTint(Bitmap bitmap, byte r, byte g, byte b, float amount)
    {
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A < 16)
                    continue;

                var nr = (byte)Math.Clamp(pixel.R * (1 - amount) + r * amount, 0, 255);
                var ng = (byte)Math.Clamp(pixel.G * (1 - amount) + g * amount, 0, 255);
                var nb = (byte)Math.Clamp(pixel.B * (1 - amount) + b * amount, 0, 255);
                bitmap.SetPixel(x, y, Color.FromArgb(pixel.A, nr, ng, nb));
            }
        }
    }

    private static void ApplyGrayscale(Bitmap bitmap, float dimming)
    {
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.A < 16)
                    continue;

                var gray = (byte)(pixel.R * 0.299 + pixel.G * 0.587 + pixel.B * 0.114);
                gray = (byte)Math.Clamp(gray * dimming, 0, 255);
                bitmap.SetPixel(x, y, Color.FromArgb(pixel.A, gray, gray, gray));
            }
        }
    }

    private static Icon BitmapToIcon(Bitmap bitmap)
    {
        var handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
