using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Channels;
using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;
using System.Linq;
using BalkenBlick.Services.Settings;
using System.Diagnostics;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameMotionDetectionService
    {
        Task StartAsync();
        Task StopAsync();
    }

    public class FrameMotionDetectionService : IFrameMotionDetectionService, IDisposable
    {
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly IAppSettingsService _appSettingsService;

        private CancellationTokenSource? _cts;
        private Task? _loopTask;
        private bool _disposed;
        private readonly ChannelReader<FrameModel> _frameChannelReader;
        private readonly ChannelWriter<FrameModel> _frameChannelWriter;

        //Konfigurationsvariablen
        //private const int PreRollFrameCount = 10; // Anzahl der Frames, die vor der Bewegungserkennung gespeichert werden sollen
        //private const int PostRollFrameCount = 10; // Anzahl der Frames, die nach der Bewegungserkennung gespeichert werden sollen später über service!
        
        // Puffer und Status Variablen
        private readonly Queue<FrameModel> _preRollFrameModelQueue = new Queue<FrameModel>();
        private int _postRollCounter = 0;


        // Feste Zielgröße für massives Downscaling (z. B. 320x240 statt Full-HD)
        private readonly Size _targetSize = new Size(320, 240);

        // Vorallokierte Arbeits-Mats (werden in-place wiederverwendet)
        private readonly Mat _resizedFrame = new Mat();
        private readonly Mat _grayFrame = new Mat();
        private readonly Mat _fgMask = new Mat();
        private readonly Mat _binaryMask = new Mat();

        // Background Subtractor für Bewegungserkennung
        private readonly BackgroundSubtractorMOG2 _mog2;

        public FrameMotionDetectionService(
            [FromKeyedServices("CaptureToMotion")] ChannelReader<FrameModel> frameChannelReader,
            [FromKeyedServices("MotionToIndexing")] ChannelWriter<FrameModel> frameChannelWriter,
            IFrameModelPoolService frameModelPoolService,
            IAppSettingsService appSettingsService)
        {
            _frameChannelReader = frameChannelReader;
            _frameChannelWriter = frameChannelWriter;
            _frameModelPoolService = frameModelPoolService;
            _appSettingsService = appSettingsService;

            _mog2 = BackgroundSubtractorMOG2.Create(_appSettingsService.CurrentSettings.MotionHistoryFramesCount, 200, true);
        }

        public Task StartAsync()
        {
            Debug.WriteLine("Motion.StartAsync() aufgerufen");
            Debug.WriteLine("");
            if (_disposed) throw new ObjectDisposedException(nameof(FrameMotionDetectionService));
            if (_cts != null) return Task.CompletedTask;

            _cts = new CancellationTokenSource();
            _loopTask =  Task.Run(() => DetectionLoopAsync(_cts.Token), _cts.Token);
            return Task.CompletedTask;
        }
        
        public async Task StopAsync()
        {
            if (_cts == null) return;

            _cts.Cancel();

            if (_loopTask != null)
            {
                try
                {
                    await _loopTask;
                }
                catch (OperationCanceledException)
                {
                    // Reguläres Beenden
                }
            }

            _cts.Dispose();
            _cts = null;
            _loopTask = null;

            while(_preRollFrameModelQueue.Count > 0)
            {
                _frameModelPoolService.ReturnFrameModel(_preRollFrameModelQueue.Dequeue());
            }

            while (_frameChannelReader.TryRead(out var pendingFrame))
            {
                _frameModelPoolService.ReturnFrameModel(pendingFrame);
            }

            _postRollCounter = 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            while (_preRollFrameModelQueue.Count > 0)
            {
                _frameModelPoolService.ReturnFrameModel(_preRollFrameModelQueue.Dequeue());
            }

            _resizedFrame.Dispose();
            _grayFrame.Dispose();
            _fgMask.Dispose();
            _binaryMask.Dispose();
            _mog2.Dispose();
        }

        public async Task DetectionLoopAsync(CancellationToken cancellationToken)
        {
            Debug.WriteLine("DetectionLoop gestartet!");
#if DEBUG
            var rateWindowStart = Environment.TickCount64;
            var framesInRateWindow = 0;
            var forwardedInRateWindow = 0;
#endif

            while (!cancellationToken.IsCancellationRequested)
            {
                while (await _frameChannelReader.WaitToReadAsync(cancellationToken))
                {
                   while(_frameChannelReader.TryRead(out var frame))
                    {
#if DEBUG
                        framesInRateWindow++;
#endif
                        if (DetectMotion(frame.Mat)) // Wird ausgeführt, wenn im aktuellen Frame bewegung erkannt wird.
                        {
                            if (_postRollCounter == 0) // Ist true, wenn vorher nicht aufgenommen wurde. Also werden alle PreRollFrames in den Output Channel geschrieben.
                            {
                                while (_preRollFrameModelQueue.Count > 0)
                                {
                                    var preFrame = _preRollFrameModelQueue.Dequeue();
                                    await _frameChannelWriter.WriteAsync(preFrame, cancellationToken);
#if DEBUG
                                    forwardedInRateWindow++;
#endif
                                }
                            }
                         
                            _postRollCounter = _appSettingsService.CurrentSettings.PostRollFrames; // Wenn Bewegung erkannt wird der Counter zurückgesetzt.

                            await _frameChannelWriter.WriteAsync(frame, cancellationToken); //Hier wird das aktuelle Frame, nach den preRollFrames in den Channel geschrieben.
#if DEBUG
                            forwardedInRateWindow++;
#endif
                        }
                        else if (_postRollCounter > 0) // Keine Bewegung erkannt, wir sind aber in Post Roll Frames!
                        {
                            await _frameChannelWriter.WriteAsync(frame, cancellationToken); //Hier wird das aktuelle frame als PostRollFrame ohne Beweung in den Output Channel geschrieben.
#if DEBUG
                            forwardedInRateWindow++;
#endif
                            _postRollCounter--;
                        }
                        else // Keine Beweung erkannt und nicht in PostRollFrames
                        {
                            _preRollFrameModelQueue.Enqueue(frame);

                            if (_preRollFrameModelQueue.Count() > _appSettingsService.CurrentSettings.PreRollFrames)
                            {
                                _frameModelPoolService.ReturnFrameModel(_preRollFrameModelQueue.Dequeue());
                            }
                        }
#if DEBUG
                        var rateNow = Environment.TickCount64;
                        var elapsedMs = rateNow - rateWindowStart;
                        if (elapsedMs >= 1000)
                        {
                            Debug.WriteLine(
                                $"[RATE][MOTION] in={framesInRateWindow * 1000.0 / elapsedMs:F1}/s out={forwardedInRateWindow * 1000.0 / elapsedMs:F1}/s");
                            framesInRateWindow = 0;
                            forwardedInRateWindow = 0;
                            rateWindowStart = rateNow;
                        }
#endif
                    }
                }
            }
        }


        public bool DetectMotion(Mat frame)
        {
            // 1. Ursprungs-Frame nur lesen und massiv auf feste Größe herunterskalieren.
            // _resizedFrame behält seinen Buffer und wird ohne neue Allokation überschrieben.
            Cv2.Resize(frame, _resizedFrame, _targetSize, 0, 0, InterpolationFlags.Nearest);

            // 2. In Graustufen umwandeln (reduziert Datenmenge und beschleunigt MOG2 deutlich)
            Cv2.CvtColor(_resizedFrame, _grayFrame, ColorConversionCodes.BGR2GRAY);

            // 3. Hintergrundsubtraktion auf dem kleinen Graustufenbild ausführen
            _mog2.Apply(_grayFrame, _fgMask, _appSettingsService.CurrentSettings.LearningRate);

            // 4. Rauschen/Schatten herausfiltern -> Binärmaske (0 oder 255)
            Cv2.Threshold(_fgMask, _binaryMask, _appSettingsService.CurrentSettings.MotionVarThreshold, 255, ThresholdTypes.Binary);

            // 5. Anzahl veränderter Pixel zählen
            int motionPixels = Cv2.CountNonZero(_binaryMask);

            // Schwellenwert 
            return motionPixels > _appSettingsService.CurrentSettings.MotionPixelThreshold;
            //return true; //  MAKES ALL FRAMES MOTION FRAMES
        }
    }
    
}
