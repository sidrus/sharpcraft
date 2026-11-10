using SharpCraft.Sdk.Blocks;

namespace SharpCraft.Engine.Universe;

internal sealed class ChunkMeshScratch
{
    [ThreadStatic]
    private static ChunkMeshScratch? _current;

    public static ChunkMeshScratch Current => _current ??= new ChunkMeshScratch();

    public Block[,,] Blocks { get; } = new Block[Chunk.Size, Chunk.Height, Chunk.Size];

    public List<float> OpaqueVertices { get; } = [];

    public List<uint> OpaqueIndices { get; } = [];

    public List<float> TransparentVertices { get; } = [];

    public List<uint> TransparentIndices { get; } = [];
}
