using BalkenBlick.Services.Camera;
using OpenCvSharp;
using System;
using System.Collections.Generic;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IFrameProvider : IDisposable
    {
        void AddFrame(Mat frame, bool hasMotion, Int32 frameNumber);
        List<MotionFrameItem> GetBufferedItems();
    }
}