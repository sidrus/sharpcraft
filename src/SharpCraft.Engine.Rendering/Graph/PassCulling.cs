namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Validates declaration order and finds the passes whose writes reach an import or a side-effect pass.
/// </summary>
internal sealed class PassCulling
{
    private readonly GraphDescription _description;
    private readonly int?[][] _textureWriters;
    private readonly int?[] _bufferWriters;
    private readonly List<HashSet<int>> _producers = [];
    private readonly List<int> _roots = [];

    private PassCulling(GraphDescription description)
    {
        _description = description;
        _textureWriters = description.Textures
            .Select(texture => new int?[GraphAccess.CountSubresources(texture.Desc)])
            .ToArray();
        _bufferWriters = new int?[description.Buffers.Count];
    }

    /// <summary>
    /// Returns the indices of the surviving passes in declaration order.
    /// </summary>
    public static IReadOnlyList<int> FindSurvivors(GraphDescription description) => new PassCulling(description).Run();

    private List<int> Run()
    {
        for (var index = 0; index < _description.Passes.Count; index++)
        {
            var pass = _description.Passes[index];
            var dependencies = new HashSet<int>();
            var writesTextureImport = CollectTextureDependencies(pass, dependencies);
            var writesBufferImport = CollectBufferDependencies(pass, dependencies);
            RecordWrites(pass, index);
            _producers.Add(dependencies);

            if (pass.HasSideEffects || writesTextureImport || writesBufferImport)
            {
                _roots.Add(index);
            }
        }

        return MarkLive();
    }

    private bool CollectTextureDependencies(GraphPass pass, HashSet<int> dependencies)
    {
        var used = new HashSet<(int Texture, int Subresource)>();
        var writesImport = false;

        foreach (var use in pass.Textures)
        {
            var texture = _description.Textures[use.Texture.Index];
            var isWrite = GraphAccess.IsWrite(use.Access.Access);
            writesImport |= isWrite && texture.Import is not null;

            foreach (var subresource in GraphAccess.ListSubresources(use.Texture, texture.Desc))
            {
                var flat = GraphAccess.ToSubresourceIndex(subresource, texture.Desc);
                if (!used.Add((use.Texture.Index, flat)))
                {
                    throw new InvalidOperationException($"Pass '{pass.Name}' uses mip {subresource.Mip} of layer {subresource.Layer} of '{texture.Name}' more than once.");
                }

                var writer = _textureWriters[use.Texture.Index][flat];

                if (!isWrite && writer is null && texture.Import is null)
                {
                    throw new UnwrittenResourceException(pass.Name, texture.Name);
                }

                if (writer is int producer && GraphAccess.KeepsContents(pass, use))
                {
                    dependencies.Add(producer);
                }
            }
        }

        return writesImport;
    }

    private bool CollectBufferDependencies(GraphPass pass, HashSet<int> dependencies)
    {
        var used = new HashSet<int>();
        var writesImport = false;

        foreach (var use in pass.Buffers)
        {
            var buffer = _description.Buffers[use.Buffer.Index];
            var isWrite = GraphAccess.IsWrite(use.Access.Access);
            writesImport |= isWrite && buffer.Import is not null;

            if (!used.Add(use.Buffer.Index))
            {
                throw new InvalidOperationException($"Pass '{pass.Name}' uses '{buffer.Name}' more than once.");
            }

            var writer = _bufferWriters[use.Buffer.Index];

            if (!isWrite && writer is null && buffer.Import is null)
            {
                throw new UnwrittenResourceException(pass.Name, buffer.Name);
            }

            if (writer is int producer)
            {
                dependencies.Add(producer);
            }
        }

        return writesImport;
    }

    private void RecordWrites(GraphPass pass, int index)
    {
        foreach (var use in pass.Textures.Where(use => GraphAccess.IsWrite(use.Access.Access)))
        {
            var desc = _description.Textures[use.Texture.Index].Desc;
            foreach (var subresource in GraphAccess.ListSubresources(use.Texture, desc))
            {
                _textureWriters[use.Texture.Index][GraphAccess.ToSubresourceIndex(subresource, desc)] = index;
            }
        }

        foreach (var use in pass.Buffers.Where(use => GraphAccess.IsWrite(use.Access.Access)))
        {
            _bufferWriters[use.Buffer.Index] = index;
        }
    }

    private List<int> MarkLive()
    {
        var live = new bool[_producers.Count];
        var pending = new Stack<int>(_roots);

        while (pending.TryPop(out var index))
        {
            if (live[index])
            {
                continue;
            }

            live[index] = true;

            foreach (var producer in _producers[index])
            {
                pending.Push(producer);
            }
        }

        return Enumerable.Range(0, _producers.Count)
            .Where(index => live[index])
            .ToList();
    }
}
