using BalkenBlick.Models;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BalkenBlick.Services.Camera
{
    public interface IFrameIndexingService
    {
        Task StartAsync();
        Task StopAsync();

        event EventHandler<FrameModel> NewFrame; 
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
        private int FrameNumber = 0; // TODO vom Einlesen der DB setzen

        public FrameIndexingService(
            [FromKeyedServices("MotionToIndexing")] ChannelReader<FrameModel> frameChannelReader,
            [FromKeyedServices("IndexingToRamBuffer")] ChannelWriter<FrameModel> ramBufferFrameChannelWriter,
            [FromKeyedServices("IndexingToPersistance")] ChannelWriter<FrameModel> persistanceFrameChannelWriter,
            [FromKeyedServices("IndexingToDisplayService")] ChannelWriter<FrameModel> displayServiceFrameChannelWriter)
        {
            _frameChannelReader = frameChannelReader;
            _ramBufferFrameChannelWriter = ramBufferFrameChannelWriter;
            _persistanceFrameChannelWriter = persistanceFrameChannelWriter;
            _displayServiceFrameChannelWriter = displayServiceFrameChannelWriter;
        }

        public Task StartAsync()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(FrameIndexingService));
            if (_cts != null) return Task.CompletedTask;
            _cts = new CancellationTokenSource();
            _loop = Task.Run(() => IndexingLoopAsync(_cts.Token), _cts.Token);
            return Task.CompletedTask;
        }
        public async Task StopAsync()
        {
            if (_cts == null) return;

            var cts = _cts;
            var loop = _loop;

            _cts = null;
            _loop = null;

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

            cts.Dispose();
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
            while (!cancellationToken.IsCancellationRequested)
            {
                while (await _frameChannelReader.WaitToReadAsync(cancellationToken))
                {
                    while (_frameChannelReader.TryRead(out var frame))
                    {
                        FrameNumber++;
                        frame.Timestamp = DateTime.Now;
                        frame.Number = FrameNumber;


                        frame.AddRef();
                        frame.AddRef();
                        await _displayServiceFrameChannelWriter.WriteAsync(frame, cancellationToken);
                        await _ramBufferFrameChannelWriter.WriteAsync(frame, cancellationToken);
                        await _persistanceFrameChannelWriter.WriteAsync(frame, cancellationToken);
                    }
                }
            }
        }
    }
}
