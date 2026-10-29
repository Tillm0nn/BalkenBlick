using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenCvSharp;

namespace BalkenBlick.Camera.Interfaces
{
    public interface IFrameCapture : IDisposable
    {
        bool IsRunning { get; }
        void Start();
        Task StopAsync();
        bool TryGetLatestFrame(out Mat frame);
        List<Mat> GetBufferedFrames();
    }
}