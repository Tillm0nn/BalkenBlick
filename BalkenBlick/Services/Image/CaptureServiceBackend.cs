using DirectShowLib;
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Image;

public interface ICaptureServiceBackend : IAsyncDisposable
{
    Task InitializeAsync(int deviceIndex, int initialExposure, CancellationToken cancellationToken = default);
    Task StartStreamAsync(CancellationToken cancellationToken = default);
    Task StopStreamAsync();
    void ApplyManualExposure(int exposureValue);
}

[SupportedOSPlatform("windows")]
public sealed class WindowsDirectShowCaptureBackend : ICaptureServiceBackend
{
    private readonly object _lock = new();
    private readonly BlockingCollection<Action> _staQueue = new();
    private readonly Thread _staThread;

    private int _deviceIndex;
    private int _pendingExposure = -7;
    private bool _isInitialized;
    private bool _isStreaming;
    private bool _isDisposed;

    public WindowsDirectShowCaptureBackend()
    {
        _staThread = new Thread(StaWorkerLoop)
        {
            IsBackground = true,
            Name = "DirectShow-Exposure-STA"
        };
        _staThread.SetApartmentState(ApartmentState.STA);
        _staThread.Start();
    }

    private void StaWorkerLoop()
    {
        try
        {
            foreach (Action work in _staQueue.GetConsumingEnumerable())
            {
                work();
            }
        }
        catch (OperationCanceledException)
        {
            // Normales Beenden beim Dispose
        }
    }

    private Task RunOnStaAsync(Action action, CancellationToken cancellationToken = default)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        if (cancellationToken.IsCancellationRequested)
        {
            tcs.SetCanceled(cancellationToken);
            return tcs.Task;
        }

        try
        {
            _staQueue.Add(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    tcs.TrySetCanceled(cancellationToken);
                    return;
                }

                try
                {
                    action();
                    tcs.TrySetResult();
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            tcs.TrySetException(new ObjectDisposedException(nameof(WindowsDirectShowCaptureBackend)));
        }

        return tcs.Task;
    }

    public Task InitializeAsync(int deviceIndex, int initialExposure, CancellationToken cancellationToken = default)
    {
        return RunOnStaAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_lock)
            {
                ThrowIfDisposed();

                if (_isStreaming)
                    throw new InvalidOperationException("Cannot initialize while stream is running. Call StopStreamAsync() first.");

                if (deviceIndex < 0)
                    throw new ArgumentOutOfRangeException(nameof(deviceIndex));

                DsDevice[] devices = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);
                try
                {
                    if (devices.Length == 0 || deviceIndex >= devices.Length)
                        throw new ArgumentOutOfRangeException(nameof(deviceIndex), $"Video capture device at index {deviceIndex} was not found.");
                }
                finally
                {
                    foreach (var d in devices)
                        d.Dispose();
                }

                _deviceIndex = deviceIndex;
                _pendingExposure = initialExposure;
                _isInitialized = true;

                ApplyManualExposureLocked(deviceIndex, initialExposure);
            }
        }, cancellationToken);
    }

    public Task StartStreamAsync(CancellationToken cancellationToken = default)
    {
        return RunOnStaAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_lock)
            {
                ThrowIfDisposed();
                if (!_isInitialized)
                    throw new InvalidOperationException("Backend is not initialized. Call InitializeAsync(...) first.");

                _isStreaming = true;
            }
        }, cancellationToken);
    }

    public Task StopStreamAsync()
    {
        return RunOnStaAsync(() =>
        {
            lock (_lock)
            {
                _isStreaming = false;
            }
        });
    }

    public void ApplyManualExposure(int exposureValue)
    {
        int deviceIndex;
        lock (_lock)
        {
            if (_isDisposed || !_isInitialized)
                return;

            _pendingExposure = exposureValue;
            deviceIndex = _deviceIndex;
        }

        _ = RunOnStaAsync(() =>
        {
            lock (_lock)
            {
                if (_isDisposed || !_isInitialized)
                    return;

                ApplyManualExposureLocked(deviceIndex, _pendingExposure);
            }
        });
    }

    public ValueTask DisposeAsync()
    {
        lock (_lock)
        {
            if (_isDisposed)
                return ValueTask.CompletedTask;

            _isDisposed = true;
            _isStreaming = false;
            _isInitialized = false;
        }

        _staQueue.CompleteAdding();
        _staThread.Join(TimeSpan.FromSeconds(5));
        _staQueue.Dispose();
        return ValueTask.CompletedTask;
    }

    private static void ApplyManualExposureLocked(int deviceIndex, int exposureValue)
    {
        DsDevice[] devices = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);
        if (deviceIndex < 0 || deviceIndex >= devices.Length)
        {
            foreach (var d in devices)
                d.Dispose();

            throw new ArgumentOutOfRangeException(nameof(deviceIndex), $"Video capture device at index {deviceIndex} was not found.");
        }

        DsDevice selected = devices[deviceIndex];
        object? graphObj = null;
        object? sourceObj = null;

        try
        {
            var graph = (IFilterGraph2)new FilterGraph();
            graphObj = graph;

            Marshal.ThrowExceptionForHR(
                graph.AddSourceFilterForMoniker(selected.Mon, null, selected.Name, out var sourceFilter));
            sourceObj = sourceFilter;

            if (sourceFilter is IAMCameraControl cameraControl)
            {
                int hrRange = cameraControl.GetRange(
                    CameraControlProperty.Exposure,
                    out int min,
                    out int max,
                    out int step,
                    out _,
                    out _);

                if (hrRange >= 0 && min <= max)
                {
                    int clamped = Math.Clamp(exposureValue, min, max);
                    if (step > 0)
                    {
                        clamped = min + (int)Math.Round((double)(clamped - min) / step) * step;
                        clamped = Math.Clamp(clamped, min, max);
                    }

                    Marshal.ThrowExceptionForHR(
                        cameraControl.Set(CameraControlProperty.Exposure, clamped, CameraControlFlags.Manual));
                }
            }
        }
        finally
        {
            if (sourceObj is not null && Marshal.IsComObject(sourceObj))
                Marshal.ReleaseComObject(sourceObj);

            if (graphObj is not null && Marshal.IsComObject(graphObj))
                Marshal.ReleaseComObject(graphObj);

            foreach (var d in devices)
                d.Dispose();
        }
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(WindowsDirectShowCaptureBackend));
    }
}