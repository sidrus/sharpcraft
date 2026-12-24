using SharpCraft.Sdk.Universe;

namespace SharpCraft.TestSupport.Universe;

/// <summary>
/// Leaves every chunk as air, so a test's own blocks are the only ones in the world.
/// </summary>
public sealed class EmptyWorldGenerator : IWorldGenerator
{
    public void GenerateChunk(IChunkData chunk, long seed)
    {
    }
}