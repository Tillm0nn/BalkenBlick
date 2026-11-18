using BalkenBlick.Camera.Interfaces;
using BalkenBlick.Models;
using BalkenBlick.Services.Camera.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameCaptureService
    {
        Task StartAsync();
        Task StopAsync();
    }

    public class FrameCaptureService : IFrameCaptureService
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;

        private CancellationTokenSource? _cts;
        private VideoCapture? _capture; 
        private CameraDeviceModel _cameraDeviceModel; // Später über Konstruktor oder Service injection initialisieren
        private int CaptureNumber = 0;
        public FrameCaptureService(IFrameModelPoolService frameModelPoolService, [FromKeyedServices("CaptureToMotion")]ChannelWriter<FrameModel> frameChannelWriter)
        {
            _frameModelPoolService = frameModelPoolService;
            _frameChannelWriter = frameChannelWriter;

            _cameraDeviceModel = new CameraDeviceModel
            {
                Index = 0,
                Width = 640,
                Height = 480,
                Fps = 30.0,
                Codec = "MJPG"  
            };
        }

        public async Task StartAsync()
        {
            _cts = new CancellationTokenSource();
            await Task.Run(() => CaptureLoopAsync(_cts.Token));
        }

        public async Task StopAsync()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        public async Task CaptureLoopAsync(CancellationToken token)
        {
            _capture = new VideoCapture(_cameraDeviceModel.Index);
            _capture.Set(VideoCaptureProperties.FourCC, VideoWriter.FourCC(_cameraDeviceModel.Codec[0], _cameraDeviceModel.Codec[1], _cameraDeviceModel.Codec[2], _cameraDeviceModel.Codec[3]));
            _capture.Set(VideoCaptureProperties.FrameWidth, _cameraDeviceModel.Width);
            _capture.Set(VideoCaptureProperties.FrameHeight, _cameraDeviceModel.Height);
            _capture.Set(VideoCaptureProperties.Fps, _cameraDeviceModel.Fps);

            while (!token.IsCancellationRequested)
            {
                FrameModel frameModel = _frameModelPoolService.RentFrameModel();
                _capture.Read(frameModel.Mat);
                if (frameModel.Mat.Empty())
                {
                    _frameModelPoolService.ReturnFrameModel(frameModel);
                    continue;
                }
                CaptureNumber++;
                frameModel.CaptureNumber = CaptureNumber;
                await _frameChannelWriter.WriteAsync(frameModel); // FrameModel wird mit refCount 1 übergeben
            }
        }
    }
}
