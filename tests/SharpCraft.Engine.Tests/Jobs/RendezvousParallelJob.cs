using SharpCraft.Sdk.Jobs;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Tests.Jobs;

/// <summary>
/// Blocks each index until every participant has arrived, so the batch can only finish when its indices run concurrently.
/// </summary>
public sealed class RendezvousParallelJob(int participants) : IParallelJob
{
    private static readonly TimeSpan _arrivalTimeout = TimeSpan.FromSeconds(10);

    private readonly Barrier _barrier = new(participants);
    private readonly ConcurrentDictionary<int, int> _threads = [];

    public int ThreadCount => _threads.Count;

    public void Execute(int index)
    {
        _threads.TryAdd(Environment.CurrentManagedThreadId, index);
        if (!_barrier.SignalAndWait(_arrivalTimeout))
        {
            throw new TimeoutException();
        }
    }
}
