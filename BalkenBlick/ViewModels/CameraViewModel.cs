using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BalkenBlick.Hepers;
using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class CameraViewModel : ObservableObject
    {
        private readonly IFramePipelineSerivce _framePipelineService;
        private readonly IDisplayService _displayService;
        private readonly ICameraService _cameraService;

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;
        private bool _ignoreRecordingChange;
        private CancellationTokenSource? _loadFrameCts;
        private long _nextTimelineRequestId;
        private long _activeTimelineRequestId;
        private int? _activeTimelineFrame;
        private bool _disposed;

        [ObservableProperty]
        private WriteableBitmap? _UiBitmap = EmbeddedImageHelper.LoadEmbeddedAsWriteableBitmap(
            "avares://BalkenBlick/Assets/BalkenBlickAmWeitsprungbrettAI.png");
        [ObservableProperty]
        private bool _isRecording;
        [ObservableProperty]
        private bool _isRecordingTransitioning;
        [ObservableProperty]
        private string _recordingButtonText = "Aufnahme starten";
        [ObservableProperty]
        private bool _isFollowTail;

        [ObservableProperty]
        private bool _isActiveCamera = false;
        [ObservableProperty]
        private string? _activeCameraDisplay = "Keine Kamera ausgewählt";

        // --- Timeline / Slider Propertys ---
        [ObservableProperty]
        private double _timelineMaximum;
        [ObservableProperty]
        private double _currentTimelinePosition;

        public CameraViewModel(
            IFramePipelineSerivce framePipelineService,
            IDisplayService displayService,
            ICameraService cameraService)
        {
            _framePipelineService = framePipelineService;
            _displayService = displayService;
            _cameraService = cameraService;

            _displayService.UiUpdateEvent += _displayService_UiUpdateEvent;
            _cameraService.CameraChanged += _cameraService_CameraChanged;
        }

        private void _cameraService_CameraChanged(object? sender, EventArgs e)
        {
            if (_cameraService.ActiveCamera is null)
            {
                IsActiveCamera = false;
            }
            else
            {
                IsActiveCamera = true;
            }
            ActiveCameraDisplay = _cameraService.ActiveCamera is { } cam
                ? $"[{cam.Index}] {cam.Name}"
                : "Keine Kamera ausgewählt";
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            if (!_ignoreRecordingChange)
            {
                _ = SetRecordingAsync(value);
            }
        }

        private async Task SetRecordingAsync(bool shouldRecord)
        {
            IsRecordingTransitioning = true;
            RecordingButtonText = shouldRecord ? "Aufnahme startet…" : "Aufnahme stoppt…";

            try
            {
                if (shouldRecord)
                {
                    await _framePipelineService.StartAsync();
                    RecordingButtonText = "Aufnahme stoppen";
                }
                else
                {
                    await _framePipelineService.StopAsync();
                    RecordingButtonText = "Aufnahme starten";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[RECORDING-ERROR] {ex}");

                _ignoreRecordingChange = true;
                try
                {
                    IsRecording = !shouldRecord;
                }
                finally
                {
                    _ignoreRecordingChange = false;
                }

                RecordingButtonText = "Aufnahmefehler";
            }
            finally
            {
                IsRecordingTransitioning = false;
            }
        }

        partial void OnIsFollowTailChanged(bool value)
        {
            _displayService.IsLive = value;
        }

        private void _displayService_UiUpdateEvent(object? sender, UiUpdateModel e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed)
                {
                    e.UiBitmap?.Dispose();
                    return;
                }

                _isProgrammaticChange = true;
                TimelineMaximum = (double?)e.FrameNumber ?? 0;
                _isProgrammaticChange = false;

                if (!IsFollowTail)
                {
                    e.UiBitmap?.Dispose();
                    return;
                }

                var oldBitmap = UiBitmap;
                UiBitmap = e.UiBitmap;
                oldBitmap?.Dispose();
            });
        }

        partial void OnCurrentTimelinePositionChanged(double value)
        {
            // Wenn die Änderung vom Code (Live-Modus) kam, NICHT von der Festplatte laden!
            if (_isProgrammaticChange) return;

            var frameIndex = (int)value;
            var requestId = ++_nextTimelineRequestId;
            Debug.WriteLine(
                $"[TIMELINE-REQUEST] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex}");

            // Sobald der User manuell scrollt/scrubbt, Follow Tail automatisch ausschalten,
            // damit die Ansicht in der Vergangenheit stehen bleibt und nicht zum Live-Bild springt.
            IsFollowTail = false;

            // Laufenden Ladevorgang vom vorherigen Slider-Schritt sofort abbrechen
            if (_loadFrameCts is not null)
            {
                Debug.WriteLine(
                    $"[TIMELINE-CANCEL] {DateTime.Now:HH:mm:ss.fff} id={_activeTimelineRequestId} frame={_activeTimelineFrame} replacedBy={requestId}");
                _loadFrameCts.Cancel();
                _loadFrameCts.Dispose();
            }

            _loadFrameCts = new CancellationTokenSource();
            _activeTimelineRequestId = requestId;
            _activeTimelineFrame = frameIndex;

            // Ansonsten hat der User den Slider manuell bewegt ->  Hole Frame vom Display Service
            _ = LoadFrameAsync(requestId, frameIndex, _loadFrameCts.Token);
        }
        private async Task LoadFrameAsync(long requestId, int frameIndex, CancellationToken token)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var newBitmap = await _displayService.GetFrameForIndexAsync(frameIndex, token);
                Debug.WriteLine(
                    $"[TIMELINE-LOADED] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1} bitmap={(newBitmap is null ? "null" : "ok")}");

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_disposed || token.IsCancellationRequested)
                    {
                        Debug.WriteLine(
                            $"[TIMELINE-DISCARDED] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1} disposed={_disposed} canceled={token.IsCancellationRequested}");
                        newBitmap?.Dispose();
                        return;
                    }

                    // Erst das neue Bild an die UI übergeben, dann das alte freigeben.
                    var oldBitmap = UiBitmap;
                    UiBitmap = newBitmap;
                    oldBitmap?.Dispose();
                    Debug.WriteLine(
                        $"[TIMELINE-SHOWN] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1}");
                });
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine(
                    $"[TIMELINE-CANCELED] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1}");
                // Gewolltes Abbrechen beim schnellen Ziehen des Sliders -> ignorieren
            }
        }
        /// <summary>
        /// Bewegt den Timeline-Index um n Frames vor oder zurück (für das Mausrad).
        /// </summary>
        public void StepFrames(int delta)
        {
            double newPosition = Math.Clamp(CurrentTimelinePosition + delta, 0, TimelineMaximum);
            CurrentTimelinePosition = newPosition;
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _displayService.UiUpdateEvent -= _displayService_UiUpdateEvent;
            _loadFrameCts?.Cancel();
            _loadFrameCts?.Dispose();
            _loadFrameCts = null;

            void ClearBitmap()
            {
                var oldBitmap = UiBitmap;
                UiBitmap = null;
                oldBitmap?.Dispose();
            }

            if (Dispatcher.UIThread.CheckAccess())
                ClearBitmap();
            else
                Dispatcher.UIThread.Post(ClearBitmap);
        }
    }
}
