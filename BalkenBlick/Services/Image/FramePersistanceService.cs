using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using BalkenBlick.Models;
using BalkenBlick.Services;
using Microsoft.Extensions.DependencyInjection;
using OpenCvSharp;

namespace BalkenBlick.Services.Camera
{
    public sealed record PersistedFrameData(int FrameNumber, byte[] JpegBytes, DateTime? Timestamp);

    public interface IFramePersistenceService : IDisposable
    {
        int HighestFrameNumber { get; }

        Task<int> PrepareEventAsync(string eventPath, CancellationToken cancellationToken = default);
        Task StartAsync(CancellationToken cancellationToken = default);
        Task StopAsync();
        Task<PersistedFrameData?> ReadFrameJpegAsync(int frameNumber, CancellationToken cancellationToken = default);
    }

    public sealed class FramePersistenceService : IFramePersistenceService
    {
        private const int IndexEntrySize = 24;
        private const int BatchSize = 32;
        private static readonly TimeSpan BatchTimeout = TimeSpan.FromMilliseconds(300);

        private readonly IEventService _eventService;
        private readonly IFrameModelPoolService _frameModelPoolService;
        private readonly ChannelReader<FrameModel> _frameChannelReader;
        private readonly SemaphoreSlim _storageGate = new(1, 1);
        private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
        private readonly Dictionary<int, FrameIndexEntry> _frameIndex = new();

        private FileStream? _dataStream;
        private FileStream? _indexStream;
        private string? _storageDirectory;
        private CancellationTokenSource? _cancellationTokenSource;
        private Task? _workerTask;
        private int _highestFrameNumber;
        private bool _disposed;

        public FramePersistenceService(
            IEventService eventService,
            IFrameModelPoolService frameModelPoolService,
            [FromKeyedServices("IndexingToPersistance")] ChannelReader<FrameModel> frameChannelReader)
        {
            _eventService = eventService;
            _frameModelPoolService = frameModelPoolService;
            _frameChannelReader = frameChannelReader;
        }

        public int HighestFrameNumber
        {
            get
            {
                lock (_frameIndex)
                {
                    return _highestFrameNumber;
                }
            }
        }

        public async Task<int> PrepareEventAsync(
            string eventPath,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrWhiteSpace(eventPath);

            await _storageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await EnsureStorageAsync(eventPath, cancellationToken).ConfigureAwait(false);
                return HighestFrameNumber;
            }
            finally
            {
                _storageGate.Release();
            }
        }

        public async Task StartAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await _lifecycleGate.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                ThrowIfDisposed();

                if (_workerTask is not null)
                {
                    return;
                }

                _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

                var eventPath = _eventService.CurrentEvent?.EventPath;
                if (!string.IsNullOrWhiteSpace(eventPath))
                {
                    await _storageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        await EnsureStorageAsync(eventPath, cancellationToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        _storageGate.Release();
                    }
                }

                _workerTask = Task.Run(
                    () => ProcessFramesAsync(_cancellationTokenSource.Token),
                    CancellationToken.None);
            }
            catch
            {
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
                _workerTask = null;
                throw;
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task StopAsync()
        {
            await _lifecycleGate.WaitAsync().ConfigureAwait(false);

            try
            {
                if (_workerTask is null)
                {
                    return;
                }

                _cancellationTokenSource?.Cancel();

                try
                {
                    await _workerTask.ConfigureAwait(false);
                }
                finally
                {
                    _cancellationTokenSource?.Dispose();
                    _cancellationTokenSource = null;
                    _workerTask = null;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        public async Task<PersistedFrameData?> ReadFrameJpegAsync(
            int frameNumber,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            var eventPath = _eventService.CurrentEvent?.EventPath;
            if (string.IsNullOrWhiteSpace(eventPath))
            {
                return null;
            }

            await _storageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await EnsureStorageAsync(eventPath, cancellationToken).ConfigureAwait(false);

                if (_dataStream is null ||
                    !_frameIndex.TryGetValue(frameNumber, out var entry) ||
                    entry.Length <= 0)
                {
                    return null;
                }

                var jpegBytes = new byte[entry.Length];
                var bytesRead = 0;

                while (bytesRead < jpegBytes.Length)
                {
                    var count = await RandomAccess.ReadAsync(
                        _dataStream.SafeFileHandle,
                        jpegBytes.AsMemory(bytesRead),
                        entry.Offset + bytesRead,
                        cancellationToken).ConfigureAwait(false);

                    if (count == 0)
                    {
                        return null;
                    }

                    bytesRead += count;
                }

                DateTime? timestamp = entry.TimestampTicks > 0
                    ? new DateTime(entry.TimestampTicks, DateTimeKind.Local)
                    : null;

                return new PersistedFrameData(frameNumber, jpegBytes, timestamp);
            }
            finally
            {
                _storageGate.Release();
            }
        }

        private async Task ProcessFramesAsync(CancellationToken cancellationToken)
        {
            var batch = new List<FrameModel?>(BatchSize);
#if DEBUG
            var rateWindowStart = Environment.TickCount64;
            var persistedFramesInRateWindow = 0;
            var batchesInRateWindow = 0;
            var persistWorkMsInRateWindow = 0.0;
#endif

            try
            {
                while (await _frameChannelReader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    batch.Clear();

                    while (batch.Count < BatchSize && _frameChannelReader.TryRead(out var frame))
                    {
                        batch.Add(frame);
                    }

                    if (batch.Count == 0)
                    {
                        continue;
                    }

                    var deadline = DateTime.UtcNow + BatchTimeout;

                    while (batch.Count < BatchSize)
                    {
                        while (batch.Count < BatchSize && _frameChannelReader.TryRead(out var frame))
                        {
                            batch.Add(frame);
                        }

                        if (batch.Count == BatchSize)
                        {
                            break;
                        }

                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero)
                        {
                            break;
                        }

                        using var timeoutSource =
                            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        timeoutSource.CancelAfter(remaining);

                        try
                        {
                            if (!await _frameChannelReader
                                    .WaitToReadAsync(timeoutSource.Token)
                                    .ConfigureAwait(false))
                            {
                                break;
                            }
                        }
                        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                $"[PERSIST-TIMEOUT] {DateTime.Now:HH:mm:ss.fff} batch={batch.Count}");
                            break;
                        }
                    }

#if DEBUG
                    var persistWorkStart = Stopwatch.GetTimestamp();
#endif
                    var persistedFrameCount = await PersistBatchAsync(batch, cancellationToken).ConfigureAwait(false);
#if DEBUG
                    persistedFramesInRateWindow += persistedFrameCount;
                    batchesInRateWindow++;
                    persistWorkMsInRateWindow +=
                        (Stopwatch.GetTimestamp() - persistWorkStart) * 1000.0 / Stopwatch.Frequency;

                    var rateNow = Environment.TickCount64;
                    var elapsedMs = rateNow - rateWindowStart;
                    if (elapsedMs >= 1000)
                    {
                        var averageBatchMs = batchesInRateWindow == 0
                            ? 0
                            : persistWorkMsInRateWindow / batchesInRateWindow;
                        Debug.WriteLine(
                            $"[RATE][PERSIST] fps={persistedFramesInRateWindow * 1000.0 / elapsedMs:F1} total={HighestFrameNumber} batches={batchesInRateWindow} avgWriteMs={averageBatchMs:F1} {_dataStream?.Length}");
                        persistedFramesInRateWindow = 0;
                        batchesInRateWindow = 0;
                        persistWorkMsInRateWindow = 0;
                        rateWindowStart = rateNow;
                    }
#endif
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Beim Stoppen werden nicht verarbeitete Frames unten freigegeben.
            }
            finally
            {
                ReleasePendingFrames(batch);

                while (_frameChannelReader.TryRead(out var frame))
                {
                    ReleaseFrame(frame);
                }
            }
        }

        private async Task<int> PersistBatchAsync(
            List<FrameModel?> batch,
            CancellationToken cancellationToken)
        {
            try
            {
                var eventPath = _eventService.CurrentEvent?.EventPath;
                if (string.IsNullOrWhiteSpace(eventPath))
                {
                    return 0;
                }

                await _storageGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await EnsureStorageAsync(eventPath, cancellationToken).ConfigureAwait(false);

                    var encodedFrames = new List<EncodedFrame>(batch.Count);

                    for (var i = 0; i < batch.Count; i++)
                    {
                        var frame = batch[i];
                        if (frame is null)
                        {
                            continue;
                        }

                        try
                        {
                            if (frame.Number is int frameNumber &&
                                Cv2.ImEncode(".jpg", frame.Mat, out var jpegBytes))
                            {
                                encodedFrames.Add(new EncodedFrame(
                                    frameNumber,
                                    frame.Timestamp?.Ticks ?? 0,
                                    jpegBytes));
                            }
                        }
                        finally
                        {
                            ReleaseFrame(frame);
                            batch[i] = null;
                        }
                    }

                    if (encodedFrames.Count == 0 || _dataStream is null || _indexStream is null)
                    {
                        return 0;
                    }

                    var dataLength = 0;
                    foreach (var encodedFrame in encodedFrames)
                    {
                        dataLength = checked(dataLength + encodedFrame.JpegBytes.Length);
                    }

                    var dataBlock = new byte[dataLength];
                    var indexBlock = new byte[checked(encodedFrames.Count * IndexEntrySize)];
                    var dataOffset = _dataStream.Length;
                    var dataBlockOffset = 0;

                    for (var i = 0; i < encodedFrames.Count; i++)
                    {
                        var encodedFrame = encodedFrames[i];
                        Buffer.BlockCopy(
                            encodedFrame.JpegBytes,
                            0,
                            dataBlock,
                            dataBlockOffset,
                            encodedFrame.JpegBytes.Length);

                        var indexOffset = i * IndexEntrySize;
                        BinaryPrimitives.WriteInt32LittleEndian(
                            indexBlock.AsSpan(indexOffset, sizeof(int)),
                            encodedFrame.FrameNumber);
                        BinaryPrimitives.WriteInt64LittleEndian(
                            indexBlock.AsSpan(indexOffset + 4, sizeof(long)),
                            encodedFrame.TimestampTicks);
                        BinaryPrimitives.WriteInt64LittleEndian(
                            indexBlock.AsSpan(indexOffset + 12, sizeof(long)),
                            dataOffset + dataBlockOffset);
                        BinaryPrimitives.WriteInt32LittleEndian(
                            indexBlock.AsSpan(indexOffset + 20, sizeof(int)),
                            encodedFrame.JpegBytes.Length);

                        dataBlockOffset += encodedFrame.JpegBytes.Length;
                    }

                    _dataStream.Position = _dataStream.Length;
                    await _dataStream.WriteAsync(dataBlock, cancellationToken).ConfigureAwait(false);
                    await _dataStream.FlushAsync(cancellationToken).ConfigureAwait(false);

                    _indexStream.Position = _indexStream.Length;
                    await _indexStream.WriteAsync(indexBlock, cancellationToken).ConfigureAwait(false);
                    await _indexStream.FlushAsync(cancellationToken).ConfigureAwait(false);

                    lock (_frameIndex)
                    {
                        dataBlockOffset = 0;
                        foreach (var encodedFrame in encodedFrames)
                        {
                            _frameIndex[encodedFrame.FrameNumber] = new FrameIndexEntry(
                                dataOffset + dataBlockOffset,
                                encodedFrame.JpegBytes.Length,
                                encodedFrame.TimestampTicks);

                            _highestFrameNumber = Math.Max(_highestFrameNumber, encodedFrame.FrameNumber);
                            dataBlockOffset += encodedFrame.JpegBytes.Length;
                        }
                    }

                    return encodedFrames.Count;
                }
                finally
                {
                    _storageGate.Release();
                }
            }
            finally
            {
                ReleasePendingFrames(batch);
            }
        }

        private async Task EnsureStorageAsync(string eventPath, CancellationToken cancellationToken)
        {
            var directory = Path.GetFullPath(eventPath);
            if (string.Equals(_storageDirectory, directory, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await CloseStorageAsync().ConfigureAwait(false);

            Debug.WriteLine($" Frame Persistance Erstellt Verzeichnis {directory}");
            Directory.CreateDirectory(directory);

            var dataPath = Path.Combine(directory, "frames.bin");
            var indexPath = Path.Combine(directory, "frames.idx");

            _dataStream = new FileStream(
                dataPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.Read,
                bufferSize: 64 * 1024,
                FileOptions.Asynchronous | FileOptions.RandomAccess);

            _indexStream = new FileStream(
                indexPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.Read,
                bufferSize: 16 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            _storageDirectory = directory;
            await LoadIndexAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task LoadIndexAsync(CancellationToken cancellationToken)
        {
            if (_dataStream is null || _indexStream is null)
            {
                return;
            }

            lock (_frameIndex)
            {
                _frameIndex.Clear();
                _highestFrameNumber = 0;
            }

            var binLength = _dataStream.Length;
            var validIndexLength = 0L;
            var buffer = new byte[IndexEntrySize];

            _indexStream.Position = 0;

            while (true)
            {
                var bytesRead = 0;
                while (bytesRead < buffer.Length)
                {
                    var count = await _indexStream.ReadAsync(
                        buffer.AsMemory(bytesRead),
                        cancellationToken).ConfigureAwait(false);

                    if (count == 0)
                    {
                        break;
                    }

                    bytesRead += count;
                }

                if (bytesRead == 0)
                {
                    break;
                }

                if (bytesRead != IndexEntrySize)
                {
                    break;
                }

                var frameNumber = BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(0, 4));
                var timestampTicks = BinaryPrimitives.ReadInt64LittleEndian(buffer.AsSpan(4, 8));
                var offset = BinaryPrimitives.ReadInt64LittleEndian(buffer.AsSpan(12, 8));
                var length = BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(20, 4));

                if (offset < 0 || length <= 0 || offset > binLength - length)
                {
                    break;
                }

                lock (_frameIndex)
                {
                    _frameIndex[frameNumber] = new FrameIndexEntry(offset, length, timestampTicks);
                    _highestFrameNumber = Math.Max(_highestFrameNumber, frameNumber);
                }

                validIndexLength += IndexEntrySize;
            }

            if (_indexStream.Length != validIndexLength)
            {
                _indexStream.SetLength(validIndexLength);
                await _indexStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            _indexStream.Position = validIndexLength;
            _dataStream.Position = _dataStream.Length;
        }

        private async Task CloseStorageAsync()
        {
            if (_dataStream is not null)
            {
                await _dataStream.DisposeAsync().ConfigureAwait(false);
                _dataStream = null;
            }

            if (_indexStream is not null)
            {
                await _indexStream.DisposeAsync().ConfigureAwait(false);
                _indexStream = null;
            }

            _storageDirectory = null;

            lock (_frameIndex)
            {
                _frameIndex.Clear();
                _highestFrameNumber = 0;
            }
        }

        private void ReleasePendingFrames(List<FrameModel?> batch)
        {
            for (var i = 0; i < batch.Count; i++)
            {
                if (batch[i] is { } frame)
                {
                    batch[i] = null;
                    ReleaseFrame(frame);
                }
            }
        }

        private void ReleaseFrame(FrameModel frame)
        {
            _frameModelPoolService.ReturnFrameModel(frame);
        }

        private void ThrowIfDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopAsync().GetAwaiter().GetResult();

            _storageGate.Wait();
            try
            {
                CloseStorageAsync().GetAwaiter().GetResult();
            }
            finally
            {
                _storageGate.Release();
                _storageGate.Dispose();
                _lifecycleGate.Dispose();
            }
        }

        private readonly record struct FrameIndexEntry(long Offset, int Length, long TimestampTicks);

        private readonly record struct EncodedFrame(
            int FrameNumber,
            long TimestampTicks,
            byte[] JpegBytes);
    }
}