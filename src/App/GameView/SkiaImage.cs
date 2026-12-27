using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace TokaZerkUIConfig.App.GameView;

/// <summary>
/// The one step between the drawing layer and the screen: an
/// <see cref="SKBitmap"/> becomes something Avalonia can draw.
/// </summary>
internal static class SkiaImage
{
    /// <summary>
    /// Copy a renderer's RGBA image into a BGRA surface for Avalonia.
    /// </summary>
    public static WriteableBitmap ToAvalonia(SKBitmap src)
    {
        var size = new PixelSize(src.Width, src.Height);
        var bmp = new WriteableBitmap(size, new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);

        using var fb = bmp.Lock();
        using var img = SKImage.FromBitmap(src);
        img.ReadPixels(
            new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul),
            fb.Address, fb.RowBytes);

        return bmp;
    }
}
