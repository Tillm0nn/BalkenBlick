using BalkenBlick.Models;
using BalkenBlick.Services.Settings;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameCaptureService
    {
        Task StartAsync(CaptureMode mode);
        Task StopAsync();
    }

    public enum CaptureMode
    {
        Preview,
        Record
    }

    public enum CaptureState
    {
        Uninitialized,
        Ready,
        Previewing,
        Recording
    }

    public class FrameCaptureService : IFrameCaptureService, IDisposable
    {
        private readonly IAppSettingsService _appSettingsService;
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly ICameraService _cameraService;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;
        private readonly ChannelWriter<FrameModel> _frameChannelWriterCaptureToDisplay;

        private CancellationTokenSource? _cts;
        private Task? _loopTask;
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

        private VideoCapture? _capture;
        private CaptureState _state = CaptureState.Uninitialized;
        private bool _disposed;

        private int CaptureNumber = 0;
        public FrameCaptureService(
            IAppSettingsService appSettingsService,
            IFrameModelPoolService frameModelPoolService,
            ICameraService cameraService,
            [FromKeyedServices("CaptureToMotion")]ChannelWriter<FrameModel> frameChannelWriter,
            [FromKeyedServices("CaptureToDisplay")]ChannelWriter<FrameModel> frameChannelWriterCaptureToDisplay)
        {
            _appSettingsService = appSettingsService;
            _frameModelPoolService = frameModelPoolService;
            _frameChannelWriter = frameChannelWriter;
            _frameChannelWriterCaptureToDisplay = frameChannelWriterCaptureToDisplay;
            _cameraService = cameraService;

            _cameraService.CameraChanged += OnCameraChanged;
        }

        private void OnCameraChanged(object? sender, EventArgs e)
        {
            _ = HandleCameraChangedAsync();
        }

        private async Task HandleCameraChangedAsync()
        {
            try
            {
                await _lifecycleGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (_disposed)
                    {
                        return;
                    }

                    // Während einer Aufnahme nicht unterbrechen oder neu initialisieren
                    if (_state == CaptureState.Recording)
                    {
                        Debug.WriteLine("CameraChanged während Aufnahme ignoriert.");
                        return;
                    }

                    var wasPreviewing = _state == CaptureState.Previewing;

                    if (wasPreviewing)
                    {
                        await StopLoopInternalAsync().ConfigureAwait(false);
                    }

                    DisposeCaptureInternal();
                    await InitializeCaptureInternalAsync().ConfigureAwait(false);

                    if (wasPreviewing)
                    {
                        StartLoopInternal(CaptureMode.Preview);
                    }
                }
                finally
                {
                    _lifecycleGate.Release();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Fehler bei CameraChanged: {ex}");
            }
        }

        public async Task StartAsync(CaptureMode mode)
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();

                if (_cts != null)
                {
                    return;
                }

                // Fallback, falls StartAsync ohne vorheriges InitializeAsync aufgerufen wird
                if (_capture == null)
                {
                    await InitializeCaptureInternalAsync().ConfigureAwait(false);
                }

                StartLoopInternal(mode);
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task StopAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();

                await StopLoopInternalAsync().ConfigureAwait(false);
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private async Task InitializeCaptureInternalAsync()
        {
            CameraDeviceModel deviceModel = _cameraService.ActiveCamera 
                ?? throw new Exception("Keine Kamera!");

            _capture = await Task.Run(() =>
            {
                Debug.WriteLine("VideoCapture wird initialisiert...");
                var api = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                    ? VideoCaptureAPIs.DSHOW
                    : OperatingSystem.IsMacOS()
                        ? VideoCaptureAPIs.AVFOUNDATION
                        : OperatingSystem.IsLinux()
                            ? VideoCaptureAPIs.V4L2
                            : VideoCaptureAPIs.ANY;

                var capture = new VideoCapture(deviceModel.Index, api);

                if (!capture.IsOpened())
                {
                    capture.Dispose();
                    throw new InvalidOperationException(
                        $"Kamera mit Index {deviceModel.Index} konnte nicht geöffnet werden.");
                }

                capture.Set(VideoCaptureProperties.FrameWidth, _appSettingsService.CurrentSettings.Width);
                capture.Set(VideoCaptureProperties.FrameHeight, _appSettingsService.CurrentSettings.Height);
                capture.Set(VideoCaptureProperties.Fps, _appSettingsService.CurrentSettings.Fps);
                capture.Set(
                    VideoCaptureProperties.FourCC,
                    VideoWriter.FourCC(
                        _appSettingsService.CurrentSettings.Codec[0],
                        _appSettingsService.CurrentSettings.Codec[1],
                        _appSettingsService.CurrentSettings.Codec[2],
                        _appSettingsService.CurrentSettings.Codec[3]));
                capture.Set(VideoCaptureProperties.Exposure, _appSettingsService.CurrentSettings.Exposure);

                double actualWidth = capture.Get(VideoCaptureProperties.FrameWidth);
                double actualHeight = capture.Get(VideoCaptureProperties.FrameHeight);
                double actualFps = capture.Get(VideoCaptureProperties.Fps);
                double actualAutoExposure = capture.Get(VideoCaptureProperties.AutoExposure);
                double actualExposure = capture.Get(VideoCaptureProperties.Exposure);
                double actualGain = capture.Get(VideoCaptureProperties.Gain);
                double actualBrightness = capture.Get(VideoCaptureProperties.Brightness);
                Debug.WriteLine($"API: {api} Tatsächliche Einstellungen: {actualWidth}x{actualHeight} @ {actualFps} FPS, Auto{actualAutoExposure} Ex: {actualExposure} Gain: {actualGain} Brightness {actualBrightness}");

                return capture;
            }).ConfigureAwait(false);

            _state = CaptureState.Ready;
        }

        private void StartLoopInternal(CaptureMode mode)
        {
            var capture = _capture
                ?? throw new InvalidOperationException("VideoCapture ist nicht initialisiert.");

            var cts = new CancellationTokenSource();
            _cts = cts;
            _state = mode == CaptureMode.Record ? CaptureState.Recording : CaptureState.Previewing;
            _loopTask = Task.Run(() => CaptureLoopAsync(capture, mode, cts.Token), cts.Token);
        }

        private async Task StopLoopInternalAsync()
        {
            var cts = _cts;
            var loopTask = _loopTask;

            if (cts == null)
            {
                if (_capture != null)
                {
                    _state = CaptureState.Ready;
                }
                return;
            }

            _cts = null;
            _loopTask = null;

            cts.Cancel();

            try
            {
                if (loopTask != null)
                {
                    try
                    {
                        await loopTask.ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        // Reguläres Beenden bei Abbruch
                    }
                }
            }
            finally
            {
                cts.Dispose();
                _state = _capture != null ? CaptureState.Ready : CaptureState.Uninitialized;
            }
        }

        private void DisposeCaptureInternal()
        {
            _capture?.Dispose();
            _capture = null;
            if (_cts == null)
            {
                _state = CaptureState.Uninitialized;
            }
        }

        private async Task CaptureLoopAsync(VideoCapture capture, CaptureMode mode, CancellationToken token)
        {
            Debug.WriteLine($"Video Capture gestartet Modus: {mode}");

#if DEBUG
            var rateWindowStart = Environment.TickCount64;
            var framesInRateWindow = 0;
            var readCallsInRateWindow = 0;
            var readTimeMsInRateWindow = 0.0;
            var writeWaitMsInRateWindow = 0.0;
#endif

            while (!token.IsCancellationRequested)
            {
                FrameModel frameModel = _frameModelPoolService.RentFrameModel();

#if DEBUG
                var readStart = Stopwatch.GetTimestamp();
#endif
                var readSucceeded = capture.Read(frameModel.Mat);
#if DEBUG
                if (!readSucceeded)
                {
                    Debug.WriteLine(
                        $"[FRAME-READ-FAIL] nextCapture={CaptureNumber + 1} matEmpty={frameModel.Mat.Empty()}");
                }
#endif
#if DEBUG
                readCallsInRateWindow++;
                readTimeMsInRateWindow +=
                    (Stopwatch.GetTimestamp() - readStart) * 1000.0 / Stopwatch.Frequency;
#endif

                if (frameModel.Mat.Empty())
                {
                    _frameModelPoolService.ReturnFrameModel(frameModel);
                    continue;
                }

                CaptureNumber++;
                frameModel.CaptureNumber = CaptureNumber;

#if DEBUG
                framesInRateWindow++;
                var writeStart = Stopwatch.GetTimestamp();
#endif

                if (mode == CaptureMode.Record)
                {
                    await _frameChannelWriter.WriteAsync(frameModel, token).ConfigureAwait(false);
                }
                else if (mode == CaptureMode.Preview)
                {
                    await _frameChannelWriterCaptureToDisplay.WriteAsync(frameModel, token).ConfigureAwait(false);
                }
                else throw new Exception("Capture Loop Modus nicht korrekt.");

#if DEBUG
                writeWaitMsInRateWindow +=
                    (Stopwatch.GetTimestamp() - writeStart) * 1000.0 / Stopwatch.Frequency;

                var rateNow = Environment.TickCount64;
                var elapsedMs = rateNow - rateWindowStart;
                if (elapsedMs >= 1000)
                {
                    Debug.WriteLine(
                        $"[RATE][CAPTURE] fps={framesInRateWindow * 1000.0 / elapsedMs:F1} " +
                        $"total={CaptureNumber} " +
                        $"avgReadMs={readTimeMsInRateWindow / readCallsInRateWindow:F2} " +
                        $"avgChannelWriteMs={writeWaitMsInRateWindow / framesInRateWindow:F2}");

                    framesInRateWindow = 0;
                    readCallsInRateWindow = 0;
                    readTimeMsInRateWindow = 0.0;
                    writeWaitMsInRateWindow = 0.0;
                    rateWindowStart = rateNow;
                }
#endif
            }
        }
        
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _cameraService.CameraChanged -= OnCameraChanged;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            _capture?.Dispose();
            _capture = null;
            _lifecycleGate.Dispose();
            _state = CaptureState.Uninitialized;
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }
    }
}
