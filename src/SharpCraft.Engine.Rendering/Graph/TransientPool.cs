using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Reuses resources across frames by descriptor and destroys those left idle too long.
/// </summary>
public sealed class TransientPool<TDesc, TResource>(Func<TDesc, TResource> create, Action<TResource> destroy, int maxIdleFrames)
    where TDesc : notnull
{
    private readonly Dictionary<TDesc, List<(TResource Resource, long LastUsed)>> _idle = [];
    private readonly List<(TDesc Desc, TResource Resource)> _inUse = [];
    private long _frame;

    /// <summary>
    /// Starts a frame. Resources acquired in the previous frame become idle, and resources idle for more than the limit are destroyed.
    /// </summary>
    public void BeginFrame()
    {
        foreach (var (desc, resource) in _inUse)
        {
            (CollectionsMarshal.GetValueRefOrAddDefault(_idle, desc, out _) ??= []).Add((resource, _frame));
        }

        _inUse.Clear();
        _frame++;
        foreach (var idle in _idle.Values)
        {
            DestroyStale(idle);
        }
    }

    /// <summary>
    /// Returns the most recently used idle resource with an equal descriptor, or creates one.
    /// </summary>
    public TResource Acquire(TDesc desc)
    {
        var resource = _idle.TryGetValue(desc, out var idle) && idle.Count > 0 ? TakeLast(idle) : create(desc);
        _inUse.Add((desc, resource));
        return resource;
    }

    /// <summary>
    /// Destroys every resource the pool holds.
    /// </summary>
    public void DestroyAll()
    {
        foreach (var idle in _idle.Values)
        {
            foreach (var (resource, _) in idle)
            {
                destroy(resource);
            }
        }

        foreach (var (_, resource) in _inUse)
        {
            destroy(resource);
        }

        _idle.Clear();
        _inUse.Clear();
    }

    private static TResource TakeLast(List<(TResource Resource, long LastUsed)> idle)
    {
        var resource = idle[^1].Resource;
        idle.RemoveAt(idle.Count - 1);
        return resource;
    }

    private void DestroyStale(List<(TResource Resource, long LastUsed)> idle)
    {
        for (var index = idle.Count - 1; index >= 0; index--)
        {
            if (_frame - idle[index].LastUsed > maxIdleFrames)
            {
                destroy(idle[index].Resource);
                idle.RemoveAt(index);
            }
        }
    }
}
