using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BalkenBlick.Hepers;
using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.ViewModels
{
    public partial class CameraViewModel : ObservableObject, IAsyncDisposable
    {
        private readonly IFramePipelineSerivce _framePipelineService;
        private readonly IDisplayService _displayService;
        private readonly ICameraPreviewService _cameraPreviewService;
        private readonly ICameraControlService _cameraControlService;
        private readonly ICameraService _cameraService;
        private readonly IEventFrameSessionService _eventFrameSessionService;
        private readonly SemaphoreSlim _previewLifecycleGate = new(1, 1);
        private readonly SemaphoreSlim _cameraControlGate = new(1, 1);

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;
        private bool _ignoreRecordingChange;
        private CancellationTokenSource? _loadFrameCts;
        private long _nextTimelineRequestId;
        private long _activeTimelineRequestId;
        private int? _activeTimelineFrame;
        private bool _disposed;
        private const double MinZoomFactor = 1.0;
        private const double MaxZoomFactor = 4.0;
        private const double ZoomStep = 1.25;

        [ObservableProperty]
        private WriteableBitmap? _UiBitmap = EmbeddedImageHelper.LoadEmbeddedAsWriteableBitmap(
            "avares://BalkenBlick/Assets/BalkenBlickAmWeitsprungbrettAI.png");
        [ObservableProperty]
        private double _zoomFactor = 1.0;
        [ObservableProperty]
        private double _verticalPanOffset;
        [ObservableProperty]
        private string _cameraControlStatus = string.Empty;
        [ObservableProperty]
        private bool _isCameraControlBusy;
        [ObservableProperty]
        private bool _isRecording;
        [ObservableProperty]
        private bool _isRecordingTransitioning;
        private bool _isPreviewActive;
        public bool IsPreviewActive
        {
            get => _isPreviewActive;
            set
            {
                if (SetProperty(ref _isPreviewActive, value))
                    _ = SetPreviewActiveAsync(value);
            }
        }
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

        partial void OnUiBitmapChanged(WriteableBitmap? value)
        {
            ZoomFactor = MinZoomFactor;
            VerticalPanOffset = 0;
        }

        [RelayCommand]
        private void ZoomIn()
        {
            ZoomFactor = Math.Min(MaxZoomFactor, ZoomFactor * ZoomStep);
        }

        [RelayCommand]
        private void ZoomOut()
        {
            ZoomFactor = Math.Max(MinZoomFactor, ZoomFactor / ZoomStep);
            if (ZoomFactor == MinZoomFactor)
                VerticalPanOffset = 0;
        }

        [RelayCommand]
        private Task IncreaseExposureAsync() => ChangeExposureAsync(1);

        [RelayCommand]
        private Task DecreaseExposureAsync() => ChangeExposureAsync(-1);

        [RelayCommand]
        private Task ResetAutoExposureAsync() => RunCameraControlAsync(
            () => _cameraControlService.ResetAutoExposureAsync());

        private Task ChangeExposureAsync(double step) => RunCameraControlAsync(
            () => _cameraControlService.AdjustExposureAsync(step));

        private async Task RunCameraControlAsync(Func<Task<CameraExposureResult>> operation)
        {
            await _cameraControlGate.WaitAsync();
            IsCameraControlBusy = true;
            try
            {
                var result = await operation();
                CameraControlStatus = result.Message;
            }
            catch (Exception ex)
            {
                CameraControlStatus = $"Exposure-Fehler: {ex.Message}";
                Debug.WriteLine($"[EXPOSURE-ERROR] {ex}");
            }
            finally
            {
                IsCameraControlBusy = false;
                _cameraControlGate.Release();
            }
        }

        public CameraViewModel(
            IFramePipelineSerivce framePipelineService,
            IDisplayService displayService,
            ICameraPreviewService cameraPreviewService,
            ICameraControlService cameraControlService,
            ICameraService cameraService,
            IEventFrameSessionService eventFrameSessionService)
        {
            _framePipelineService = framePipelineService;
            _displayService = displayService;
            _cameraPreviewService = cameraPreviewService;
            _cameraControlService = cameraControlService;
            _cameraService = cameraService;
            _eventFrameSessionService = eventFrameSessionService;

            _displayService.UiUpdateEvent += _displayService_UiUpdateEvent;
            _cameraPreviewService.PreviewFrameAvailable += OnPreviewFrameAvailable;
            _cameraService.CameraChanged += _cameraService_CameraChanged;
            _eventFrameSessionService.FrameStateLoaded += OnFrameStateLoaded;
        }

        private async Task SetPreviewActiveAsync(bool isActive)
        {
            await _previewLifecycleGate.WaitAsync();
            try
            {
                if (isActive != IsPreviewActive)
                    return;

                if (isActive)
                {
                    if (_cameraService.ActiveCamera is null)
                        throw new InvalidOperationException("Es ist keine Kamera ausgewählt.");
                    if (_framePipelineService.IsRunning)
                        throw new InvalidOperationException("Während einer Aufnahme kann kein separates Preview gestartet werden.");

                    await _cameraPreviewService.StartPreviewAsync();
                }
                else
                {
                    await _cameraPreviewService.StopPreviewAsync();
                    await Dispatcher.UIThread.InvokeAsync(ClearPreviewBitmap);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PREVIEW-ERROR] {ex}");
                if (isActive)
                    Dispatcher.UIThread.Post(() => IsPreviewActive = false);
            }
            finally
            {
                _previewLifecycleGate.Release();
            }
        }

        private void OnPreviewFrameAvailable(WriteableBitmap bitmap)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_disposed || !IsPreviewActive)
                {
                    bitmap.Dispose();
                    return;
                }

                var previousBitmap = UiBitmap;
                UiBitmap = bitmap;
                previousBitmap?.Dispose();
            });
        }

        private void ClearPreviewBitmap()
        {
            var previousBitmap = UiBitmap;
            UiBitmap = null;
            previousBitmap?.Dispose();
        }

        private void OnFrameStateLoaded(object? sender, EventFrameStateLoadedEventArgs e)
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

                _isProgrammaticChange = true;
                try
                {
                    TimelineMaximum = e.HighestFrameNumber;
                    CurrentTimelinePosition = e.HighestFrameNumber;
                }
                finally
                {
                    _isProgrammaticChange = false;
                }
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
        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;

            _displayService.UiUpdateEvent -= _displayService_UiUpdateEvent;
            _cameraPreviewService.PreviewFrameAvailable -= OnPreviewFrameAvailable;
            _cameraService.CameraChanged -= _cameraService_CameraChanged;
            _eventFrameSessionService.FrameStateLoaded -= OnFrameStateLoaded;
            CancelPendingTimelineLoad();

            await _previewLifecycleGate.WaitAsync();
            try
            {
                await _cameraPreviewService.StopPreviewAsync();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[PREVIEW-DISPOSE-ERROR] {ex}");
            }
            finally
            {
                _previewLifecycleGate.Release();
            }

            await Dispatcher.UIThread.InvokeAsync(ClearPreviewBitmap);
        }
    }
}
