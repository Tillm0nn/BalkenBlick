using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface ICameraPipelineService : IDisposable
    {
        bool IsRunning { get; }
        IFrameProvider FrameProvider { get; }
        IMkvWriterService MkvWriterService { get; }
        IReadOnlyDictionary<long, long> FrameIndexMap { get; }

        event EventHandler<MotionFrameItem>? MotionDetected;
        List<long> GetSortedGlobalFrameNumbers();

        void SetRecordingEnabled(bool enabled);

        void Start();
        Task StopAsync();
    }
}