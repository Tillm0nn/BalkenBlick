using BalkenBlick.Models;
using DirectShowLib;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Channels;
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
    private const int TargetWidth = 640;
    private const int TargetHeight = 480;

    // MJPEG Subtype GUID: 47504A4D-0000-0010-8000-00AA00389B71
    private static readonly Guid MediaSubTypeMjpg = new("47504A4D-0000-0010-8000-00AA00389B71");

    private readonly ChannelWriter<PooledRawFrame> _rawFrameWriter;
    private readonly object _comLock = new();

    private readonly BlockingCollection<Action> _staQueue = new();
    private readonly Thread _staThread;

    private IFilterGraph2? _filterGraph;
    private ICaptureGraphBuilder2? _captureGraphBuilder;
    private IMediaControl? _mediaControl;
    private IBaseFilter? _captureFilter;
    private IBaseFilter? _sampleGrabberFilter;
    private ISampleGrabber? _sampleGrabber;
    private IBaseFilter? _nullRendererFilter;
    private IAMCameraControl? _cameraControl;
    private SampleGrabberCallback? _callback;

    private volatile bool _isStreaming;
    private bool _isDisposed;
    private int _exposureMin = -13;
    private int _exposureMax = -1;

    public WindowsDirectShowCaptureBackend(
        [FromKeyedServices("CaptureBackendToCapture")] ChannelWriter<PooledRawFrame> channelWriter)
    {
        _rawFrameWriter = channelWriter ?? throw new ArgumentNullException(nameof(channelWriter));

        _staThread = new Thread(StaWorkerLoop)
        {
            IsBackground = true,
            Name = "DirectShow-STA-Thread"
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

            lock (_comLock)
            {
                ThrowIfDisposed();

                if (_isStreaming)
                    throw new InvalidOperationException("Cannot initialize while stream is running. Call StopStreamAsync() first.");

                ReleaseGraphObjectsLocked();

                try
                {
                    BuildGraphLocked(deviceIndex, cancellationToken);
                    QueryExposureCapabilitiesLocked();
                    ApplyManualExposureLocked(initialExposure);
                }
                catch
                {
                    ReleaseGraphObjectsLocked();
                    throw;
                }
            }
        }, cancellationToken);
    }

    public Task StartStreamAsync(CancellationToken cancellationToken = default)
    {
        return RunOnStaAsync(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            lock (_comLock)
            {
                ThrowIfDisposed();
                EnsureInitializedLocked();

                if (_isStreaming)
                    return;

                int hr = _mediaControl!.Run();
                Marshal.ThrowExceptionForHR(hr);
                _isStreaming = true;
            }
        }, cancellationToken);
    }

    public Task StopStreamAsync()
    {
        return RunOnStaAsync(() =>
        {
            lock (_comLock)
            {
                if (!_isStreaming)
                    return;

                _isStreaming = false;

                if (_mediaControl is not null)
                {
                    int hr = _mediaControl.Stop();
                    if (hr < 0)
                        Marshal.ThrowExceptionForHR(hr);
                }
            }
        });
    }

    public void ApplyManualExposure(int exposureValue)
    {
        _ = RunOnStaAsync(() =>
        {
            lock (_comLock)
            {
                if (_isDisposed || _cameraControl is null)
                    return;

                ApplyManualExposureLocked(exposureValue);
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        await StopStreamAsync().ConfigureAwait(false);

        await RunOnStaAsync(() =>
        {
            lock (_comLock)
            {
                if (_isDisposed)
                    return;

                _isDisposed = true;
                ReleaseGraphObjectsLocked();
            }
        }).ConfigureAwait(false);

        _staQueue.CompleteAdding();
        _staThread.Join(TimeSpan.FromSeconds(5));
        _staQueue.Dispose();
    }

    private void BuildGraphLocked(int deviceIndex, CancellationToken cancellationToken)
    {
        if (deviceIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(deviceIndex));

        DsDevice[] devices = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);
        if (devices.Length == 0 || deviceIndex >= devices.Length)
        {
            foreach (var d in devices)
                d.Dispose();

            throw new ArgumentOutOfRangeException(nameof(deviceIndex), $"Video capture device at index {deviceIndex} was not found.");
        }

        DsDevice selectedDevice = devices[deviceIndex];
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            _filterGraph = (IFilterGraph2)new FilterGraph();
            _captureGraphBuilder = (ICaptureGraphBuilder2)new CaptureGraphBuilder2();
            Marshal.ThrowExceptionForHR(_captureGraphBuilder.SetFiltergraph(_filterGraph));

            // 1. Capture-Filter über Moniker in den Graph hängen (wie in Program.cs)
            Marshal.ThrowExceptionForHR(
                _filterGraph.AddSourceFilterForMoniker(selectedDevice.Mon, null, selectedDevice.Name, out IBaseFilter sourceFilter));
            _captureFilter = sourceFilter;
            cancellationToken.ThrowIfCancellationRequested();

            // 2. MJPEG-Format konfigurieren
            ConfigureMjpegFormatLocked(_captureGraphBuilder, _captureFilter, TargetWidth, TargetHeight);
            cancellationToken.ThrowIfCancellationRequested();

            _cameraControl = _captureFilter as IAMCameraControl;

            // 3. SampleGrabber + NullRenderer einrichten
            var sampleGrabber = (ISampleGrabber)new SampleGrabber();
            _sampleGrabber = sampleGrabber;
            _sampleGrabberFilter = (IBaseFilter)sampleGrabber;

            var desiredMediaType = new AMMediaType
            {
                majorType = DirectShowLib.MediaType.Video,
                subType = MediaSubTypeMjpg,
                formatType = DirectShowLib.FormatType.VideoInfo
            };

            try
            {
                Marshal.ThrowExceptionForHR(_sampleGrabber.SetMediaType(desiredMediaType));
            }
            finally
            {
                DsUtils.FreeAMMediaType(desiredMediaType);
            }

            Marshal.ThrowExceptionForHR(_sampleGrabber.SetBufferSamples(false));
            Marshal.ThrowExceptionForHR(_sampleGrabber.SetOneShot(false));

            _callback = new SampleGrabberCallback(
                rawFrameWriter: _rawFrameWriter,
                isStreamingAccessor: () => _isStreaming && !_isDisposed);

            Marshal.ThrowExceptionForHR(_sampleGrabber.SetCallback(_callback, 1)); // 1 = BufferCB
            Marshal.ThrowExceptionForHR(_filterGraph.AddFilter(_sampleGrabberFilter, "Sample Grabber"));

            _nullRendererFilter = (IBaseFilter)new NullRenderer();
            Marshal.ThrowExceptionForHR(_filterGraph.AddFilter(_nullRendererFilter, "Null Renderer"));

            Marshal.ThrowExceptionForHR(_captureGraphBuilder.RenderStream(
                PinCategory.Capture,
                DirectShowLib.MediaType.Video,
                _captureFilter,
                _sampleGrabberFilter,
                _nullRendererFilter));

            _mediaControl = (IMediaControl)_filterGraph;
        }
        finally
        {
            foreach (var d in devices)
                d.Dispose();
        }
    }

    private static void ConfigureMjpegFormatLocked(
        ICaptureGraphBuilder2 graphBuilder,
        IBaseFilter captureFilter,
        int width,
        int height)
    {
        object? streamConfigObj = null;
        IntPtr capsPtr = IntPtr.Zero;

        try
        {
            int hr = graphBuilder.FindInterface(
                PinCategory.Capture,
                DirectShowLib.MediaType.Video,
                captureFilter,
                typeof(IAMStreamConfig).GUID,
                out streamConfigObj);

            Marshal.ThrowExceptionForHR(hr);

            if (streamConfigObj is not IAMStreamConfig streamConfig)
                throw new InvalidOperationException("Capture filter does not expose IAMStreamConfig.");

            Marshal.ThrowExceptionForHR(streamConfig.GetNumberOfCapabilities(out int count, out int size));
            capsPtr = Marshal.AllocCoTaskMem(size);

            int bestIndex = -1;
            double bestFps = -1.0;

            for (int i = 0; i < count; i++)
            {
                AMMediaType? mt = null;
                try
                {
                    if (streamConfig.GetStreamCaps(i, out mt, capsPtr) != 0 || mt is null)
                        continue;

                    if (mt.subType != MediaSubTypeMjpg || mt.formatType != DirectShowLib.FormatType.VideoInfo || mt.formatPtr == IntPtr.Zero)
                        continue;

                    var vih = Marshal.PtrToStructure<VideoInfoHeader>(mt.formatPtr);
                    if (vih is null || vih.BmiHeader is null)
                        continue;

                    if (vih.BmiHeader.Width != width || vih.BmiHeader.Height != height)
                        continue;

                    double fps = vih.AvgTimePerFrame > 0 ? 10_000_000.0 / vih.AvgTimePerFrame : 0.0;
                    if (fps > bestFps)
                    {
                        bestFps = fps;
                        bestIndex = i;
                    }
                }
                finally
                {
                    if (mt is not null)
                        DsUtils.FreeAMMediaType(mt);
                }
            }

            if (bestIndex < 0)
            {
                throw new InvalidOperationException(
                    $"No MJPEG mode found for {width}x{height} on selected camera.");
            }

            AMMediaType? chosenMediaType = null;
            try
            {
                Marshal.ThrowExceptionForHR(streamConfig.GetStreamCaps(bestIndex, out chosenMediaType, capsPtr));
                if (chosenMediaType is null)
                    throw new InvalidOperationException("Selected MJPEG media type was null.");

                Marshal.ThrowExceptionForHR(streamConfig.SetFormat(chosenMediaType));
            }
            finally
            {
                if (chosenMediaType is not null)
                    DsUtils.FreeAMMediaType(chosenMediaType);
            }
        }
        finally
        {
            if (capsPtr != IntPtr.Zero)
                Marshal.FreeCoTaskMem(capsPtr);

            if (streamConfigObj is not null && Marshal.IsComObject(streamConfigObj))
                Marshal.ReleaseComObject(streamConfigObj);
        }
    }

    private void QueryExposureCapabilitiesLocked()
    {
        if (_cameraControl is null)
            return;

        int hr = _cameraControl.GetRange(
            CameraControlProperty.Exposure,
            out int min,
            out int max,
            out _,
            out _,
            out _);

        if (hr >= 0 && min <= max)
        {
            _exposureMin = min;
            _exposureMax = max;
        }
    }

    private void ApplyManualExposureLocked(int exposureValue)
    {
        if (_cameraControl is null)
            return;

        int clamped = Math.Clamp(exposureValue, _exposureMin, _exposureMax);
        int hr = _cameraControl.Set(
            CameraControlProperty.Exposure,
            clamped,
            CameraControlFlags.Manual);

        Marshal.ThrowExceptionForHR(hr);
    }

    private void ReleaseGraphObjectsLocked()
    {
        _isStreaming = false;

        if (_mediaControl is not null)
        {
            try { _mediaControl.Stop(); } catch { /* Ignore during cleanup */ }
        }

        if (_sampleGrabber is not null)
        {
            try { _sampleGrabber.SetCallback(null, 1); } catch { /* Ignore during cleanup */ }
        }

        ReleaseCom(ref _mediaControl);
        ReleaseCom(ref _cameraControl);
        ReleaseCom(ref _nullRendererFilter);
        ReleaseCom(ref _sampleGrabber);
        ReleaseCom(ref _sampleGrabberFilter);
        ReleaseCom(ref _captureGraphBuilder);
        ReleaseCom(ref _filterGraph);
        ReleaseCom(ref _captureFilter);

        _callback = null;
    }

    private static void ReleaseCom<T>(ref T? comObj) where T : class
    {
        if (comObj is null)
            return;

        try
        {
            if (Marshal.IsComObject(comObj))
                Marshal.FinalReleaseComObject(comObj);
        }
        finally
        {
            comObj = null;
        }
    }

    private void EnsureInitializedLocked()
    {
        if (_filterGraph is null || _mediaControl is null || _sampleGrabber is null)
            throw new InvalidOperationException("DirectShow backend is not initialized. Call InitializeAsync(...) first.");
    }

    private void ThrowIfDisposed()
    {
        if (_isDisposed)
            throw new ObjectDisposedException(nameof(WindowsDirectShowCaptureBackend));
    }

    private sealed class SampleGrabberCallback : ISampleGrabberCB
    {
        private readonly ChannelWriter<PooledRawFrame> _rawFrameWriter;
        private readonly Func<bool> _isStreamingAccessor;

        public SampleGrabberCallback(
            ChannelWriter<PooledRawFrame> rawFrameWriter,
            Func<bool> isStreamingAccessor)
        {
            _rawFrameWriter = rawFrameWriter;
            _isStreamingAccessor = isStreamingAccessor;
        }

        public int SampleCB(double sampleTime, IMediaSample pSample) => 0;

        public int BufferCB(double sampleTime, IntPtr pBuffer, int bufferLen)
        {
            if (!_isStreamingAccessor() || pBuffer == IntPtr.Zero || bufferLen <= 0)
                return 0;

            PooledRawFrame? pooledFrame = null;
            try
            {
                pooledFrame = new PooledRawFrame(bufferLen, Stopwatch.GetTimestamp());
                Marshal.Copy(pBuffer, pooledFrame.Buffer, 0, bufferLen);
                pooledFrame.Length = bufferLen;

                if (!_rawFrameWriter.TryWrite(pooledFrame))
                {
                    pooledFrame.ReturnToPool();
                }

                pooledFrame = null;
            }
            catch
            {
                pooledFrame?.ReturnToPool();
            }

            return 0;
        }
    }
}