using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using BalkenBlick.Services.Camera.Interfaces;

namespace BalkenBlick.Services
{
    public partial class CameraDisplayService : ObservableObject, ICameraDisplayService
    {
        [ObservableProperty]
        private Bitmap? _currentUiFrame;

        public void UpdateUiFrame(Bitmap? newFrame)
        {
            CurrentUiFrame?.Dispose(); // Dispose the old frame to free resources
            CurrentUiFrame = newFrame;
        }
    }
}
