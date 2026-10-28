using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenCvSharp;
using BalkenBlick.Models;
using System.Diagnostics;
using BalkenBlick.Services.Settings;
using BalkenBlick.Services.Camera.Interfaces;
using BalkenBlick.Camera.Interfaces;

namespace BalkenBlick.Services.Camera
{
    public class CameraPipelineService : ICameraPipelineService
    {
        private readonly IAppSettingsService _appSettingsService;
        private readonly CameraDeviceInfo _cameraDetails;
        private readonly IEventSettingsService _eventSettingsService;
        private readonly IFrameCapture _frameCapture;
        private readonly IMotionDetection _motionDetection;
        private readonly IFrameProvider _frameProvider;
        private readonly IMkvWriterService _mkvWriterService;

        private int _frameCounter = 0; // Fortlaufende Nummer für Frames

        // Zustandsvariablen für Pre-/Post-Roll und Duplikatsvermeidung
        private int _postRollCounter = 0;
        private readonly HashSet<int> _enqueuedFrameNumbers = new();

        private CancellationTokenSource? _cts;
        private Task? _pipelineTask;
        private bool _disposed;

        // Event, falls das ViewModel direkt auf erkannte Bewegungen reagieren möchte
        public event EventHandler<MotionFrameItem>? MotionDetected;

        public bool IsRunning => _pipelineTask != null && !_pipelineTask.IsCompleted;

        // Öffentlicher Zugriff auf den FrameProvider und den MkvWriterService
        public IFrameProvider FrameProvider => _frameProvider;
        public IMkvWriterService MkvWriterService => _mkvWriterService;

        // Index-Tabelle (GlobalFrameNumber -> MKV-Frame-Index)
        private readonly Dictionary<long, long> _frameIndexMap = new();
        private long _mkvFrameIndex = 0;

        /// <summary>
        /// Methode zum Abfragen der IndexMap für öffentlichen Zugriff
        /// </summary>
        public IReadOnlyDictionary<long, long> FrameIndexMap
        {
            get
            {
                lock (_frameIndexMap)
                {
                    return new Dictionary<long, long>(_frameIndexMap);
                }
            }
        }

        public CameraPipelineService(CameraDeviceInfo cameraDetails, EventSettingsModel eventSettings, IAppSettingsService appSettingsService, IEventSettingsService eventSettingsService)
        {
            _appSettingsService = appSettingsService ?? throw new ArgumentNullException(nameof(appSettingsService));
            _cameraDetails = cameraDetails ?? throw new ArgumentNullException(nameof(cameraDetails));
            _eventSettingsService = eventSettingsService ?? throw new ArgumentNullException(nameof(eventSettingsService));

            // Sub-Services initialisieren
            _frameCapture = new FrameCapture(_cameraDetails);
            _motionDetection = new MotionDetection(_appSettingsService);
            _frameProvider = new FrameProvider(maxBufferSize: 100);

            var eventModel = _eventSettingsService.CurrentEvent ?? new EventSettingsModel();
            _mkvWriterService = new MkvWriterService(eventModel);
        }

        /// <summary>
        /// Startet die gesamte Kamera-, Verarbeitungs- und Schreibpipeline.
        /// </summary>
        public void Start()
        {
            if (IsRunning) return;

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
            if (!IsRunning) return;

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

                    // 1. In den RAM-Puffer (FrameProvider) für die UI einspeisen[cite: 1]
                    _frameProvider.AddFrame(currentFrame, hasMotion, currentFrameNumber);

                    // Konfiguration für Pre- und Post-Roll auslesen (als Frame-Anzahl)
                    int preRollFrames = _appSettingsService?.CurrentSettings?.PreRollFrames ?? 0;
                    int postRollFrames = _appSettingsService?.CurrentSettings?.PostRollFrames ?? 0;

                    bool shouldRecord = false;

                    // 2. Pre-Roll & Bewegungs-Logik
                    if (hasMotion)
                    {
                        shouldRecord = true;
                        _postRollCounter = postRollFrames; // Post-Roll-Zähler bei neuer Bewegung auffrischen

                        // Pre-Roll: Hole die letzten X gepufferten Frames aus dem FrameProvider[cite: 1]
                        var bufferedItems = _frameProvider.GetBufferedItems();
                        int startIndex = Math.Max(0, bufferedItems.Count - 1 - preRollFrames);

                        for (int i = startIndex; i < bufferedItems.Count; i++)
                        {
                            var bufferedItem = bufferedItems[i];
                            // Duplikate im Writer verhindern
                            if (!_enqueuedFrameNumbers.Contains(bufferedItem.FrameNumber))
                            {
                                _mkvWriterService.EnqueueFrame(bufferedItem.Frame);
                                _enqueuedFrameNumbers.Add(bufferedItem.FrameNumber);
                            }
                        }
                    }
                    else if (_postRollCounter > 0)
                    {
                        // Post-Roll-Phase aktiv nach einer Bewegung
                        shouldRecord = true;
                        _postRollCounter--;
                    }

                    // 3. Aktuelles Frame an den Writer übergeben, wenn es Teil der Aufnahme ist
                    if (shouldRecord)
                    {
                        if (!_enqueuedFrameNumbers.Contains(currentFrameNumber))
                        {
                            _mkvWriterService.EnqueueFrame(currentFrame);
                            _enqueuedFrameNumbers.Add(currentFrameNumber);

                            lock (_frameIndexMap)
                            {
                                _frameIndexMap[currentFrameNumber] = _mkvFrameIndex++;
                            }
                        }
                    }

                    // HashSet bereinigen, damit es nicht unendlich wächst
                    if (_enqueuedFrameNumbers.Count > 2000)
                    {
                        _enqueuedFrameNumbers.Clear();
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

                    // Lokales currentFrame freigeben, da FrameProvider und MkvWriterService eigene Klone anlegen[cite: 1]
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