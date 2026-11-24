using Microsoft.EntityFrameworkCore.Query.Internal;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Image
{
    public interface IFramePipelineSerivce
    {
        bool IsRunning { get; }
        Task ExecuteWhenStoppedAsync(Func<Task> operation, CancellationToken cancellationToken = default);
        public Task StartAsync();
        public Task StopAsync();
    }
    public class FramePipelineService : IFramePipelineSerivce
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        //private readonly IFrameCaptureService _frameCaptureService;
        private readonly ICaptureService _captureService;
        private readonly IFrameMotionDetectionService _frameMotionDetectionService;
        private readonly IFrameIndexingService _frameIndexingService;
        private readonly IFramePersistenceService _framePersistenceService;
        private readonly IDisplayService _DisplayService;
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
        private volatile bool _isRunning;

        public bool IsRunning => _isRunning;

        public async Task ExecuteWhenStoppedAsync(
            Func<Task> operation,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(operation);
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                if (_isRunning)
                {
                    throw new InvalidOperationException("Ein Event kann nur bei gestoppter Aufnahme geöffnet werden.");
                }

                await operation();
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public FramePipelineService(
            IFrameModelPoolService frameModelPoolService,
            ICaptureService captureService,
            IFrameMotionDetectionService frameMotionDetectionService,
            IFrameIndexingService frameIndexingService,
            IFramePersistenceService framePersistanceSerivce,
            IDisplayService displayService)
        {
            _frameModelPoolService = frameModelPoolService;
            _captureService = captureService;
            _frameMotionDetectionService = frameMotionDetectionService;
            _frameIndexingService = frameIndexingService;
            _framePersistenceService = framePersistanceSerivce;
            _DisplayService = displayService;


            Debug.WriteLine("FrameModelPoolInitialize...");
            _frameModelPoolService.InitializePoolAsync(1000); // Später dynamisch zum Buffer und FrameRate oder über AppSettings nutzen
        }

        public async Task StartAsync()
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                _isRunning = true;
                Debug.WriteLine("Starting FramePipelineService!");
                await _captureService.InitializeAsync(deviceIndex: 0, initialExposure: -7); // Später bei Camera Changed auslösen
                await _captureService.StartRecAsync();
                await _frameMotionDetectionService.StartAsync();
                await _frameIndexingService.StartAsync();
                await _framePersistenceService.StartAsync();
                await _DisplayService.StartAsync();
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task StopAsync()
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                await _captureService.StopAsync();
                await _captureService.DisposeAsync();
                await _frameMotionDetectionService.StopAsync();
                await _frameIndexingService.StopAsync();
                await _framePersistenceService.StopAsync();
                await _DisplayService.StopAsync();
                _isRunning = false;
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }
    }
}
