using SharpCraft.Sdk.Jobs;
using SharpCraft.Sdk.Numerics;

namespace SharpCraft.Engine.Universe;

internal sealed class ChunkGenerationJob(World world, IReadOnlyList<Vector2<int>> coords) : IParallelJob
{
    public void Execute(int index) => world.GetOrCreateChunk(coords[index]);
}
