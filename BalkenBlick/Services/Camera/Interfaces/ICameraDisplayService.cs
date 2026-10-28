using Avalonia.Media.Imaging;
using OpenCvSharp;
using System.ComponentModel;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface ICameraDisplayService : INotifyPropertyChanged
    {
        Bitmap? CurrentUiFrame { get; }
        void UpdateUiFrame(Bitmap? newFrame);
        void UpdateFrame(Mat? frame);
    }
}