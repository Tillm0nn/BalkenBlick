using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using BalkenBlick.Models;
using System.Diagnostics;

namespace BalkenBlick.Services
{
    public class CameraPipelineService : IDisposable
    {
        private readonly IAppSettingsService _appSettingsService;
        private readonly CameraDeviceInfo _cameraDetails;
        private readonly EventSettingsModel _eventSettings;
        private readonly FrameCapture _frameCapture;
        private readonly MotionDetection _motionDetection;
        private readonly FrameProvider _frameProvider;
        private readonly MkvWriterService _mkvWriterService;

        private int _frameCounter = 0; // Fortlaufende Nummer für Frames

        private CancellationTokenSource? _cts;
        private Task? _pipelineTask;
        private bool _disposed;

        // Event, falls das ViewModel direkt auf erkannte Bewegungen reagieren möchte
        public event EventHandler<MotionFrameItem>? MotionDetected;

        public bool IsRunning => _pipelineTask != null && !_pipelineTask.IsCompleted;

        // Öffentlicher Zugriff auf den FrameProvider und den MkvWriterService
        public FrameProvider FrameProvider => _frameProvider;
        public MkvWriterService MkvWriterService => _mkvWriterService;

        public CameraPipelineService(CameraDeviceInfo cameraDetails, EventSettingsModel eventSettings, IAppSettingsService appSettingsService)
        {
            _appSettingsService = appSettingsService;

            _cameraDetails = cameraDetails ?? throw new ArgumentNullException(nameof(cameraDetails));
            _eventSettings = eventSettings ?? throw new ArgumentNullException(nameof(eventSettings));

            // Sub-Services initialisieren
            _frameCapture = new FrameCapture(_cameraDetails);
            _motionDetection = new MotionDetection(history: 500, varThreshold: 16, motionPixelThreshold: 500.0);
            _frameProvider = new FrameProvider(maxBufferSize: 100);

            // GEÄNDERT: MkvWriterService benötigt keinen FrameProvider mehr im Konstruktor
            _mkvWriterService = new MkvWriterService(_eventSettings);
        }

        /// <summary>
        /// Startet die gesamte Kamera-, Verarbeitungs- und Schreibpipeline.
        /// </summary>
        public void Start()
        {
            if (IsRunning)
            {
                return;
            }

            // 1. FrameCapture im Hintergrund starten
            _frameCapture.Start();

            // 2. MkvWriterService starten, der die übergebenen Frames in die .mkv schreibt
            _mkvWriterService.Start();

            // 3. Pipeline-Task starten, der die Frames verarbeitet
            _cts = new CancellationTokenSource();
            _pipelineTask = Task.Run(() => RunPipelineAsync(_cts.Token), _cts.Token);
        }

        /// <summary>
        /// Stoppt die Pipeline und alle zugehörigen Services.
        /// </summary>
        public async Task StopAsync()
        {
            if (!IsRunning)
            {
                return;
            }

            _cts?.Cancel();

            try
            {
                if (_pipelineTask != null)
                {
                    await _pipelineTask;
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
                _pipelineTask = null;

                // MkvWriterService stoppen
                await _mkvWriterService.StopAsync();

                // FrameCapture stoppen
                await _frameCapture.StopAsync();
            }
        }

        private async Task RunPipelineAsync(CancellationToken cancellationToken)
        {
            // Kurze Wartezeit, bis der Capture-Stream stabil läuft
            await Task.Delay(200, cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    // Hole die aktuellen Frames aus dem Capture-Service
                    var frames = _frameCapture.GetBufferedFrames();

                    if (frames.Count == 0)
                    {
                        await Task.Delay(10, cancellationToken);
                        continue;
                    }

                    // Wir nehmen das neueste Frame
                    var currentFrame = frames[^1];

                    // Alle älteren Frames sofort disposen, um Leaks zu vermeiden
                    for (int i = 0; i < frames.Count - 1; i++)
                    {
                        frames[i].Dispose();
                    }

                    if (currentFrame.Empty())
                    {
                        currentFrame.Dispose();
                        continue;
                    }

                    // Bewegungserkennung ausführen[cite: 4]
                    bool hasMotion = _motionDetection.Detect(currentFrame, out var mask);

                    // Fortlaufende Nummer für dieses Frame generieren
                    Int32 currentFrameNumber = Interlocked.Increment(ref _frameCounter);

                    // 1. In den 100er-RAM-Puffer (FrameProvider) für die UI einspeisen[cite: 1]
                    _frameProvider.AddFrame(currentFrame, hasMotion, currentFrameNumber);

                    // 2. NEU/GEÄNDERT: Filter-Logik – Übergebe das Frame nur an den Writer, wenn hasMotion == true ist
                    if (hasMotion)
                    {
                        _mkvWriterService.EnqueueFrame(currentFrame);
                    }

                    // Optional: Event feuern, wenn Bewegung erkannt wurde
                    if (hasMotion)
                    {
                        var latestItem = _frameProvider.GetBufferedItems();
                        if (latestItem.Count > 0)
                        {
                            MotionDetected?.Invoke(this, latestItem[^1]);
                        }
                    }

                    // Temporäre Bewegungsmaske freigeben
                    mask.Dispose();

                    // Das Original-`currentFrame` wird nach der Nutzung nicht mehr direkt disposed, 
                    // da `_frameProvider.AddFrame` bereits ein internes `.Clone()` für den Puffer macht[cite: 1] 
                    // und `_mkvWriterService.EnqueueFrame` ebenfalls ein `.Clone()` durchführt.
                    // WICHTIG: Das lokale `currentFrame` muss hier am Ende des Loops freigegeben werden,
                    // da AddFrame und EnqueueFrame jeweils eigene Klone anlegen!
                    currentFrame.Dispose();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[CameraPipelineService] Fehler in der Pipeline: {ex.Message}");
                    await Task.Delay(50, cancellationToken);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            StopAsync().GetAwaiter().GetResult();

            _mkvWriterService.Dispose();
            _frameCapture.Dispose();
            _motionDetection.Dispose();
            _frameProvider.Dispose();

            _disposed = true;
        }
    }
}