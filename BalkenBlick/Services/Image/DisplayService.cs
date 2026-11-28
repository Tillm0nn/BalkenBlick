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
using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Avalonia.Diagnostics;

namespace BalkenBlick.Services.Camera;

public class UiUpdateModel
{
    public WriteableBitmap? UiBitmap;
    public int? FrameNumber;
    public DateTime? Timestamp;
    public bool IsTimelineSelection;
}

public interface IDisplayService : IDisposable
{
    event EventHandler<UiUpdateModel>? UiUpdateEvent;
    bool IsLive { get; set; }

    Task StartAsync();
    Task StopAsync();
    Task SetPreview(bool isPreviewRequested);
    Task SelectFrameForDisplayAsync(int frameNumber, CancellationToken cancellationToken);
    Task<FrameModel?> GetCurrentFrameModelAsync();
}

public class DisplayService : IDisplayService
{
    private readonly IFrameModelPoolService _frameModelPoolService;
    private readonly IFramePersistenceService _framePersistenceService;
    private readonly ChannelReader<FrameModel> _liveFramesFromIndexingChannelReader;
    private readonly ChannelReader<FrameModel> _frameChannelReaderCaptureToDisplay;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private CancellationTokenSource? _ctsPreview;
    private Task? _loopPreview;
    private bool _disposed;
    private readonly object _currentFrameLock = new();
    private FrameModel? _currentFrameModel;
    private long _timelineSelectionId;
    public event EventHandler<UiUpdateModel>? UiUpdateEvent;
    private volatile bool _isLive;
    public bool IsLive
    {
        get => _isLive;
        set
        {
            lock (_currentFrameLock)
            {
                if (_isLive == value)
                    return;

                _isLive = value;
                _timelineSelectionId++;
            }
        }
    }

    public DisplayService(
        [FromKeyedServices("IndexingToDisplay")] ChannelReader<FrameModel> channelReader,
        [FromKeyedServices("CaptureToDisplay")]ChannelReader<FrameModel> frameChannelReaderCaptureToDisplay,
        IFrameModelPoolService frameModelPoolService,
        IFramePersistenceService framePersistenceService)
    {
        _liveFramesFromIndexingChannelReader = channelReader;
        _frameChannelReaderCaptureToDisplay = frameChannelReaderCaptureToDisplay;
        _frameModelPoolService = frameModelPoolService;
        _framePersistenceService = framePersistenceService;
    }

    public async Task SelectFrameForDisplayAsync(int frameNumber, CancellationToken cancellationToken)
    {
        long selectionId;
        lock (_currentFrameLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            selectionId = ++_timelineSelectionId;
        }

        var persistedFrame = await _framePersistenceService.ReadFrameJpegAsync(frameNumber, cancellationToken);
        if (persistedFrame is null || cancellationToken.IsCancellationRequested)
            return;

        FrameModel? frameModel = null;
        WriteableBitmap? bitmap = null;
        FrameModel? previousFrame = null;
        try
        {
            if (cancellationToken.IsCancellationRequested)
                return;

            (frameModel, bitmap) = await Task.Run(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return ((FrameModel?)null, (WriteableBitmap?)null);

                var frame = _frameModelPoolService.RentFrameModel();
                try
                {
                    frame.Bytes = persistedFrame.JpegBytes;
                    frame.Number = persistedFrame.FrameNumber;
                    frame.Timestamp = persistedFrame.Timestamp;

                    using var decodedMat = Cv2.ImDecode(persistedFrame.JpegBytes, ImreadModes.Color);
                    if (decodedMat.Empty())
                        throw new InvalidDataException($"Frame {frameNumber} konnte nicht dekodiert werden.");
                    decodedMat.CopyTo(frame.Mat);

                    if (cancellationToken.IsCancellationRequested)
                        return ((FrameModel?)null, (WriteableBitmap?)null);

                    using var stream = new MemoryStream(persistedFrame.JpegBytes);
                    return (frame, WriteableBitmap.Decode(stream));
                }
                catch
                {
                    _frameModelPoolService.ReturnFrameModel(frame);
                    throw;
                }
            }, cancellationToken);

            if (frameModel is null || bitmap is null || cancellationToken.IsCancellationRequested)
                return;

            lock (_currentFrameLock)
            {
                if (_disposed ||
                    cancellationToken.IsCancellationRequested ||
                    selectionId != _timelineSelectionId ||
                    _isLive)
                {
                    return;
                }

                previousFrame = _currentFrameModel;
                _currentFrameModel = frameModel;
                frameModel = null;
            }

            if (previousFrame is not null)
                _frameModelPoolService.ReturnFrameModel(previousFrame);

            var update = new UiUpdateModel
            {
                FrameNumber = persistedFrame.FrameNumber,
                Timestamp = persistedFrame.Timestamp,
                IsTimelineSelection = true,
                UiBitmap = bitmap
            };
            bitmap = null;

            PublishUiUpdate(update);
        }
        finally
        {
            if (frameModel is not null)
                _frameModelPoolService.ReturnFrameModel(frameModel);
            bitmap?.Dispose();
        }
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

        try
        {
            if (loop != null)
            {
                await loop;
            }
        }
        catch (OperationCanceledException)
        {
            // Reguläres Beenden bei Abbruch
        }
        finally
        {
            cts.Dispose();

            while (_liveFramesFromIndexingChannelReader.TryRead(out var pendingFrame))
            {
                _frameModelPoolService.ReturnFrameModel(pendingFrame);
            }
        }
    }
    public void Dispose()
    {
        lock (_currentFrameLock)
        {
            if (_disposed) return;

            _disposed = true;
            _timelineSelectionId++;
        }

        try
        {
            StopAsync().GetAwaiter().GetResult();
        }
        finally
        {
            FrameModel? currentFrame;
            lock (_currentFrameLock)
            {
                currentFrame = _currentFrameModel;
                _currentFrameModel = null;
            }

            if (currentFrame is not null)
                _frameModelPoolService.ReturnFrameModel(currentFrame);
        }
    }
    private async Task LiveFramesLoop(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / 30.0));

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (!_liveFramesFromIndexingChannelReader.TryRead(out var frame))
                continue;
            WriteableBitmap? bitmap = null;
            FrameModel? previousFrame = null;
            try
            {
                bool shouldCreateBitmap;
                lock (_currentFrameLock)
                    shouldCreateBitmap = _isLive;

                if (shouldCreateBitmap)
                    bitmap = MatToWriteableBitmap(frame.Mat);

                bool isDisplayedFrame;
                lock (_currentFrameLock)
                {
                    isDisplayedFrame = _isLive && bitmap is not null;
                    if (isDisplayedFrame)
                    {
                        frame.AddRef();
                        previousFrame = _currentFrameModel;
                        _currentFrameModel = frame;
                    }
                }

                if (!isDisplayedFrame)
                {
                    bitmap?.Dispose();
                    bitmap = null;
                }

                var update = new UiUpdateModel
                {
                    FrameNumber = frame.Number,
                    Timestamp = isDisplayedFrame ? frame.Timestamp : null,
                    UiBitmap = bitmap
                };
                bitmap = null;

                if (previousFrame is not null)
                {
                    _frameModelPoolService.ReturnFrameModel(previousFrame);
                    previousFrame = null;
                }

                PublishUiUpdate(update);
            }
            finally
            {
                bitmap?.Dispose();
                if (previousFrame is not null)
                    _frameModelPoolService.ReturnFrameModel(previousFrame);
                _frameModelPoolService.ReturnFrameModel(frame);
            }
        }
    }
    public async Task SetPreview(bool isPreviewRequested)
    {
        Debug.WriteLine($"Requested Preview: {isPreviewRequested}");

        if (isPreviewRequested)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DisplayService));

            if (_cts != null)
                return;

            _ctsPreview = new CancellationTokenSource();

            _loopPreview = Task.Run(
                () => PreviewFramesLoopAsync(_ctsPreview.Token),
                _ctsPreview.Token);

            return;
        }
        else
        {
            if (_ctsPreview == null)
                return;

            var ctsPre = _ctsPreview;
            var loopPre = _loopPreview;

            _ctsPreview = null;
            _loopPreview = null;

            ctsPre.Cancel();

            try
            {
                if (loopPre != null)
                    await loopPre;
            }
            catch (OperationCanceledException)
            {
                // Reguläres Beenden bei Abbruch
            }
            finally
            {
                ctsPre.Dispose();

                while (_frameChannelReaderCaptureToDisplay.TryRead(out var pendingFrame))
                {
                    _frameModelPoolService.ReturnFrameModel(pendingFrame);
                }
            }
        }
    }
    private async Task PreviewFramesLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / 30.0));

        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            if (!_frameChannelReaderCaptureToDisplay.TryRead(out var frame))
                continue;
            WriteableBitmap? bitmap = null;
            FrameModel? previousFrame = null;
            try
            {
                bitmap = MatToWriteableBitmap(frame.Mat);

                lock (_currentFrameLock)
                {
                    if (bitmap is not null)
                    {
                        frame.AddRef();
                        previousFrame = _currentFrameModel;
                        _currentFrameModel = frame;
                    }
                }

                var update = new UiUpdateModel
                {
                    UiBitmap = bitmap
                };

                bitmap = null;

                if (previousFrame is not null)
                {
                    _frameModelPoolService.ReturnFrameModel(previousFrame);
                    previousFrame = null;
                }

                PublishUiUpdate(update);
            }
            finally
            {
                bitmap?.Dispose();
                if (previousFrame is not null)
                    _frameModelPoolService.ReturnFrameModel(previousFrame);
                _frameModelPoolService.ReturnFrameModel(frame);
            }
        }
    }
    private void PublishUiUpdate(UiUpdateModel update)
    {
        var handler = UiUpdateEvent;
        if (handler is null)
        {
            update.UiBitmap?.Dispose();
            return;
        }

        try
        {
            handler.Invoke(this, update);
        }
        catch
        {
            update.UiBitmap?.Dispose();
            throw;
        }
    }
    public static WriteableBitmap MatToWriteableBitmap(Mat matFrame)
    {
        if (matFrame.Empty())
            throw new ArgumentException("Mat ist leer.", nameof(matFrame));

        using var bgraFrame = new Mat();
        switch (matFrame.Channels())
        {
            case 3:
                Cv2.CvtColor(matFrame, bgraFrame, ColorConversionCodes.BGR2BGRA);
                break;
            case 4:
                matFrame.CopyTo(bgraFrame);
                break;
            default:
                throw new ArgumentException(
                    $"Nicht unterstützte Kanalzahl: {matFrame.Channels()}",
                    nameof(matFrame));
        }

        var pixelSize = new PixelSize(bgraFrame.Width, bgraFrame.Height);
        var dpi = new Vector(96, 96);
        var wb = new WriteableBitmap(pixelSize, dpi, PixelFormat.Bgra8888, AlphaFormat.Premul);

        using var frameBuffer = wb.Lock();
        var bytesPerRow = checked(pixelSize.Width * 4);

        unsafe
        {
            for (var y = 0; y < pixelSize.Height; y++)
            {
                var sourceRow = (byte*)bgraFrame.Data + y * bgraFrame.Step();
                var destinationRow = (byte*)frameBuffer.Address + y * frameBuffer.RowBytes;

                Buffer.MemoryCopy(
                    sourceRow,
                    destinationRow,
                    frameBuffer.RowBytes,
                    bytesPerRow);
            }
        }

        return wb;
    }
    public Task<FrameModel?> GetCurrentFrameModelAsync()
    {
        lock (_currentFrameLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_currentFrameModel is null)
                return Task.FromResult<FrameModel?>(null);

            _currentFrameModel.AddRef();
            return Task.FromResult<FrameModel?>(_currentFrameModel);
        }
    }
}

