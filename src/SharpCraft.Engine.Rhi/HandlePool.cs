namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Stores items behind generation-checked slots, so a removed slot is rejected rather than aliasing a newer item.
/// </summary>
/// <typeparam name="T">The pooled item type.</typeparam>
public sealed class HandlePool<T>
{
    private readonly List<(T Item, uint Generation)> _slots = [];
    private readonly Stack<uint> _freeIndices = new();

    /// <summary>
    /// Stores an item, reusing a freed index before growing, and returns its slot.
    /// </summary>
    public PoolSlot Add(T item)
    {
        if (_freeIndices.TryPop(out var index))
        {
            var generation = _slots[(int)index].Generation;
            _slots[(int)index] = (item, generation);
            return new PoolSlot(index, generation);
        }

        _slots.Add((item, 1));
        return new PoolSlot((uint)(_slots.Count - 1), 1);
    }

    /// <summary>
    /// Returns the item in a live slot.
    /// </summary>
    /// <exception cref="StaleHandleException">The slot was removed or never handed out.</exception>
    public T Get(PoolSlot slot)
    {
        EnsureLive(slot);
        return _slots[(int)slot.Index].Item;
    }

    /// <summary>
    /// Removes the item in a live slot, freeing its index and advancing its generation.
    /// </summary>
    /// <exception cref="StaleHandleException">The slot was removed or never handed out.</exception>
    public T Remove(PoolSlot slot)
    {
        var item = Get(slot);
        _slots[(int)slot.Index] = default((T Item, uint Generation)) with { Generation = slot.Generation + 1 };
        _freeIndices.Push(slot.Index);
        return item;
    }

    private void EnsureLive(PoolSlot slot)
    {
        if (slot.Index >= _slots.Count || _slots[(int)slot.Index].Generation != slot.Generation)
        {
            throw new StaleHandleException(slot.Index, slot.Generation);
        }
    }
}
