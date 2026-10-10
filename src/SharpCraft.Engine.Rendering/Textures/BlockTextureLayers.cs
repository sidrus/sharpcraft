namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Resolves per-face texture array layers for a block id, encoded into the vertex u as <c>2 * layer + u</c>.
/// </summary>
public sealed class BlockTextureLayers(IReadOnlyDictionary<ResourceLocation, int> layers, IBlockRegistry blocks)
{
    /// <summary>
    /// Writes the 4 UV corners (8 floats) of the given block face into <paramref name="uvs"/>, or zeros when the
    /// block or its material is unknown.
    /// </summary>
    public void ResolveUvs(ushort blockId, Direction direction, Span<float> uvs)
    {
        var block = blocks.GetById(blockId);
        var material = direction switch
        {
            Direction.Up => block?.MaterialTop ?? block?.MaterialSides,
            Direction.Down => block?.MaterialBottom ?? block?.MaterialSides,
            _ => block?.MaterialSides
        };

        if (material is not { } location || !layers.TryGetValue(location, out var layer))
        {
            uvs.Clear();
            return;
        }

        var left = 2f * layer;
        uvs[0] = left;
        uvs[1] = 1f;
        uvs[2] = left + 1f;
        uvs[3] = 1f;
        uvs[4] = left + 1f;
        uvs[5] = 0f;
        uvs[6] = left;
        uvs[7] = 0f;
    }
}
