using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BalkenBlick.Models;
using BalkenBlick.Services;
using BalkenBlick.Services.Camera;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System;
using System.Collections.Generic;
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
        private CancellationTokenSource? _loadFrameCts;
        private bool _disposed;

        [ObservableProperty]
        private WriteableBitmap? _UiBitmap;
        [ObservableProperty]
        private bool _isRecording;
        [ObservableProperty]
        private bool _isFollowTail;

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
            ActiveCameraDisplay = _cameraService.ActiveCamera is { } cam
                ? $"[{cam.Index}] {cam.Name}"
                : "Keine Kamera ausgewählt";
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            if (value)
            {
                _framePipelineService.StartAsync();
            }
            else
            {
                // Aufnahme stoppen 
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

            // Sobald der User manuell scrollt/scrubbt, Follow Tail automatisch ausschalten,
            // damit die Ansicht in der Vergangenheit stehen bleibt und nicht zum Live-Bild springt.
            IsFollowTail = false;

            // Laufenden Ladevorgang vom vorherigen Slider-Schritt sofort abbrechen
            _loadFrameCts?.Cancel();
            _loadFrameCts?.Dispose();
            _loadFrameCts = new CancellationTokenSource();

            // Ansonsten hat der User den Slider manuell bewegt ->  Hole Frame vom Display Service
            _ = LoadFrameAsync((int)value, _loadFrameCts.Token);
        }
        private async Task LoadFrameAsync(int frameIndex, CancellationToken token)
        {
            try
            {
                var newBitmap = await _displayService.GetFrameForIndexAsync(frameIndex, token);

                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_disposed || token.IsCancellationRequested)
                    {
                        newBitmap?.Dispose();
                        return;
                    }

                    // Erst das neue Bild an die UI übergeben, dann das alte freigeben.
                    var oldBitmap = UiBitmap;
                    UiBitmap = newBitmap;
                    oldBitmap?.Dispose();
                });
            }
            catch (OperationCanceledException)
            {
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
