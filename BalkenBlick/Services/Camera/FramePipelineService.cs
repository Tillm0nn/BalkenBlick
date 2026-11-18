using BalkenBlick.Services.Camera.Interfaces;
using Microsoft.EntityFrameworkCore.Query.Internal;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public class FramePipelineService : IFramePipelineSerivce
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly IFrameCaptureService _frameCaptureService;
        private readonly IFrameMotionDetectionService _frameMotionDetectionService;

        public FramePipelineService(
            IFrameModelPoolService frameModelPoolService,
            IFrameCaptureService frameCaptureService)
        {
            _frameModelPoolService = frameModelPoolService;
            _frameCaptureService = frameCaptureService;
        }

        public async Task StartAsync()
        {
            await _frameModelPoolService.InitializePoolAsync(1000); // Später dynamisch zum Buffer und FrameRate oder über AppSettings nutzen
            await _frameCaptureService.StartAsync();
            await _frameMotionDetectionService.StartAsync();
        }

        public async Task RunFramePipelineAsync()
        {
            // Hier die Logik für die Frame-Pipeline implementieren
        }
    }
}
