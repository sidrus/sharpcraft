using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Compiles a render graph description into culled passes, barrier batches, and transient lifetimes.
/// </summary>
public static class RenderGraphCompiler
{
    /// <summary>
    /// Compiles a graph description. The function is pure and has no GPU dependency.
    /// </summary>
    public static CompiledGraph Compile(GraphDescription description)
    {
        var survivors = PassCulling.FindSurvivors(description)
            .Select(index => description.Passes[index])
            .ToList();
        var tracker = new ResourceStateTracker(description);
        var passes = new List<CompiledPass>();

        foreach (var pass in survivors)
        {
            passes.Add(new CompiledPass(pass.Name, tracker.Transition(pass), FindAttachments(description, pass), pass.Execute));
        }

        var end = tracker.Finish();
        return new CompiledGraph(
            passes,
            end.Barriers,
            TransientLifetimes.FindTextures(description, survivors),
            TransientLifetimes.FindBuffers(description, survivors),
            end.Textures,
            end.Buffers);
    }

    private static PassAttachments? FindAttachments(GraphDescription description, GraphPass pass) =>
        (pass.Colors, pass.Depth) switch
        {
            ([var first, ..], _) => new PassAttachments(pass.Colors, pass.Depth, CalculateMipSize(description.Textures[first.Texture].Desc, first.MipLevel)),
            (_, { } depth) => new PassAttachments(pass.Colors, depth, CalculateMipSize(description.Textures[depth.Texture].Desc, 0)),
            _ => null
        };

    /// <summary>
    /// Returns the size of one mip of a texture, halving each axis per mip with a floor of 1.
    /// </summary>
    internal static Extent2D CalculateMipSize(TextureDesc desc, int mip) => new(Math.Max(1, desc.Width >> mip), Math.Max(1, desc.Height >> mip));
}
