namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Hands out indices of a fixed-size descriptor heap.
/// </summary>
/// <param name="capacity">The heap's descriptor count.</param>
public sealed class DescriptorAllocator(int capacity)
{
    private readonly Stack<BindlessIndex> _freed = new();
    private readonly HashSet<BindlessIndex> _allocated = [];
    private uint _untouched;

    /// <summary>
    /// Returns a free heap index, reusing the most recently freed index before any untouched one.
    /// </summary>
    /// <exception cref="DescriptorHeapExhaustedException">Every index is allocated.</exception>
    public BindlessIndex Allocate()
    {
        if (!_freed.TryPop(out var index))
        {
            if (_untouched >= capacity)
            {
                throw new DescriptorHeapExhaustedException(capacity);
            }

            index = new BindlessIndex(_untouched++);
        }

        _allocated.Add(index);
        return index;
    }

    /// <summary>
    /// Returns an allocated index to the heap.
    /// </summary>
    /// <exception cref="InvalidOperationException">The index is not allocated.</exception>
    public void Free(BindlessIndex index)
    {
        if (!_allocated.Remove(index))
        {
            throw new InvalidOperationException($"Descriptor {index.Value} is not allocated.");
        }

        _freed.Push(index);
    }
}
