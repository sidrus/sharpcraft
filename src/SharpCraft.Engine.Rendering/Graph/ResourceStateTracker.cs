using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Tracks every texture subresource and buffer across the surviving passes and derives the barriers between them.
/// </summary>
internal sealed class ResourceStateTracker
{
    private readonly GraphDescription _description;
    private readonly SubresourceState[][] _textures;
    private readonly SubresourceState[] _buffers;
    private readonly TextureAccess[] _lastTextureUses;

    /// <summary>
    /// Starts every transient as undefined and every import in its initial state.
    /// </summary>
    public ResourceStateTracker(GraphDescription description)
    {
        _description = description;
        _textures = description.Textures
            .Select(texture => Enumerable.Repeat(CreateInitialState(texture.Import), GraphAccess.CountSubresources(texture.Desc)).ToArray())
            .ToArray();
        _buffers = description.Buffers
            .Select(buffer => buffer.Import is null ? SubresourceTransitions.Transient : SubresourceTransitions.CreateImportedState(ToTextureAccess(buffer.Import.Initial)))
            .ToArray();
        _lastTextureUses = description.Textures
            .Select(texture => texture.Import?.Initial ?? default)
            .ToArray();
    }

    /// <summary>
    /// Moves every resource the pass uses into its declared state and returns the barriers that takes.
    /// </summary>
    public GraphBarriers Transition(GraphPass pass)
    {
        var textures = new List<GraphTextureBarrier>();
        var buffers = new List<GraphBufferBarrier>();

        foreach (var use in pass.Textures)
        {
            _lastTextureUses[use.Texture.Index] = use.Access;
            textures.AddRange(TransitionTexture(use, SubresourceTransitions.Apply));
        }

        foreach (var use in pass.Buffers)
        {
            buffers.AddRange(TransitionBuffer(use, SubresourceTransitions.Apply));
        }

        return new GraphBarriers(textures, buffers);
    }

    /// <summary>
    /// Brings every import into its final state, or into one common state when it has none.
    /// </summary>
    public GraphEnd Finish()
    {
        var textureBarriers = new List<GraphTextureBarrier>();
        var textureEnds = new List<TextureEndState>();
        var bufferBarriers = new List<GraphBufferBarrier>();
        var bufferEnds = new List<BufferEndState>();

        for (var index = 0; index < _textures.Length; index++)
        {
            if (_description.Textures[index].Import is not { } import)
            {
                continue;
            }

            var whole = new TextureRef(index, TextureRef.AllMips, TextureRef.AllLayers);

            if (import.Final is { } final)
            {
                textureBarriers.AddRange(TransitionTexture(new GraphTextureUse(whole, final), SubresourceTransitions.ApplyFinal));
                continue;
            }

            var states = _textures[index]
                .Select(SubresourceTransitions.ResolveCurrentAccess)
                .Distinct()
                .ToList();

            if (states.Count == 1)
            {
                textureEnds.Add(new TextureEndState(index, states[0]));
                continue;
            }

            var lastUse = _lastTextureUses[index];
            textureBarriers.AddRange(TransitionTexture(new GraphTextureUse(whole, lastUse), SubresourceTransitions.ApplyFinal));
            textureEnds.Add(new TextureEndState(index, lastUse));
        }

        for (var index = 0; index < _buffers.Length; index++)
        {
            if (_description.Buffers[index].Import is not { } import)
            {
                continue;
            }

            if (import.Final is { } final)
            {
                bufferBarriers.AddRange(TransitionBuffer(new GraphBufferUse(new BufferRef(index), final), SubresourceTransitions.ApplyFinal));
                continue;
            }

            var current = SubresourceTransitions.ResolveCurrentAccess(_buffers[index]);
            bufferEnds.Add(new BufferEndState(index, new BufferAccess(current.Sync, current.Access)));
        }

        return new GraphEnd(new GraphBarriers(textureBarriers, bufferBarriers), textureEnds, bufferEnds);
    }

    private List<GraphTextureBarrier> TransitionTexture(GraphTextureUse use, Func<SubresourceState, TextureAccess, StateChange> rule)
    {
        var desc = _description.Textures[use.Texture.Index].Desc;
        var barriers = new List<GraphTextureBarrier>();

        foreach (var layer in GraphAccess.ListLayers(use.Texture, desc))
        {
            foreach (var run in TransitionLayer(use, layer, rule))
            {
                var previous = barriers.FindIndex(barrier => ExtendsLayers(barrier, run));
                if (previous < 0)
                {
                    barriers.Add(run);
                    continue;
                }

                var range = barriers[previous].Range;
                barriers[previous] = barriers[previous] with { Range = range with { LayerCount = range.LayerCount + 1 } };
            }
        }

        return barriers;
    }

    private List<GraphTextureBarrier> TransitionLayer(GraphTextureUse use, int layer, Func<SubresourceState, TextureAccess, StateChange> rule)
    {
        var index = use.Texture.Index;
        var desc = _description.Textures[index].Desc;
        var subresources = _textures[index];
        var barriers = new List<GraphTextureBarrier>();

        foreach (var mip in GraphAccess.ListMipLevels(use.Texture, desc))
        {
            var flat = GraphAccess.ToSubresourceIndex(new Subresource(mip, layer), desc);
            var change = rule(subresources[flat], use.Access);
            subresources[flat] = change.Next;

            if (change.Before is not { } before)
            {
                continue;
            }

            var barrier = new GraphTextureBarrier(
                index,
                before.Sync,
                use.Access.Sync,
                before.Access,
                use.Access.Access,
                before.Layout,
                use.Access.Layout,
                new SubresourceRange(mip, 1, layer, 1),
                before.Layout == TextureLayout.Undefined);

            if (barriers.Count > 0 && ExtendsMips(barriers[^1], barrier))
            {
                var previous = barriers[^1];
                barriers[^1] = previous with { Range = previous.Range with { MipCount = previous.Range.MipCount + 1 } };
                continue;
            }

            barriers.Add(barrier);
        }

        return barriers;
    }

    private IEnumerable<GraphBufferBarrier> TransitionBuffer(GraphBufferUse use, Func<SubresourceState, TextureAccess, StateChange> rule)
    {
        var index = use.Buffer.Index;
        var change = rule(_buffers[index], ToTextureAccess(use.Access));
        _buffers[index] = change.Next;

        if (change.Before is not { } before || SubresourceTransitions.IsEmpty(before))
        {
            return [];
        }

        return [new GraphBufferBarrier(index, before.Sync, use.Access.Sync, before.Access, use.Access.Access)];
    }

    private static bool ExtendsMips(GraphTextureBarrier previous, GraphTextureBarrier next) =>
        previous.Range.FirstMip + previous.Range.MipCount == next.Range.FirstMip
        && previous with { Range = next.Range } == next;

    private static bool ExtendsLayers(GraphTextureBarrier previous, GraphTextureBarrier next) =>
        previous.Range.FirstLayer + previous.Range.LayerCount == next.Range.FirstLayer
        && previous.Range.FirstMip == next.Range.FirstMip
        && previous.Range.MipCount == next.Range.MipCount
        && previous with { Range = next.Range } == next;

    private static SubresourceState CreateInitialState(TextureImport? import) =>
        import is null ? SubresourceTransitions.Transient : SubresourceTransitions.CreateImportedState(import.Initial);

    private static TextureAccess ToTextureAccess(BufferAccess access) => new(access.Sync, access.Access, TextureLayout.Undefined);
}
