using Avalonia.Media.Imaging;
using BalkenBlick.Services.Camera;
using BalkenBlick.Services.Camera.Interfaces;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Text;

namespace BalkenBlick.ViewModels
{
    public partial class CameraViewModel : ObservableObject
    {
        private readonly IFramePipelineSerivce _framePipelineSerivce;
        private readonly IFramePersistenceService _framePersistenceService; //Später über FrameDisplay Service??

        // Schutz-Flag, um Schleifen beim automatischen Verschieben des Sliders zu verhindern
        private bool _isProgrammaticChange = false;

        [ObservableProperty]
        private Bitmap? _UiBitmap;
        [ObservableProperty]
        private bool _isRecording;
        [ObservableProperty]
        private bool _isFollowTail;

        // --- Timeline / Slider Propertys ---
        [ObservableProperty]
        private double _timelineMaximum;
        [ObservableProperty]
        private double _currentTimelinePosition;

        public CameraViewModel(
            IFramePipelineSerivce framePipelineSerivce,
            IFramePersistenceService framePersistenceService)
        {
            _framePipelineSerivce = framePipelineSerivce;
            _framePersistenceService = framePersistenceService;
        }

        /// <summary>
        /// Wird aufgerufen, wenn sich der Zustand von IsRecording (durch den ToggleButton) ändert.
        /// </summary>
        partial void OnIsRecordingChanged(bool value)
        {
            if (value)
            {
                _framePipelineSerivce.StartAsync();
            }
            else
            {
                // Aufnahme stoppen 
            }
        }
    }
}
