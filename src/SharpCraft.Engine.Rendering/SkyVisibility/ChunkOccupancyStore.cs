using Microsoft.Extensions.Logging;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// Builds chunk occupancies on background tasks and hands out the newest finished build of each chunk.
/// </summary>
/// <param name="logger">Logs builds that throw.</param>
public sealed partial class ChunkOccupancyStore(ILogger<ChunkOccupancyStore> logger)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<IChunk, int> _running = [];
    private readonly Dictionary<IChunk, long> _newestFinished = [];
    private readonly Dictionary<IChunk, ChunkOccupancy> _completed = [];
    private long _sequence;
    private int _pendingCount;

    /// <summary>
    /// The number of builds not yet finished.
    /// </summary>
    public int PendingCount
    {
        get
        {
            lock (_lock)
            {
                return _pendingCount;
            }
        }
    }

    /// <summary>
    /// Starts one background build per chunk, each stamped with an increasing sequence number.
    /// </summary>
    public void Enqueue(IEnumerable<IChunk> chunks)
    {
        foreach (var chunk in chunks)
        {
            long sequence;
            lock (_lock)
            {
                sequence = ++_sequence;
                _running[chunk] = _running.GetValueOrDefault(chunk) + 1;
                _pendingCount++;
            }

            Task.Run(() => RunBuild(chunk, sequence));
        }
    }

    /// <summary>
    /// Returns the occupancies finished since the previous call, at most one per chunk, from that chunk's newest finished build.
    /// </summary>
    public IReadOnlyList<ChunkOccupancy> TakeCompleted()
    {
        lock (_lock)
        {
            var completed = _completed.Values.ToList();
            _completed.Clear();
            return completed;
        }
    }

    private void RunBuild(IChunk chunk, long sequence)
    {
        ChunkOccupancy? occupancy = null;
        try
        {
            occupancy = ChunkOccupancy.Build(chunk);
        }
        catch (Exception exception)
        {
            LogBuildFailed(chunk.X, chunk.Z, exception);
        }

        lock (_lock)
        {
            if (occupancy is not null && sequence > _newestFinished.GetValueOrDefault(chunk))
            {
                _newestFinished[chunk] = sequence;
                _completed[chunk] = occupancy;
            }

            Finish(chunk);
        }
    }

    private void Finish(IChunk chunk)
    {
        _pendingCount--;
        var running = _running[chunk] - 1;
        if (running > 0)
        {
            _running[chunk] = running;
            return;
        }

        _running.Remove(chunk);
        _newestFinished.Remove(chunk);
    }
}
