using System;
using OpenCvSharp;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IMotionDetection : IDisposable
    {
        bool Detect(Mat frame, out Mat maskOutput);
    }
}