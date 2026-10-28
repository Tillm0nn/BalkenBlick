using System;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface ICameraPipelineService : IDisposable
    {
        bool IsRunning { get; }
        FrameProvider FrameProvider { get; }
        MkvWriterService MkvWriterService { get; }

        event EventHandler<MotionFrameItem>? MotionDetected;

        void Start();
        Task StopAsync();
    }
}