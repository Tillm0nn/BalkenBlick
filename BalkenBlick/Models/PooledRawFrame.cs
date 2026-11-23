using System;
using System.Buffers;
using System.Threading;

namespace BalkenBlick.Models;

public sealed class PooledRawFrame
{
    private byte[]? _buffer;
    private int _isReturned;

    public PooledRawFrame(int minimumLength, long timestampTicks = 0)
    {
        if (minimumLength < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumLength));

        _buffer = ArrayPool<byte>.Shared.Rent(minimumLength);
        Capacity = _buffer.Length;
        Length = 0;
        TimestampTicks = timestampTicks;
    }

    public byte[] Buffer => _buffer ?? throw new ObjectDisposedException(nameof(PooledRawFrame));

    public int Capacity { get; }

    public int Length { get; set; }

    public long TimestampTicks { get; set; }

    public Span<byte> WrittenSpan => Buffer.AsSpan(0, Length);

    public ReadOnlySpan<byte> WrittenReadOnlySpan => Buffer.AsSpan(0, Length);

    public void Reset(long timestampTicks = 0)
    {
        Length = 0;
        TimestampTicks = timestampTicks;
        Interlocked.Exchange(ref _isReturned, 0);
    }

    public void ReturnToPool()
    {
        if (Interlocked.Exchange(ref _isReturned, 1) != 0)
            return;

        byte[]? bufferToReturn = Interlocked.Exchange(ref _buffer, null);
        if (bufferToReturn is not null)
        {
            ArrayPool<byte>.Shared.Return(bufferToReturn, clearArray: false);
        }
    }
}