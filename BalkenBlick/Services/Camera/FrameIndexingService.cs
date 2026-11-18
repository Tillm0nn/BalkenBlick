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
    }
    public class FrameIndexingService : IFrameIndexingService
    {
        private CancellationTokenSource? _cts;
        private readonly ChannelReader<FrameModel> _frameChannelReader;
        private int FrameNumber = 0; // TODO vom Einlesen der DB setzen
        public FrameIndexingService([FromKeyedServices("MotionToIndexing")] ChannelReader<FrameModel> frameChannelReader)
        {
            _frameChannelReader = frameChannelReader;
        }

        public async Task StartAsync()
        {
            _cts = new CancellationTokenSource();
            await Task.Run(() => IndexingLoopAsync(_cts.Token));
        }
        public async Task StopAsync()
        {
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
                        //Channel zu Memory Buffer
                        // Channel zu Persistance Writer
                    }
                }
            }
        }
    }
}
