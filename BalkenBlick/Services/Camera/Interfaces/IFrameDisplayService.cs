using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using OpenCvSharp;
using System.ComponentModel;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IFrameDisplayService : INotifyPropertyChanged
    {
        //FrameModel CurrentUFrame { get; }
        Bitmap? CurrentUiFrame { get; }
        void UpdateUiFrame(Bitmap? newFrame);
        void UpdateFrame(Mat? frame);
        Mat? GetFrameForIndex(int value);
    }
}