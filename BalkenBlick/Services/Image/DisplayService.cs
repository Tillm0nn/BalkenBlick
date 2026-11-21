using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BalkenBlick.Models;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using SkiaSharp;
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera;
public class UiUpdateModel
{
    public WriteableBitmap? UiBitmap;
    public int? FrameNumber;
}

public interface IDisplayService : IDisposable
{
    event EventHandler<UiUpdateModel>? UiUpdateEvent;
    bool IsLive { get; set; }

    Task StartAsync();
    Task StopAsync();
    Task<WriteableBitmap?> GetFrameForIndexAsync(int FrameNumber, CancellationToken cancellationToken);
}

public class DisplayService : IDisplayService
{
    private readonly IFrameModelPoolService _frameModelPoolService;
    private readonly IFramePersistenceService _framePersistenceService;
    private readonly ChannelReader<FrameModel> _liveFramesFromIndexingChannelReader;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private bool _disposed;
    public event EventHandler<UiUpdateModel>? UiUpdateEvent;
    private volatile bool _isLive;
    public bool IsLive
    {
        get => _isLive;
        set => _isLive = value;
    }
    public DisplayService(
        [FromKeyedServices("IndexingToDisplay")] ChannelReader<FrameModel> channelReader,
        IFrameModelPoolService frameModelPoolService,
        IFramePersistenceService framePersistenceService)
    {
        _liveFramesFromIndexingChannelReader = channelReader;
        _frameModelPoolService = frameModelPoolService;
        _framePersistenceService = framePersistenceService;
    }

    public Task StartAsync()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(DisplayService));
        if (_cts != null) return Task.CompletedTask;
        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => LiveFramesLoop(_cts.Token), _cts.Token);
        return Task.CompletedTask;
    }
    public async Task StopAsync()
    {
        if (_cts == null) return;

        var cts = _cts;
        var loop = _loop;

        _cts = null;
        _loop = null;

        cts.Cancel();

        if (loop != null)
        {
            try
            {
                await loop;
            }
            catch (OperationCanceledException)
            {
                // Reguläres Beenden bei Abbruch
            }
        }

        cts.Dispose();

        while (_liveFramesFromIndexingChannelReader.TryRead(out var pendingFrame))
        {
            _frameModelPoolService.ReturnFrameModel(pendingFrame);
        }
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    public async Task LiveFramesLoop(CancellationToken cancellationToken)
    {

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / 30.0));

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (!_liveFramesFromIndexingChannelReader.TryRead(out var frame))
                continue;
            try
            {
                var update = new UiUpdateModel
                {
                    FrameNumber = frame.Number,
                    UiBitmap = _isLive ? MatToWriteableBitmap(frame.Mat) : null
                };

                var handler = UiUpdateEvent;
                if (handler is null)
                    update.UiBitmap?.Dispose();
                else
                    handler.Invoke(this, update);
            }
            finally
            {
                _frameModelPoolService.ReturnFrameModel(frame);
            }
        }
    }

    public static WriteableBitmap MatToWriteableBitmap(Mat matFrame)
    {
        if (matFrame.Empty())
            throw new ArgumentException("Mat ist leer.", nameof(matFrame));

        // Beispiel für BGRA (4 Kanäle) -> passt direkt zu PixelFormat.Bgra8888
        // Falls matFrame BGR (3 Kanäle) ist, vorher ggf. Cv2.CvtColor(matFrame, bgra, ColorConversionCodes.BGR2BGRA)
        var pixelSize = new PixelSize(matFrame.Width, matFrame.Height);
        var dpi = new Vector(96, 96);
        var wb = new WriteableBitmap(pixelSize, dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);

        using var frameBuffer = wb.Lock();
        long totalBytes = (long)matFrame.Step() * matFrame.Height;

        unsafe
        {
            Buffer.MemoryCopy(
                source: (void*)matFrame.Data,
                destination: (void*)frameBuffer.Address,
                destinationSizeInBytes: frameBuffer.RowBytes * pixelSize.Height,
                sourceBytesToCopy: totalBytes);
        }

        return wb;
    }

    public async Task<WriteableBitmap?> GetFrameForIndexAsync(int frameNumber, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Asynchrones Laden der Bytes (blockiert den UI-Thread nicht)
            byte[]? bytes = await _framePersistenceService.ReadFrameJpegAsync(frameNumber, cancellationToken);

            if (bytes is null || bytes.Length == 0)
                return null;

            // 2. CPU-intensives JPEG-Dekodieren in einen Hintergrund-Thread auslagern
            return await Task.Run(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return null;

                using var stream = new MemoryStream(bytes);
                var bitmap = WriteableBitmap.Decode(stream);

                // Decode selbst ist nicht abbrechbar. Bei Abbruch währenddessen
                // das bereits erzeugte Bitmap freigeben, statt es zu verlieren.
                if (cancellationToken.IsCancellationRequested)
                {
                    bitmap.Dispose();
                    return null;
                }

                return bitmap;
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Debug.WriteLine(
                $"[TIMELINE-READ-CANCELED] {DateTime.Now:HH:mm:ss.fff} frame={frameNumber}");
            // Das Laden wird z. B. beim schnellen Verschieben des Sliders ersetzt.
            return null;
        }
    }
}

