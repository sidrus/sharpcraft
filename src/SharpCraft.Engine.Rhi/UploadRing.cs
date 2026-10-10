using System.Numerics;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Hands out offsets into a persistently mapped upload buffer split into one slice per frame in flight.
/// </summary>
/// <param name="sliceSize">The byte size of each slice.</param>
/// <param name="sliceCount">The number of slices, one per frame in flight.</param>
public sealed class UploadRing(long sliceSize, int sliceCount)
{
    private readonly ulong[] _sliceFences = new ulong[sliceCount];
    private int _slice = -1;
    private long _cursor;

    /// <summary>
    /// Advances to the next slice, records the fence value that frees it again, and resets its cursor.
    /// </summary>
    /// <param name="signalValue">The fence value the queue signals when this frame's work completes.</param>
    /// <param name="completedValue">The fence value the GPU has completed.</param>
    /// <exception cref="UploadSlicePendingException">The next slice's recorded fence value is greater than <paramref name="completedValue"/>.</exception>
    public void BeginFrame(ulong signalValue, ulong completedValue)
    {
        var next = (_slice + 1) % sliceCount;
        if (_sliceFences[next] > completedValue)
        {
            throw new UploadSlicePendingException(next, _sliceFences[next]);
        }

        _slice = next;
        _sliceFences[next] = signalValue;
        _cursor = 0;
    }

    /// <summary>
    /// Returns the bytes an allocation at <paramref name="alignment"/> can still take from the current slice.
    /// </summary>
    /// <param name="alignment">The required offset alignment, a power of two.</param>
    /// <exception cref="ArgumentException"><paramref name="alignment"/> is not a power of two.</exception>
    public long MeasureSpace(int alignment) => Math.Max(sliceSize - AlignCursor(alignment), 0);

    /// <summary>
    /// Reserves bytes in the current slice and returns their absolute offset in the ring.
    /// </summary>
    /// <param name="size">The byte count.</param>
    /// <param name="alignment">The required offset alignment, a power of two.</param>
    /// <exception cref="InvalidOperationException"><see cref="BeginFrame"/> has not run.</exception>
    /// <exception cref="ArgumentException"><paramref name="alignment"/> is not a power of two.</exception>
    /// <exception cref="UploadRingExhaustedException">The current slice lacks room.</exception>
    public long Allocate(int size, int alignment)
    {
        if (_slice < 0)
        {
            throw new InvalidOperationException("BeginFrame must run before the first upload allocation.");
        }

        var aligned = AlignCursor(alignment);
        var available = Math.Max(sliceSize - aligned, 0);
        if (size > available)
        {
            throw new UploadRingExhaustedException(size, available);
        }

        _cursor = aligned + size;
        return _slice * sliceSize + aligned;
    }

    private long AlignCursor(int alignment)
    {
        if (!BitOperations.IsPow2(alignment))
        {
            throw new ArgumentException($"Alignment {alignment} is not a power of two.", nameof(alignment));
        }

        return (_cursor + alignment - 1) & ~((long)alignment - 1);
    }
}
