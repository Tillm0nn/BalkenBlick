using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using DirectShowLib;
using System.Runtime.InteropServices;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameCaptureService
    {
        Task StartAsync();
        Task StopAsync();
    }

    public class FrameCaptureService : IFrameCaptureService
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;

        private CancellationTokenSource? _cts;
        private Task? _loopTask;
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);

        private bool _disposed;
        private VideoCapture? _capture; 
        private CameraDeviceModel _cameraDeviceModel; // Später über Konstruktor oder Service injection initialisieren
        private int CaptureNumber = 0;
        public FrameCaptureService(IFrameModelPoolService frameModelPoolService, [FromKeyedServices("CaptureToMotion")]ChannelWriter<FrameModel> frameChannelWriter)
        {
            _frameModelPoolService = frameModelPoolService;
            _frameChannelWriter = frameChannelWriter;

            _cameraDeviceModel = new CameraDeviceModel
            {
                Index = 0,
                Width = 640,
                Height = 480,
                Fps = 120.0,
                Codec = "MJPG"  
            };
        }

        public async Task StartAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                if (_cts != null)
                {
                    return;
                }

                var cts = new CancellationTokenSource();
                _cts = cts;
                _loopTask = Task.Run(() => CaptureLoopAsync(cts.Token), cts.Token);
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
                var cts = _cts;
                var loopTask = _loopTask;
                if (cts == null)
                {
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
                    _capture?.Dispose();
                    _capture = null;
                    cts.Dispose();
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }

        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        public async Task CaptureLoopAsync(CancellationToken token)
        {
            Debug.WriteLine("VideoCapture wird gestartet...");
            DsDevice[] systemCameras = DsDevice.GetDevicesOfCat(FilterCategory.VideoInputDevice);

            for (int i = 0; i < systemCameras.Length; i++)
            {
                Debug.WriteLine($"Index: {i}");
                Debug.WriteLine($"Name: {systemCameras[i].Name}");
                Debug.WriteLine($"DevicePath: {systemCameras[i].DevicePath}"); // Enthält VID & PID
                Debug.WriteLine("-----------------------------------");
            }

            var api = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? VideoCaptureAPIs.DSHOW : VideoCaptureAPIs.ANY;
            _capture = new VideoCapture(_cameraDeviceModel.Index, api);
            if (!_capture.IsOpened())
            {
                throw new InvalidOperationException($"Kamera mit Index {_cameraDeviceModel.Index} konnte nicht geöffnet werden.");
            }

            _capture.Set(VideoCaptureProperties.FrameWidth, _cameraDeviceModel.Width);
            _capture.Set(VideoCaptureProperties.FrameHeight, _cameraDeviceModel.Height);
            _capture.Set(VideoCaptureProperties.Fps, _cameraDeviceModel.Fps);
            _capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC(_cameraDeviceModel.Codec[0], _cameraDeviceModel.Codec[1], _cameraDeviceModel.Codec[2], _cameraDeviceModel.Codec[3]));

            double actualWidth = _capture.Get(VideoCaptureProperties.FrameWidth);
            double actualHeight = _capture.Get(VideoCaptureProperties.FrameHeight);
            double actualFps = _capture.Get(VideoCaptureProperties.Fps);
            Debug.WriteLine($"Tatsächliche Einstellungen: {actualWidth}x{actualHeight} @ {actualFps} FPS");

            Debug.WriteLine($"Video Capture gestartet");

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
                var readSucceeded = _capture.Read(frameModel.Mat);
#if DEBUG
                if (!readSucceeded)
                {
                    Debug.WriteLine(
                        $"[FRAME-READ-FAIL] nextCapture={CaptureNumber + 1} matEmpty={frameModel.Mat.Empty()}");
                }
#else
                _capture.Read(frameModel.Mat);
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
                await _frameChannelWriter.WriteAsync(frameModel);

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
        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }
    }
    public sealed class DecoyFrameCaptureService : IFrameCaptureService, IDisposable
    {
        private const int FrameWidth = 640;
        private const int FrameHeight = 480;

        // Phasen-Konfiguration (in Sekunden)
        private const double MinPauseSeconds = 3.0;
        private const double MaxPauseSeconds = 10.0;
        private const double MinMotionSeconds = 2.0;
        private const double MaxMotionSeconds = 5.0;

        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;
        private readonly double _fps;
        private readonly Random _random = new();

        private CancellationTokenSource? _cts;
        private Task? _loopTask;
        private int _captureNumber;
        private bool _disposed;

        // Zustand für abwechselnde Ruhe- und Bewegungsphasen
        private bool _isMotionPhase;
        private int _remainingPhaseFrames;
        private double _objectX = FrameWidth * 0.2;
        private double _objectY = FrameHeight * 0.5;
        private double _velX = 4.0;
        private double _velY = 2.0;

        public DecoyFrameCaptureService(
            IFrameModelPoolService frameModelPoolService,
            [FromKeyedServices("CaptureToMotion")] ChannelWriter<FrameModel> frameChannelWriter,
            double fps = 60.0)
        {
            _frameModelPoolService = frameModelPoolService;
            _frameChannelWriter = frameChannelWriter;
            _fps = fps > 0 ? fps : 60.0;

            StartNewPhase(motionPhase: false);
        }

        public Task StartAsync()
        {
            ThrowIfDisposed();
            if (_cts != null)
            {
                return Task.CompletedTask;
            }

            _cts = new CancellationTokenSource();
            _loopTask = Task.Run(() => CaptureLoopAsync(_cts.Token), _cts.Token);
            return Task.CompletedTask;
        }

        public async Task StopAsync()
        {
            if (_cts == null)
            {
                return;
            }

            var cts = _cts;
            var loopTask = _loopTask;

            _cts = null;
            _loopTask = null;

            cts.Cancel();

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

            cts.Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        private async Task CaptureLoopAsync(CancellationToken cancellationToken)
        {
            var frameInterval = TimeSpan.FromSeconds(1.0 / _fps);
            var nextTick = DateTime.UtcNow;

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    nextTick += frameInterval;
                    var delay = nextTick - DateTime.UtcNow;
                    if (delay > TimeSpan.Zero)
                    {
                        await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        // Falls die Verarbeitung hinterherhinkt, Takt neu synchronisieren
                        nextTick = DateTime.UtcNow;
                    }

                    FrameModel? frameModel = null;

                    try
                    {
                        frameModel = _frameModelPoolService.RentFrameModel();

                        if (frameModel.Mat.IsDisposed)
                        {
                            _frameModelPoolService.ReturnFrameModel(frameModel);
                            frameModel = null;
                            continue;
                        }

                        if (frameModel.Mat.Empty() ||
                            frameModel.Mat.Width != FrameWidth ||
                            frameModel.Mat.Height != FrameHeight ||
                            frameModel.Mat.Type() != MatType.CV_8UC3)
                        {
                            frameModel.Mat.Create(FrameHeight, FrameWidth, MatType.CV_8UC3);
                        }

                        _captureNumber++;
                        frameModel.CaptureNumber = _captureNumber;

                        RenderDecoyFrame(frameModel.Mat, _captureNumber);

                        if (frameModel.Mat.Empty())
                        {
                            _frameModelPoolService.ReturnFrameModel(frameModel);
                            frameModel = null;
                            continue;
                        }

                        await _frameChannelWriter.WriteAsync(frameModel, cancellationToken).ConfigureAwait(false);
                        frameModel = null; // Eigentum geht an Channel / nachfolgende Pipeline über
                    }
                    catch
                    {
                        if (frameModel != null)
                        {
                            _frameModelPoolService.ReturnFrameModel(frameModel);
                        }

                        throw;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Sauberes Beenden beim Stoppen
            }
        }

        private void RenderDecoyFrame(Mat mat, int frameNumber)
        {
            UpdatePhaseState();

            // Ruhiger Hintergrund mit leichtem, konstantem Sensorrauschen
            mat.SetTo(new Scalar(22, 22, 22));
            AddSubtleNoise(mat);

            if (_isMotionPhase)
            {
                UpdateMovingObject();

                int x = Math.Clamp((int)_objectX, 0, FrameWidth - 70);
                int y = Math.Clamp((int)_objectY, 0, FrameHeight - 90);

                // Bewegtes Objekt (z. B. Sportler-/Ziel-Block)
                Cv2.Rectangle(
                    mat,
                    new Rect(x, y, 70, 90),
                    new Scalar(0, 210, 255),
                    thickness: -1);

                Cv2.Rectangle(
                    mat,
                    new Rect(x, y, 70, 90),
                    new Scalar(255, 255, 255),
                    thickness: 2);
            }
            else
            {
                // Statisches Objekt in der Ruhephase (MOG2 sollte dies nach Lernphase ignorieren)
                Cv2.Rectangle(
                    mat,
                    new Rect(100, 320, 60, 40),
                    new Scalar(60, 60, 60),
                    thickness: -1);
            }

            string statusText = _isMotionPhase
                ? $"F:{frameNumber} | MOTION ({_remainingPhaseFrames})"
                : $"F:{frameNumber} | IDLE ({_remainingPhaseFrames})";

            Cv2.PutText(
                mat,
                statusText,
                new Point(16, 32),
                HersheyFonts.HersheySimplex,
                0.8,
                _isMotionPhase ? new Scalar(0, 255, 120) : new Scalar(180, 180, 180),
                2);
        }

        private void UpdatePhaseState()
        {
            if (_remainingPhaseFrames <= 0)
            {
                // Nach einer Ruhephase folgt eine Bewegungsphase und umgekehrt
                StartNewPhase(motionPhase: !_isMotionPhase);
            }

            _remainingPhaseFrames--;
        }

        private void StartNewPhase(bool motionPhase)
        {
            _isMotionPhase = motionPhase;

            double minSeconds = motionPhase ? MinMotionSeconds : MinPauseSeconds;
            double maxSeconds = motionPhase ? MaxMotionSeconds : MaxPauseSeconds;
            double durationSeconds = minSeconds + (_random.NextDouble() * (maxSeconds - minSeconds));

            _remainingPhaseFrames = Math.Max(1, (int)Math.Round(durationSeconds * _fps));

            if (motionPhase)
            {
                // Zufällige Startposition und zufällige Richtung/Geschwindigkeit für die Bewegungsphase
                _objectX = _random.Next(40, FrameWidth - 110);
                _objectY = _random.Next(60, FrameHeight - 150);

                double angle = _random.NextDouble() * Math.PI * 2.0;
                double speed = 3.5 + (_random.NextDouble() * 7.5); // Pixel pro Frame

                _velX = Math.Cos(angle) * speed;
                _velY = Math.Sin(angle) * speed;
            }
        }

        private void UpdateMovingObject()
        {
            // Leichte zufällige Richtungsänderung pro Frame für natürlichere Bewegung
            _velX += (_random.NextDouble() - 0.5) * 1.4;
            _velY += (_random.NextDouble() - 0.5) * 1.4;

            // Geschwindigkeit begrenzen
            double maxSpeed = 12.0;
            double speed = Math.Sqrt((_velX * _velX) + (_velY * _velY));
            if (speed > maxSpeed && speed > 0)
            {
                _velX = (_velX / speed) * maxSpeed;
                _velY = (_velY / speed) * maxSpeed;
            }

            _objectX += _velX;
            _objectY += _velY;

            // An den Bildrändern abprallen
            if (_objectX < 10)
            {
                _objectX = 10;
                _velX = Math.Abs(_velX);
            }
            else if (_objectX > FrameWidth - 80)
            {
                _objectX = FrameWidth - 80;
                _velX = -Math.Abs(_velX);
            }

            if (_objectY < 50)
            {
                _objectY = 50;
                _velY = Math.Abs(_velY);
            }
            else if (_objectY > FrameHeight - 100)
            {
                _objectY = FrameHeight - 100;
                _velY = -Math.Abs(_velY);
            }
        }

        private void AddSubtleNoise(Mat mat)
        {
            // Kleine zufällige Punkte/Akzente für realistischere Bilddaten
            for (int i = 0; i < 25; i++)
            {
                int nx = _random.Next(0, FrameWidth);
                int ny = _random.Next(0, FrameHeight);
                mat.Set(ny, nx, new Vec3b(28, 28, 28));
            }
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }
    }
}
