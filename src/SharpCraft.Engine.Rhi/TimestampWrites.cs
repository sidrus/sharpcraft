using System.Collections;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Tracks which timestamp slots one frame wrote, so a backend reads back only those slots.
/// </summary>
public sealed class TimestampWrites
{
    private const int FullWidth = 64;

    private readonly BitArray _written = new(TimestampQueries.Capacity);

    /// <summary>
    /// Marks a slot as written.
    /// </summary>
    /// <param name="index">The slot, in [0, <see cref="TimestampQueries.Capacity"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">The slot is outside the capacity.</exception>
    public void Add(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, TimestampQueries.Capacity);
        _written[index] = true;
    }

    /// <summary>
    /// Forgets every written slot.
    /// </summary>
    public void Clear() => _written.SetAll(false);

    /// <summary>
    /// Returns the written slots as ascending contiguous runs.
    /// </summary>
    public IReadOnlyList<QueryRange> FindRuns()
    {
        var runs = new List<QueryRange>();
        var index = 0;
        while (index < TimestampQueries.Capacity)
        {
            if (!_written[index])
            {
                index++;
                continue;
            }

            var first = index;
            while (index < TimestampQueries.Capacity && _written[index])
            {
                index++;
            }

            runs.Add(new QueryRange(first, index - first));
        }

        return runs;
    }

    /// <summary>
    /// Returns <see cref="TimestampQueries.Capacity"/> ticks, each written slot's value masked to its valid bits and 0 for every other slot.
    /// </summary>
    /// <param name="values">The raw values indexed by slot, which may hold garbage at unwritten slots.</param>
    /// <param name="validBits">The number of low bits the queue writes, from 1 to 64.</param>
    public ulong[] Collect(ReadOnlySpan<ulong> values, int validBits)
    {
        var mask = validBits >= FullWidth ? ulong.MaxValue : (1UL << validBits) - 1;
        var ticks = new ulong[TimestampQueries.Capacity];
        for (var index = 0; index < TimestampQueries.Capacity; index++)
        {
            if (_written[index])
            {
                ticks[index] = values[index] & mask;
            }
        }

        return ticks;
    }
}
