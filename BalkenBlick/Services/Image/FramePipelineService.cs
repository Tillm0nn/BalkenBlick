using Microsoft.EntityFrameworkCore.Query.Internal;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFramePipelineSerivce
    {
        public Task StartAsync();
        public Task StopAsync();
    }
    public class FramePipelineService : IFramePipelineSerivce
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly IFrameCaptureService _frameCaptureService;
        private readonly IFrameMotionDetectionService _frameMotionDetectionService;
        private readonly IFrameIndexingService _frameIndexingService;
        private readonly IFramePersistenceService _framePersistenceService;
        private readonly IDisplayService _DisplayService;

        public FramePipelineService(
            IFrameModelPoolService frameModelPoolService,
            IFrameCaptureService frameCaptureService,
            IFrameMotionDetectionService frameMotionDetectionService,
            IFrameIndexingService frameIndexingService,
            IFramePersistenceService framePersistanceSerivce,
            IDisplayService displayService)
        {
            _frameModelPoolService = frameModelPoolService;
            _frameCaptureService = frameCaptureService;
            _frameMotionDetectionService = frameMotionDetectionService;
            _frameIndexingService = frameIndexingService;
            _framePersistenceService = framePersistanceSerivce;
            _DisplayService = displayService;
        }

        public async Task StartAsync()
        {
            Debug.WriteLine("Starting FramePipelineService!");
            await _frameModelPoolService.InitializePoolAsync(1000); // Später dynamisch zum Buffer und FrameRate oder über AppSettings nutzen
            await _frameCaptureService.StartAsync();
            await _frameMotionDetectionService.StartAsync();
            await _frameIndexingService.StartAsync();
            await _framePersistenceService.StartAsync();
            await _DisplayService.StartAsync();
        }

        public async Task StopAsync()
        {
            await _frameCaptureService.StopAsync();
            await _frameMotionDetectionService.StopAsync();
            await _frameIndexingService.StopAsync();
            await _framePersistenceService.StopAsync();
            await _DisplayService.StopAsync();
        }
    }
}
