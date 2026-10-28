using System;
using System.Threading.Tasks;
using OpenCvSharp;

namespace BalkenBlick.Services.Camera.Interfaces
{
    public interface IMkvWriterService : IDisposable
    {
        bool IsRunning { get; }
        void Start();
        Task StopAsync();
        void EnqueueFrame(Mat frame);
    }
}