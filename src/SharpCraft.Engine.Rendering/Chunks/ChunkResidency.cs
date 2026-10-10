namespace SharpCraft.Engine.Rendering.Chunks;

/// <summary>
/// Tracks the GPU data held for each chunk.
/// </summary>
/// <typeparam name="T">The per-chunk GPU data.</typeparam>
public sealed class ChunkResidency<T> where T : class
{
    private readonly Dictionary<IChunk, T> _values = [];

    /// <summary>
    /// The data of every resident chunk.
    /// </summary>
    public IReadOnlyCollection<T> Values => _values.Values;

    /// <summary>
    /// Stores the chunk's data.
    /// </summary>
    /// <param name="chunk">The chunk.</param>
    /// <param name="value">The chunk's new data.</param>
    /// <returns>The data it replaced, or <see langword="null"/> when the chunk had none.</returns>
    public T? Set(IChunk chunk, T value)
    {
        var replaced = _values.GetValueOrDefault(chunk);
        _values[chunk] = value;
        return replaced;
    }

    /// <summary>
    /// Removes the chunk's data.
    /// </summary>
    /// <param name="chunk">The chunk.</param>
    /// <returns>The removed data, or <see langword="null"/> when the chunk had none.</returns>
    public T? Remove(IChunk chunk) => _values.Remove(chunk, out var removed) ? removed : null;

    /// <summary>
    /// Removes the data of every chunk that is not loaded.
    /// </summary>
    /// <param name="loadedChunks">The chunks that stay resident.</param>
    /// <returns>The removed data.</returns>
    public IReadOnlyList<T> Retain(IEnumerable<IChunk> loadedChunks)
    {
        var loaded = loadedChunks.ToHashSet();
        var unloaded = _values
            .Where(entry => !loaded.Contains(entry.Key))
            .ToList();
        foreach (var entry in unloaded)
        {
            _values.Remove(entry.Key);
        }

        return unloaded
            .Select(entry => entry.Value)
            .ToList();
    }
}
