using BalkenBlick.Services.Camera;
using OpenCvSharp;
using System;
using System.Collections.Generic;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IMkvPlaybackService : IDisposable
    {
        Mat? GetFrame(long globalFrameNumber, string mkvFilePath, IReadOnlyDictionary<long, long> liveIndexMap, IReadOnlyList<MotionFrameItem> ramBuffer);
    }
}