namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Stores items behind generation-checked slots, so a removed slot is rejected rather than aliasing a newer item.
/// </summary>
/// <typeparam name="T">The pooled item type.</typeparam>
public sealed class HandlePool<T>
{
    private readonly Dictionary<uint, T> _items = [];
    private readonly List<uint> _generations = [];
    private readonly Stack<uint> _freeIndices = new();

    /// <summary>
    /// Stores an item, reusing a freed index before growing, and returns its slot.
    /// </summary>
    public PoolSlot Add(T item)
    {
        if (!_freeIndices.TryPop(out var index))
        {
            index = (uint)_generations.Count;
            _generations.Add(1);
        }

        _items[index] = item;
        return new PoolSlot(index, _generations[(int)index]);
    }

    /// <summary>
    /// Returns the item in a live slot.
    /// </summary>
    /// <exception cref="StaleHandleException">The slot was removed or never handed out.</exception>
    public T Get(PoolSlot slot)
    {
        EnsureLive(slot);
        return _items[slot.Index];
    }

    /// <summary>
    /// Removes the item in a live slot, freeing its index and advancing its generation.
    /// </summary>
    /// <exception cref="StaleHandleException">The slot was removed or never handed out.</exception>
    public T Remove(PoolSlot slot)
    {
        var item = Get(slot);
        _items.Remove(slot.Index);
        _generations[(int)slot.Index]++;
        _freeIndices.Push(slot.Index);
        return item;
    }

    private void EnsureLive(PoolSlot slot)
    {
        if (slot.Index >= _generations.Count || _generations[(int)slot.Index] != slot.Generation)
        {
            throw new StaleHandleException(slot.Index, slot.Generation);
        }
    }
}
