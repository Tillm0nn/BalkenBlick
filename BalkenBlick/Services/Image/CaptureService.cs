using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Image;

public enum CaptureState
{
    Uninitialized = 0,
    Initialized = 1,
    RunningRec = 2,
    RunningPreview = 3,
    Disposed = 4
}

public interface ICaptureService : IAsyncDisposable
{
    CaptureState State { get; }
    int CurrentExposure { get; }
    long CaptureNumber { get; }

    Task InitializeAsync(int deviceIndex, int initialExposure = -7, CancellationToken cancellationToken = default);
    Task StartRecAsync(CancellationToken cancellationToken = default);
    Task StartPreviewAsync(CancellationToken cancellationToken = default);
    Task StopAsync();
    void SetManualExposure(int exposureValue);
}

public sealed class CaptureService : ICaptureService, IAsyncDisposable
{
    private const int DefaultExposure = -7;
    private const int MinExposure = -13;
    private const int MaxExposure = -1;
    private const int TargetWidth = 640;
    private const int TargetHeight = 480;
    private const int TargetFps = 120;

    private readonly ICaptureServiceBackend _captureServiceBackend;
    private readonly IFrameModelPoolService _frameModelPoolService;
    private readonly ChannelWriter<FrameModel> _frameChannelWriterCaptureToMotion;
    private readonly ChannelWriter<FrameModel> _frameChannelWriterCaptureToPreview;

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly object _exposureLock = new();

    private CaptureState _state = CaptureState.Uninitialized;
    private int _currentExposure = DefaultExposure;
    private int _deviceIndex;
    private long _captureNumber;

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;

    public CaptureService(
        ICaptureServiceBackend captureServiceBackend,
        IFrameModelPoolService frameModelPoolService,
        [FromKeyedServices("CaptureToMotion")] ChannelWriter<FrameModel> frameChannelWriterCaptureToMotion,
        [FromKeyedServices("CaptureToPreview")] ChannelWriter<FrameModel> frameChannelWriterCaptureToPreview)
    {
        _captureServiceBackend = captureServiceBackend;
        _frameModelPoolService = frameModelPoolService;
        _frameChannelWriterCaptureToMotion = frameChannelWriterCaptureToMotion;
        _frameChannelWriterCaptureToPreview = frameChannelWriterCaptureToPreview;
    }

    public CaptureState State
    {
        get
        {
            lock (_exposureLock)
            {
                return _state;
            }
        }
    }

    public int CurrentExposure
    {
        get
        {
            lock (_exposureLock)
            {
                return _currentExposure;
            }
        }
    }

    public long CaptureNumber => Interlocked.Read(ref _captureNumber);

    public async Task InitializeAsync(
        int deviceIndex,
        int initialExposure = DefaultExposure,
        CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();

            if (State is CaptureState.RunningRec or CaptureState.RunningPreview)
            {
                throw new InvalidOperationException(
                    $"Cannot initialize while capture is running in state '{State}'. Call StopAsync() first.");
            }

            if (deviceIndex < 0)
                throw new ArgumentOutOfRangeException(nameof(deviceIndex));

            int clampedExposure = ClampExposure(initialExposure);

            await _captureServiceBackend.InitializeAsync(deviceIndex, clampedExposure, cancellationToken).ConfigureAwait(false);

            lock (_exposureLock)
            {
                _deviceIndex = deviceIndex;
                _currentExposure = clampedExposure;
                _state = CaptureState.Initialized;
            }

            ApplyExposureInternal(clampedExposure);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public Task StartRecAsync(CancellationToken cancellationToken = default)
        => StartInternalAsync(CaptureState.RunningRec, cancellationToken);

    public Task StartPreviewAsync(CancellationToken cancellationToken = default)
        => StartInternalAsync(CaptureState.RunningPreview, cancellationToken);

    private async Task StartInternalAsync(CaptureState targetState, CancellationToken cancellationToken)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();

            if (targetState is not (CaptureState.RunningRec or CaptureState.RunningPreview))
                throw new ArgumentOutOfRangeException(nameof(targetState));

            if (targetState == CaptureState.RunningPreview && _frameChannelWriterCaptureToPreview is null)
            {
                throw new InvalidOperationException(
                    "Preview pipeline writer (_previewFrameChannelWriter) is not configured.");
            }

            if (State == targetState)
                return;

            if (State is CaptureState.RunningRec or CaptureState.RunningPreview)
            {
                throw new InvalidOperationException(
                    $"Capture is already active in state '{State}'. Stop it first before switching modes.");
            }

            if (State == CaptureState.Uninitialized)
            {
                throw new InvalidOperationException(
                    "CameraCaptureService is not initialized. Call InitializeAsync(...) first.");
            }

            int deviceIdx;
            int exposureToApply;
            lock (_exposureLock)
            {
                deviceIdx = _deviceIndex;
                exposureToApply = _currentExposure;
            }

            _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            CancellationToken loopToken = _loopCts.Token;

            lock (_exposureLock)
            {
                _state = targetState;
            }

            try
            {
                await _captureServiceBackend.StartStreamAsync(loopToken).ConfigureAwait(false);
                ApplyExposureInternal(exposureToApply);

                _loopTask = Task.Factory.StartNew(
                    () => ProcessFramesLoopAsync(deviceIdx, targetState, loopToken).GetAwaiter().GetResult(),
                    loopToken,
                    TaskCreationOptions.LongRunning,
                    TaskScheduler.Default);
            }
            catch
            {
                lock (_exposureLock)
                {
                    if (_state != CaptureState.Disposed)
                        _state = CaptureState.Initialized;
                }

                _loopCts?.Dispose();
                _loopCts = null;
                throw;
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopAsync()
    {
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (State == CaptureState.Disposed)
                return;

            if (State is not (CaptureState.RunningRec or CaptureState.RunningPreview))
                return;

            try
            {
                _loopCts?.Cancel();
                await _captureServiceBackend.StopStreamAsync().ConfigureAwait(false);

                if (_loopTask is not null)
                {
                    await _loopTask.ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Erwartet beim Beenden des Loops
            }
            finally
            {
                _loopCts?.Dispose();
                _loopCts = null;
                _loopTask = null;

                lock (_exposureLock)
                {
                    if (_state != CaptureState.Disposed)
                        _state = CaptureState.Initialized;
                }
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    /// <summary>
    /// Ändert die Belichtungszeit zur Laufzeit. Immer manuell, niemals Auto.
    /// </summary>
    public void SetManualExposure(int exposureValue)
    {
        int clamped = ClampExposure(exposureValue);

        lock (_exposureLock)
        {
            if (_state == CaptureState.Disposed)
                throw new ObjectDisposedException(nameof(CaptureService));

            _currentExposure = clamped;

            if (_state != CaptureState.Uninitialized)
            {
                _captureServiceBackend.ApplyManualExposure(clamped);
            }
        }
    }

    private void ApplyExposureInternal(int clampedExposure)
    {
        lock (_exposureLock)
        {
            if (_state == CaptureState.Disposed)
                return;

            _currentExposure = clampedExposure;
            _captureServiceBackend.ApplyManualExposure(clampedExposure);
        }
    }

    private async Task ProcessFramesLoopAsync(int deviceIndex, CaptureState activeMode, CancellationToken token)
    {
        ChannelWriter<FrameModel> targetWriter = activeMode == CaptureState.RunningPreview
            ? (_frameChannelWriterCaptureToPreview ?? throw new InvalidOperationException("Preview channel writer is null."))
            : _frameChannelWriterCaptureToMotion;

        using var capture = new VideoCapture(deviceIndex, VideoCaptureAPIs.DSHOW);
        if (!capture.IsOpened())
        {
            throw new InvalidOperationException($"Could not open camera {deviceIndex} with VideoCaptureAPIs.DSHOW.");
        }

        capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC('M', 'J', 'P', 'G'));
        capture.Set(VideoCaptureProperties.FrameWidth, TargetWidth);
        capture.Set(VideoCaptureProperties.FrameHeight, TargetHeight);
        capture.Set(VideoCaptureProperties.Fps, TargetFps);

#if DEBUG
        long framesInRateWindow = 0;
        long readCallsInRateWindow = 0;
        double readTimeMsInRateWindow = 0.0;
        double writeWaitMsInRateWindow = 0.0;
        long rateWindowStart = Environment.TickCount64;
#endif

        using var frame = new Mat();

        while (!token.IsCancellationRequested)
        {
            try
            {
#if DEBUG
                long readStart = Stopwatch.GetTimestamp();
#endif
                bool ok = capture.Read(frame);
                if (!ok || frame.Empty())
                    continue;

                FrameModel frameModel = _frameModelPoolService.RentFrameModel();
                long nextNumber = Interlocked.Increment(ref _captureNumber);
                frameModel.CaptureNumber = nextNumber;

                if (frameModel.Mat is null || frameModel.Mat.IsDisposed)
                {
                    frameModel.Mat = frame.Clone();
                }
                else if (frameModel.Mat.Size() == frame.Size() && frameModel.Mat.Type() == frame.Type())
                {
                    frame.CopyTo(frameModel.Mat);
                }
                else
                {
                    frameModel.Mat.Dispose();
                    frameModel.Mat = frame.Clone();
                }
#if DEBUG
                readTimeMsInRateWindow +=
                    (Stopwatch.GetTimestamp() - readStart) * 1000.0 / Stopwatch.Frequency;
                readCallsInRateWindow++;
                framesInRateWindow++;

                long writeStart = Stopwatch.GetTimestamp();
#endif
                await targetWriter.WriteAsync(frameModel, token).ConfigureAwait(false);
#if DEBUG
                writeWaitMsInRateWindow +=
                    (Stopwatch.GetTimestamp() - writeStart) * 1000.0 / Stopwatch.Frequency;

                var rateNow = Environment.TickCount64;
                var elapsedMs = rateNow - rateWindowStart;
                if (elapsedMs >= 1000)
                {
                    double avgReadMs = readCallsInRateWindow > 0
                        ? readTimeMsInRateWindow / readCallsInRateWindow
                        : 0.0;
                    double avgChannelWriteMs = framesInRateWindow > 0
                        ? writeWaitMsInRateWindow / framesInRateWindow
                        : 0.0;

                    Debug.WriteLine(
                        $"[RATE][CAPTURE] fps={framesInRateWindow * 1000.0 / elapsedMs:F1} " +
                        $"total={CaptureNumber} " +
                        $"avgReadMs={avgReadMs:F2} " +
                        $"avgChannelWriteMs={avgChannelWriteMs:F2}");

                    framesInRateWindow = 0;
                    readCallsInRateWindow = 0;
                    readTimeMsInRateWindow = 0.0;
                    writeWaitMsInRateWindow = 0.0;
                    rateWindowStart = rateNow;
                }
#endif
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _lifecycleLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (State == CaptureState.Disposed)
                return;

            try
            {
                _loopCts?.Cancel();
                await _captureServiceBackend.StopStreamAsync().ConfigureAwait(false);

                if (_loopTask is not null)
                {
                    await _loopTask.ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Erwartet beim Dispose
            }
            finally
            {
                _loopCts?.Dispose();
                _loopCts = null;
                _loopTask = null;

                lock (_exposureLock)
                {
                    _state = CaptureState.Disposed;
                }
            }

            await _captureServiceBackend.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            _lifecycleLock.Release();
            _lifecycleLock.Dispose();
        }
    }

    private static int ClampExposure(int value) => Math.Clamp(value, MinExposure, MaxExposure);

    private void ThrowIfDisposed()
    {
        if (State == CaptureState.Disposed)
            throw new ObjectDisposedException(nameof(CaptureService));
    }
}