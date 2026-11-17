using Avalonia.Media.Imaging;
using BalkenBlick.Models;
using OpenCvSharp;
using System.ComponentModel;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IFrameDisplayService : INotifyPropertyChanged
    {
        //FrameModel CurrentUFrame { get; }
        Mat? GetFrameForIndex(int value);
    }
}