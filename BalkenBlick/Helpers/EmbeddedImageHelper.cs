using System;
using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace BalkenBlick.Hepers;

public static class EmbeddedImageHelper
{
    public static WriteableBitmap LoadEmbeddedAsWriteableBitmap(string assetUriString)
    {
        var uri = new Uri(assetUriString);
        using Stream stream = AssetLoader.Open(uri);
        using var skBitmap = SKBitmap.Decode(stream);

        if (skBitmap is null)
            throw new InvalidOperationException($"Bild konnte nicht dekodiert werden: {assetUriString}");

        var writeableBitmap = new WriteableBitmap(
            new PixelSize(skBitmap.Width, skBitmap.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        using var frameBuffer = writeableBitmap.Lock();

        var info = new SKImageInfo(
            skBitmap.Width,
            skBitmap.Height,
            SKColorType.Bgra8888,
            SKAlphaType.Premul);

        using var skImage = SKImage.FromBitmap(skBitmap);
        if (!skImage.ReadPixels(info, frameBuffer.Address, frameBuffer.RowBytes, 0, 0))
            throw new InvalidOperationException($"Pixel konnten nicht gelesen werden: {assetUriString}");

        return writeableBitmap;
    }
}