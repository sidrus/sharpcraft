using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Tracks every texture mip and buffer across the surviving passes and derives the barriers between them.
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
            .Select(texture => Enumerable.Repeat(InitialState(texture.Import), texture.Desc.MipLevels).ToArray())
            .ToArray();
        _buffers = description.Buffers
            .Select(buffer => buffer.Import is null ? SubresourceTransitions.Transient : SubresourceTransitions.Imported(ToTextureAccess(buffer.Import.Initial)))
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
    public GraphEnd Finish() => new(new GraphBarriers([], []), [], []);

    private List<GraphTextureBarrier> TransitionTexture(GraphTextureUse use, Func<SubresourceState, TextureAccess, StateChange> rule)
    {
        var index = use.Texture.Index;
        var mips = _textures[index];
        var barriers = new List<GraphTextureBarrier>();

        foreach (var mip in GraphAccess.MipLevels(use.Texture, _description.Textures[index].Desc))
        {
            var change = rule(mips[mip], use.Access);
            mips[mip] = change.Next;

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
                new SubresourceRange(mip, 1),
                before.Layout == TextureLayout.Undefined);

            if (barriers.Count > 0 && Extends(barriers[^1], barrier))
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

    private static bool Extends(GraphTextureBarrier previous, GraphTextureBarrier next) =>
        previous.Range.FirstMip + previous.Range.MipCount == next.Range.FirstMip
        && previous with { Range = next.Range } == next;

    private static SubresourceState InitialState(TextureImport? import) =>
        import is null ? SubresourceTransitions.Transient : SubresourceTransitions.Imported(import.Initial);

    private static TextureAccess ToTextureAccess(BufferAccess access) => new(access.Sync, access.Access, TextureLayout.Undefined);
}
