using NSubstitute;
using SharpCraft.Sdk.Jobs;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.SkyVisibility;

/// <summary>
/// A real <see cref="World"/> with an opaque solid block and a transparent fluid block, for building chunk occupancies.
/// </summary>
public sealed class OccupancyWorld : IDisposable
{
    /// <summary>
    /// The opaque solid block.
    /// </summary>
    public static readonly ResourceLocation Stone = new("test", "stone");

    /// <summary>
    /// The transparent fluid block.
    /// </summary>
    public static readonly ResourceLocation Water = new("test", "water");

    private readonly World _world;

    /// <summary>
    /// Creates an empty world with both blocks registered.
    /// </summary>
    public OccupancyWorld()
    {
        var blocks = new BlockRegistry();
        blocks.Register(Stone, new BlockDefinition(Stone, "Stone"));
        blocks.Register(Water, new BlockDefinition(Water, "Water", BlockFlags.Transparent | BlockFlags.Fluid));
        _world = new World(Substitute.For<IWorldGenerator>(), 0, blocks, Substitute.For<IJobScheduler>());
    }

    /// <summary>
    /// Places <paramref name="block"/> at the world position and returns the chunk holding it.
    /// </summary>
    public Chunk PlaceBlock(GridPosition position, ResourceLocation block)
    {
        _world.SetBlock(position.X, position.Y, position.Z, block);
        return _world.GetOrCreateChunk(new Vector2<int>(ChunkCoords.ToChunk(position.X), ChunkCoords.ToChunk(position.Z)));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var chunk in _world.GetLoadedChunks())
        {
            chunk.Dispose();
        }
    }
}
