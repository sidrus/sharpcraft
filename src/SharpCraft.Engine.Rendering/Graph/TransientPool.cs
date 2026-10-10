namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Reuses resources across frames by descriptor and destroys those left idle too long.
/// </summary>
public sealed class TransientPool<TDesc, TResource>(Func<TDesc, TResource> create, Action<TResource> destroy, int maxIdleFrames)
    where TDesc : notnull
{
    private readonly List<(TDesc Desc, TResource Resource, long LastUsed)> _idle = [];
    private readonly List<(TDesc Desc, TResource Resource, long LastUsed)> _inUse = [];
    private long _frame;

    /// <summary>
    /// Starts a frame. Resources acquired in the previous frame become idle, and resources idle for more than the limit are destroyed.
    /// </summary>
    public void BeginFrame()
    {
        _frame++;
        _idle.AddRange(_inUse);
        _inUse.Clear();
        foreach (var entry in _idle.Where(IsStale))
        {
            destroy(entry.Resource);
        }

        _idle.RemoveAll(IsStale);
    }

    /// <summary>
    /// Returns an idle resource with an equal descriptor, or creates one.
    /// </summary>
    public TResource Acquire(TDesc desc)
    {
        var index = _idle.FindIndex(entry => EqualityComparer<TDesc>.Default.Equals(entry.Desc, desc));
        var resource = index < 0 ? create(desc) : _idle[index].Resource;
        if (index >= 0)
        {
            _idle.RemoveAt(index);
        }

        _inUse.Add((desc, resource, _frame));
        return resource;
    }

    /// <summary>
    /// Destroys every resource the pool holds.
    /// </summary>
    public void DestroyAll()
    {
        foreach (var entry in _idle.Concat(_inUse))
        {
            destroy(entry.Resource);
        }

        _idle.Clear();
        _inUse.Clear();
    }

    private bool IsStale((TDesc Desc, TResource Resource, long LastUsed) entry) => _frame - entry.LastUsed > maxIdleFrames;
}
