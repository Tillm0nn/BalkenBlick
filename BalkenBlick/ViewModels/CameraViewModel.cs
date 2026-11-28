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
using System.Reflection.Metadata.Ecma335;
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
        private readonly IEventService _eventService;
        private readonly IFrameCaptureService _frameCaptureService;
        private readonly IAthleteService _athleteService;

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;
        private bool _ignoreRecordingChange;
        private bool _ignorePreviewChange;
        private CancellationTokenSource? _loadFrameCts;
        private long _nextTimelineRequestId;
        private long _activeTimelineRequestId;
        private int? _activeTimelineFrame;
        private bool _disposed;

        [ObservableProperty]
        private WriteableBitmap? _UiBitmap = EmbeddedImageHelper.LoadEmbeddedAsWriteableBitmap(
            "avares://BalkenBlick/Assets/BalkenBlickAmWeitsprungbrettAI.png");
        [ObservableProperty]
        private bool _isPreview;
        [ObservableProperty]
        private bool _isPreviewTransitioning;
        [ObservableProperty]
        private string _previewButtonText = "Preview starten";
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
        [ObservableProperty]
        private int? _currentFrameNumber;
        [ObservableProperty]
        private DateTime? _currentFrameTimestamp;

        public CameraViewModel(
            IFramePipelineSerivce framePipelineService,
            IDisplayService displayService,
            ICameraService cameraService,
            IEventService eventService,
            IFrameCaptureService frameCaptureService,
            IAthleteService athleteService)
        {
            _framePipelineService = framePipelineService;
            _displayService = displayService;
            _cameraService = cameraService;
            _eventService = eventService;
            _frameCaptureService = frameCaptureService;
            _athleteService = athleteService;

            _displayService.UiUpdateEvent += _displayService_UiUpdateEvent;
            _cameraService.CameraChanged += _cameraService_CameraChanged;
            _eventService.FrameNumberLoaded += OnFrameStateLoaded;
            _athleteService.JumpToAttempt += OnJumpToAttempt;
        }
    
        partial void OnIsPreviewChanged(bool value)
        {
            if (!_ignorePreviewChange)
            {
                _ = SetPreviewAsync(value);
            }
        }

        private async Task SetPreviewAsync(bool shouldPreview)
        {
            IsPreviewTransitioning = true;
            PreviewButtonText = shouldPreview ? "Preview startet…" : "Preview stoppt…";

            try
            {
                if (shouldPreview)
                {
                    await _frameCaptureService.StartAsync(CaptureMode.Preview);
                    _ = _displayService.SetPreview(shouldPreview);
                    PreviewButtonText = "Preview stoppen";
                }
                else
                {
                    await _frameCaptureService.StopAsync();
                    _ = _displayService.SetPreview(shouldPreview);
                    PreviewButtonText = "Preview starten";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PREVIEW-ERROR] {ex}");

                _ignorePreviewChange = true;
                try
                {
                    IsPreview = !shouldPreview;
                }
                finally
                {
                    _ignorePreviewChange = false;
                }

                PreviewButtonText = "Preview Fehler";
            }
            finally
            {
                IsPreviewTransitioning = false;
            }
        }

        private void OnFrameStateLoaded(object? sender, int e)
        {
            var requestId = ++_nextTimelineRequestId;
            Interlocked.Exchange(ref _activeTimelineRequestId, requestId);
            CancelPendingTimelineLoad(requestId);

            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed || requestId != Interlocked.Read(ref _activeTimelineRequestId))
                {
                    return;
                }
                TimelineMaximum = e;
                CurrentTimelinePosition = e;
            });
        }

        private void OnJumpToAttempt(object? sender, int e)
        {
            IsFollowTail = false;

            var requestId = ++_nextTimelineRequestId;
            Interlocked.Exchange(ref _activeTimelineRequestId, requestId);
            CancelPendingTimelineLoad(requestId);

            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed || requestId != Interlocked.Read(ref _activeTimelineRequestId))
                {
                    return;
                }
                CurrentTimelinePosition = e;
            });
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
            if (value)
            {
                Interlocked.Exchange(ref _activeTimelineRequestId, ++_nextTimelineRequestId);
                CancelPendingTimelineLoad();
            }

            _displayService.IsLive = value;
        }

        private void _displayService_UiUpdateEvent(object? sender, UiUpdateModel e)
        {
            var requestId = Interlocked.Read(ref _activeTimelineRequestId);
            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed || requestId != Interlocked.Read(ref _activeTimelineRequestId))
                {
                    e.UiBitmap?.Dispose();
                    return;
                }

                if (!e.IsTimelineSelection)
                {
                    _isProgrammaticChange = true;
                    try
                    {
                        TimelineMaximum = Math.Max(TimelineMaximum, e.FrameNumber ?? 0);
                        if (IsFollowTail && e.FrameNumber is int frameNumber)
                            CurrentTimelinePosition = frameNumber;
                    }
                    finally
                    {
                        _isProgrammaticChange = false;
                    }
                }

                if (e.UiBitmap is null || (!e.IsTimelineSelection && !IsFollowTail))
                {
                    e.UiBitmap?.Dispose();
                    return;
                }

                CurrentFrameNumber = e.FrameNumber;
                CurrentFrameTimestamp = e.Timestamp;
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

            CancelPendingTimelineLoad(requestId);

            _loadFrameCts = new CancellationTokenSource();
            Interlocked.Exchange(ref _activeTimelineRequestId, requestId);
            _activeTimelineFrame = frameIndex;

            // Der DisplayService stellt das ausgewählte Frame ein und veröffentlicht das Bitmap-Update.
            _ = LoadFrameAsync(requestId, frameIndex, _loadFrameCts.Token);
        }

        private void CancelPendingTimelineLoad(long? replacedBy = null)
        {
            if (_loadFrameCts is null)
                return;

            Debug.WriteLine(
                $"[TIMELINE-CANCEL] {DateTime.Now:HH:mm:ss.fff} id={_activeTimelineRequestId} frame={_activeTimelineFrame} replacedBy={replacedBy?.ToString() ?? "none"}");
            _loadFrameCts.Cancel();
            _loadFrameCts.Dispose();
            _loadFrameCts = null;
        }

        private async Task LoadFrameAsync(long requestId, int frameIndex, CancellationToken token)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await _displayService.SelectFrameForDisplayAsync(frameIndex, token);
                Debug.WriteLine(
                    $"[TIMELINE-LOADED] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1}");
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine(
                    $"[TIMELINE-CANCELED] {DateTime.Now:HH:mm:ss.fff} id={requestId} frame={frameIndex} elapsedMs={stopwatch.Elapsed.TotalMilliseconds:F1}");
                // Gewolltes Abbrechen beim schnellen Ziehen des Sliders -> ignorieren
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[TIMELINE-ERROR] id={requestId} frame={frameIndex} {ex}");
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
            _eventService.FrameNumberLoaded -= OnFrameStateLoaded;
            CancelPendingTimelineLoad();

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
