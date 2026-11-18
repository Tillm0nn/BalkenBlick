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
        public FramePipelineService(IFrameModelPoolService frameModelPoolService)
        {
            _frameModelPoolService = frameModelPoolService;
        }

        public async Task StartAsync()
        {
            await _frameModelPoolService.InitializePoolAsync(1000); // Später dynamisch zum Buffer und FrameRate oder über AppSettings nutzen

        }

        public async Task RunFramePipelineAsync()
        {
            // Hier die Logik für die Frame-Pipeline implementieren
        }
    }
}
