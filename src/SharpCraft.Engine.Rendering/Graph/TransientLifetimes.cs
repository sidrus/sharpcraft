namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Finds the first and last surviving pass that uses each transient.
/// </summary>
internal static class TransientLifetimes
{
    /// <summary>
    /// Lists the transient textures the passes use, in graph order.
    /// </summary>
    public static IReadOnlyList<TransientTexture> FindTextures(GraphDescription description, IReadOnlyList<GraphPass> passes) =>
        FindUses(passes, pass => pass.Textures.Select(use => use.Texture.Index))
            .Where(lifetime => description.Textures[lifetime.Resource].Import is null)
            .Select(lifetime => new TransientTexture(
                lifetime.Resource,
                description.Textures[lifetime.Resource].Name,
                description.Textures[lifetime.Resource].Desc,
                lifetime.FirstPass,
                lifetime.LastPass))
            .ToList();

    /// <summary>
    /// Lists the transient buffers the passes use, in graph order.
    /// </summary>
    public static IReadOnlyList<TransientBuffer> FindBuffers(GraphDescription description, IReadOnlyList<GraphPass> passes) =>
        FindUses(passes, pass => pass.Buffers.Select(use => use.Buffer.Index))
            .Where(lifetime => description.Buffers[lifetime.Resource].Import is null)
            .Select(lifetime => new TransientBuffer(
                lifetime.Resource,
                description.Buffers[lifetime.Resource].Name,
                description.Buffers[lifetime.Resource].Desc,
                lifetime.FirstPass,
                lifetime.LastPass))
            .ToList();

    private static IEnumerable<(int Resource, int FirstPass, int LastPass)> FindUses(IReadOnlyList<GraphPass> passes, Func<GraphPass, IEnumerable<int>> resources) =>
        passes
            .SelectMany((pass, index) => resources(pass).Select(resource => (Resource: resource, Pass: index)))
            .GroupBy(use => use.Resource)
            .OrderBy(group => group.Key)
            .Select(group => (group.Key, group.Min(use => use.Pass), group.Max(use => use.Pass)));
}
