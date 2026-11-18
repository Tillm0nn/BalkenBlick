using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using BalkenBlick.Services.Camera.Interfaces;
using System.Linq;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameMotionDetectionService
    {
        Task StartAsync();
        Task StopAsync();
    }

    public class FrameMotionDetectionService : IFrameMotionDetectionService
    {
        private readonly IFrameModelPoolService _frameModelPoolService;


        private CancellationTokenSource? _cts;
        private readonly ChannelReader<FrameModel> _frameChannelReader;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;

        //Konfigurationsvariablen
        private const int PreRollFrameCount = 5; // Anzahl der Frames, die vor der Bewegungserkennung gespeichert werden sollen
        private const int PostRollFrameCount = 5; // Anzahl der Frames, die nach der Bewegungserkennung gespeichert werden sollen
        
        // Puffer und Status Variablen
        private readonly Queue<FrameModel> _preRollFrameModelQueue = new Queue<FrameModel>();
        private int _postRollCounter = 0;

        public FrameMotionDetectionService(
            [FromKeyedServices("CaptureToMotion")] ChannelReader<FrameModel> frameChannelReader,
            [FromKeyedServices("MotionToIndexing")] ChannelWriter<FrameModel> framChannelWriter,
            IFrameModelPoolService frameModelPoolService)
        {
            _frameChannelReader = frameChannelReader;
            _frameChannelWriter = framChannelWriter;
            _frameModelPoolService = frameModelPoolService;
        }

        public async Task StartAsync()
        {
            _cts = new CancellationTokenSource();
            await Task.Run(() => DetectionLoopAsync(_cts.Token));
        }
        public async Task StopAsync()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        public async Task DetectionLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                while (await _frameChannelReader.WaitToReadAsync(cancellationToken))
                {
                   while(_frameChannelReader.TryRead(out var frame))
                    {
                        if (DetectMotion(frame.Mat)) // Wird ausgeführt, wenn im aktuellen Frame bewegung erkannt wird.
                        {
                            if (_postRollCounter == 0) // Ist true, wenn vorher nicht aufgenommen wurde. Also werden alle PreRollFrames in den Output Channel geschrieben.
                            {
                                while (_preRollFrameModelQueue.Count > 0)
                                {
                                    var preFrame = _preRollFrameModelQueue.Dequeue();
                                    await _frameChannelWriter.WriteAsync(preFrame);
                                }
                            }
                         
                            _postRollCounter = PostRollFrameCount; // Wenn Bewegung erkannt wird der Counter zurückgesetzt.

                            await _frameChannelWriter.WriteAsync(frame); //Hier wird das aktuelle Frame, nach den preRollFrames in den Channel geschrieben.
                        }
                        else if (_postRollCounter > 0) // Keine Bewegung erkannt, wir sind aber in Post Roll Frames!
                        {
                            await _frameChannelWriter.WriteAsync(frame); //Hier wird das aktuelle frame als PostRollFrame ohne Beweung in den Output Channel geschrieben.
                            _postRollCounter--;
                        }
                        else // Keine Beweung erkannt und nicht in PostRollFrames
                        {
                            _preRollFrameModelQueue.Enqueue(frame);

                            if (_preRollFrameModelQueue.Count() > PreRollFrameCount)
                            {
                                _preRollFrameModelQueue.Dequeue().Release();
                            }
                        }
                    }
                }
            }
        }

        public bool DetectMotion(Mat frame)
        {
            return false;
        }
    }
}
