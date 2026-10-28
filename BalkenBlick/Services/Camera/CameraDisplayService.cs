using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using OpenCvSharp;
using System.IO;
using BalkenBlick.Services.Camera.Interfaces;

namespace BalkenBlick.Services
{
    public partial class CameraDisplayService : ObservableObject, ICameraDisplayService
    {
        [ObservableProperty]
        private Bitmap? _currentUiFrame;

        public void UpdateUiFrame(Bitmap? newFrame)
        {
            CurrentUiFrame?.Dispose(); // Altes Frame freigeben
            CurrentUiFrame = newFrame;
        }

        public void UpdateFrame(Mat? frame)
        {
            if (frame == null || frame.Empty())
            {
                UpdateUiFrame((Bitmap?)null);
                return;
            }

            // Konvertierung von Mat zu Avalonia-Bitmap direkt hier gekapselt
            using var memStream = new MemoryStream(frame.ToBytes());
            var bitmap = new Bitmap(memStream);

            UpdateUiFrame(bitmap);
        }
    }
}