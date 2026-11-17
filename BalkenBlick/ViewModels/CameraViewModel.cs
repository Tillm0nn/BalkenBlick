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

        [ObservableProperty]
        private bool _isRecording;

        public CameraViewModel(IFramePipelineSerivce framePipelineSerivce)
        {
            _framePipelineSerivce = framePipelineSerivce;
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
