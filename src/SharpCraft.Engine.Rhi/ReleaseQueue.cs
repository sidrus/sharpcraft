namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Holds released resources until the GPU passes the fence value they were released at.
/// </summary>
/// <typeparam name="T">The released item type.</typeparam>
public sealed class ReleaseQueue<T>
{
    private readonly List<(T Item, ulong FenceValue)> _pending = [];

    /// <summary>
    /// Holds an item until the GPU completes <paramref name="fenceValue"/>.
    /// </summary>
    public void Enqueue(T item, ulong fenceValue)
    {
        _pending.Add((item, fenceValue));
    }

    /// <summary>
    /// Removes and returns, in enqueue order, every item whose fence value is at most <paramref name="completedFenceValue"/>.
    /// </summary>
    public IReadOnlyList<T> Retire(ulong completedFenceValue)
    {
        bool IsComplete((T Item, ulong FenceValue) entry) => entry.FenceValue <= completedFenceValue;

        var retired = _pending
            .Where(IsComplete)
            .Select(entry => entry.Item)
            .ToList();
        _pending.RemoveAll(IsComplete);
        return retired;
    }
}
