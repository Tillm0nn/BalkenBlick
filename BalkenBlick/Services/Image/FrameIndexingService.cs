using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameIndexingService
    {
        void SetLastFrameNumber(int frameNumber);
        Task StartAsync();
        Task StopAsync();
    }
    public class FrameIndexingService : IFrameIndexingService
    {
        private CancellationTokenSource? _cts;
        private Task? _loop;
        private bool _disposed;

        private readonly ChannelReader<FrameModel> _frameChannelReader;
        private readonly ChannelWriter<FrameModel> _ramBufferFrameChannelWriter;
        private readonly ChannelWriter<FrameModel> _persistanceFrameChannelWriter;
        private readonly ChannelWriter<FrameModel> _displayServiceFrameChannelWriter;
        private readonly IFrameModelPoolService _frameModelPoolService;
        private int _frameNumber;

        public FrameIndexingService(
            [FromKeyedServices("MotionToIndexing")] ChannelReader<FrameModel> frameChannelReader,
            [FromKeyedServices("IndexingToRamBuffer")] ChannelWriter<FrameModel> ramBufferFrameChannelWriter,
            [FromKeyedServices("IndexingToPersistance")] ChannelWriter<FrameModel> persistanceFrameChannelWriter,
            [FromKeyedServices("IndexingToDisplay")] ChannelWriter<FrameModel> displayServiceFrameChannelWriter,
            IFrameModelPoolService frameModelPoolService)
        {
            _frameChannelReader = frameChannelReader;
            _ramBufferFrameChannelWriter = ramBufferFrameChannelWriter;
            _persistanceFrameChannelWriter = persistanceFrameChannelWriter;
            _displayServiceFrameChannelWriter = displayServiceFrameChannelWriter;
            _frameModelPoolService = frameModelPoolService;
        }

        public Task StartAsync()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(FrameIndexingService));
            if (_cts != null) return Task.CompletedTask;
            _cts = new CancellationTokenSource();
            _loop = Task.Run(() => IndexingLoopAsync(_cts.Token), _cts.Token);
            return Task.CompletedTask;
        }

        public void SetLastFrameNumber(int frameNumber)
        {
            if (frameNumber < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameNumber));
            }

            if (_cts is not null)
            {
                throw new InvalidOperationException("Die Frame-Nummer kann nur bei gestoppter Indexierung geändert werden.");
            }

            Interlocked.Exchange(ref _frameNumber, frameNumber);
        }

        public async Task StopAsync()
        {
            if (_cts == null) return;

            var cts = _cts;
            var loop = _loop;

            cts.Cancel();

            if (loop != null)
            {
                try
                {
                    await loop;
                }
                catch (OperationCanceledException)
                {
                    // Reguläres Beenden bei Abbruch
                }
            }

            _cts = null;
            _loop = null;
            cts.Dispose();

            while (_frameChannelReader.TryRead(out var pendingFrame))
            {
                _frameModelPoolService.ReturnFrameModel(pendingFrame);
            }
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        public async Task IndexingLoopAsync(CancellationToken cancellationToken)
        {
#if DEBUG
            var rateWindowStart = Environment.TickCount64;
            var framesInRateWindow = 0;
#endif
            while (!cancellationToken.IsCancellationRequested)
            {
                while (await _frameChannelReader.WaitToReadAsync(cancellationToken))
                {
                    while (_frameChannelReader.TryRead(out var frame))
                    {
                        var frameNumber = Interlocked.Increment(ref _frameNumber);
                        frame.Timestamp = DateTime.Now;
                        frame.Number = frameNumber;


                        frame.AddRef();
                        //frame.AddRef();
                        await _displayServiceFrameChannelWriter.WriteAsync(frame, cancellationToken);
                        //await _ramBufferFrameChannelWriter.WriteAsync(frame, cancellationToken); TODO
                        await _persistanceFrameChannelWriter.WriteAsync(frame, cancellationToken);
#if DEBUG
                        framesInRateWindow++;
                        var rateNow = Environment.TickCount64;
                        var elapsedMs = rateNow - rateWindowStart;
                        if (elapsedMs >= 1000)
                        {
                            Debug.WriteLine(
                                $"[RATE][INDEX] fps={framesInRateWindow * 1000.0 / elapsedMs:F1} total={_frameNumber}");
                            framesInRateWindow = 0;
                            rateWindowStart = rateNow;
                        }
#endif
                    }
                }
            }
        }
    }
}
