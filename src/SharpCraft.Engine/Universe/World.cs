using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Jobs;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using System.Collections.Concurrent;
using System.Numerics;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// Represents the game world, containing all chunks and entities.
/// </summary>
public sealed class World(IWorldGenerator generator, long seed, IBlockRegistry blockRegistry, IJobScheduler jobs) : ICollisionProvider, IWorld
{
    private static readonly ResourceLocation _air = new("sharpcraft", "air");

    private readonly ConcurrentDictionary<Vector2<int>, Chunk> _chunks = new();

    /// <summary>
    /// Occurs after an edit replaces the block at a position. Terrain generation doesn't raise it.
    /// </summary>
    public event Action<BlockTransition>? BlockChanged;

    /// <summary>
    /// Gets the current size of the world (render distance).
    /// </summary>
    public int Size
    {
        get; private set;
    }

    /// <summary>
    /// Gets the horizontal size of a chunk.
    /// </summary>
    public static int ChunkSize => Chunk.Size;

    /// <summary>
    /// Generates the world around a center point as background jobs, nearest chunks first.
    /// </summary>
    /// <param name="bounds">The number of chunks to generate in each direction from the center.</param>
    /// <param name="center">The center point in world space. Defaults to Zero.</param>
    /// <returns>A task that completes when every chunk in range exists.</returns>
    public Task GenerateAsync(int bounds, Vector3? center = null)
    {
        Size = bounds;
        var coords = GetCoordsInRange(center ?? Vector3.Zero, bounds);
        return jobs.ScheduleParallel(new ChunkGenerationJob(this, coords), coords.Count);
    }

    private static List<Vector2<int>> GetCoordsInRange(Vector3 center, int bounds)
    {
        var centerChunkX = ChunkCoords.ToChunk(center.X);
        var centerChunkZ = ChunkCoords.ToChunk(center.Z);

        var coords = new List<Vector2<int>>();
        for (var x = centerChunkX - bounds; x <= centerChunkX + bounds; x++)
        {
            for (var z = centerChunkZ - bounds; z <= centerChunkZ + bounds; z++)
            {
                coords.Add(new Vector2<int>(x, z));
            }
        }

        coords.Sort((a, b) =>
        {
            var distA = Math.Pow(a.X - centerChunkX, 2) + Math.Pow(a.Y - centerChunkZ, 2);
            var distB = Math.Pow(b.X - centerChunkX, 2) + Math.Pow(b.Y - centerChunkZ, 2);
            return distA.CompareTo(distB);
        });

        return coords;
    }

    /// <summary>
    /// Unloads chunks that are outside the specified range from the center.
    /// </summary>
    /// <param name="center">The center point.</param>
    /// <param name="range">The range in chunks.</param>
    public void UnloadChunks(Vector3 center, int range)
    {
        var centerChunkX = ChunkCoords.ToChunk(center.X);
        var centerChunkZ = ChunkCoords.ToChunk(center.Z);

        var toRemove = _chunks.Keys.Where(coord =>
            Math.Abs(coord.X - centerChunkX) > range ||
            Math.Abs(coord.Y - centerChunkZ) > range).ToList();

        foreach (var coord in toRemove)
        {
            if (_chunks.TryRemove(coord, out var chunk))
            {
                chunk.Dispose();
                // The removed chunk's neighbors culled their boundary faces against it; with it gone
                // those faces are now exposed, so the neighbors must re-mesh or they leave see-through
                // holes at the unload boundary.
                MarkNeighborsDirty(coord);
            }
        }
    }

    /// <summary>
    /// Flags the four horizontal neighbors of a chunk coordinate for re-meshing, so their
    /// cross-chunk boundary faces are recomputed when this chunk is loaded or unloaded.
    /// </summary>
    private void MarkNeighborsDirty(Vector2<int> coord)
    {
        Span<Vector2<int>> neighbors =
        [
            new(coord.X + 1, coord.Y),
            new(coord.X - 1, coord.Y),
            new(coord.X, coord.Y + 1),
            new(coord.X, coord.Y - 1)
        ];

        foreach (var n in neighbors)
        {
            if (_chunks.TryGetValue(n, out var neighbor))
            {
                neighbor.MarkDirty();
            }
        }
    }

    /// <summary>
    /// Generates chunks within the specified bounds from the origin.
    /// </summary>
    /// <param name="bounds">The number of chunks in each direction.</param>
    public void Generate(int bounds)
    {
        Size = bounds;
        for (var x = -bounds; x <= bounds; x++)
        {
            for (var z = -bounds; z <= bounds; z++)
            {
                GetOrCreateChunk(new Vector2<int>(x, z));
            }
        }
    }

    /// <summary>
    /// Gets an existing chunk or creates a new one at the specified coordinates.
    /// </summary>
    /// <param name="coord">The chunk coordinates.</param>
    /// <returns>The chunk.</returns>
    public Chunk GetOrCreateChunk(Vector2<int> coord)
    {
        var created = false;
        var chunk = _chunks.GetOrAdd(coord, k =>
        {
            created = true;
            var c = new Chunk(k, blockRegistry);
            generator.GenerateChunk(c, seed);
            return c;
        });

        if (created)
        {
            // A newly loaded chunk changes its neighbors' boundary faces (previously exposed to the
            // void, now culled against this chunk's blocks — or the reverse), so re-mesh them.
            MarkNeighborsDirty(coord);
        }

        return chunk;
    }

    /// <summary>
    /// Gets whether the chunk containing the specified world column is loaded.
    /// </summary>
    public bool IsChunkLoaded(int worldX, int worldZ) =>
        _chunks.ContainsKey(new Vector2<int>(ChunkCoords.ToChunk(worldX), ChunkCoords.ToChunk(worldZ)));

    public Block GetBlock(int worldX, int worldY, int worldZ)
    {
        if (!ChunkCoords.IsWithinHeight(worldY))
        {
            return Block.Air;
        }

        var chunkX = ChunkCoords.ToChunk(worldX);
        var chunkZ = ChunkCoords.ToChunk(worldZ);
        var localX = ChunkCoords.ToLocal(worldX);
        var localZ = ChunkCoords.ToLocal(worldZ);

        var coord = new Vector2<int>(chunkX, chunkZ);
        if (_chunks.TryGetValue(coord, out var chunk))
        {
            return chunk.GetBlock(localX, worldY, localZ);
        }

        return Block.Air;
    }

    /// <summary>
    /// Sets the block at the specified world coordinates as a change the game itself makes.
    /// </summary>
    /// <param name="worldX">The world X coordinate.</param>
    /// <param name="worldY">The world Y coordinate.</param>
    /// <param name="worldZ">The world Z coordinate.</param>
    /// <param name="blockId">The block's resource location.</param>
    public void SetBlock(int worldX, int worldY, int worldZ, ResourceLocation blockId)
    {
        ApplyChange(new BlockChange(new BlockPosition(worldX, worldY, worldZ), blockId, new GameSource()));
    }

    /// <summary>
    /// Clears the block at the specified world coordinates to air as a change the game itself makes.
    /// </summary>
    public void RemoveBlock(int worldX, int worldY, int worldZ)
    {
        ApplyChange(new BlockChange(new BlockPosition(worldX, worldY, worldZ), null, new GameSource()));
    }

    /// <summary>
    /// Applies one edit, loading its chunk when necessary, and raises <see cref="BlockChanged"/>.
    /// </summary>
    public void ApplyChange(BlockChange change)
    {
        var (worldX, worldY, worldZ) = change.Position;
        if (!ChunkCoords.IsWithinHeight(worldY))
        {
            return;
        }

        var chunkX = ChunkCoords.ToChunk(worldX);
        var chunkZ = ChunkCoords.ToChunk(worldZ);
        var localX = ChunkCoords.ToLocal(worldX);
        var localZ = ChunkCoords.ToLocal(worldZ);

        var coord = new Vector2<int>(chunkX, chunkZ);
        var chunk = GetOrCreateChunk(coord);
        var previous = chunk.GetBlock(localX, worldY, localZ);
        chunk.SetBlock(localX, worldY, localZ, change.PlacedBlockId ?? _air);

        // If the edited block sits on a chunk edge, the adjacent chunk's boundary faces depend on it
        // (ShouldRenderFace's cross-chunk path), so re-mesh that neighbor too. A corner edit touches
        // two edges and dirties both.
        if (localX == 0)
        {
            MarkDirtyIfLoaded(new Vector2<int>(chunkX - 1, chunkZ));
        }
        else if (localX == 15)
        {
            MarkDirtyIfLoaded(new Vector2<int>(chunkX + 1, chunkZ));
        }

        if (localZ == 0)
        {
            MarkDirtyIfLoaded(new Vector2<int>(chunkX, chunkZ - 1));
        }
        else if (localZ == 15)
        {
            MarkDirtyIfLoaded(new Vector2<int>(chunkX, chunkZ + 1));
        }

        BlockChanged?.Invoke(new BlockTransition(
            change.Position,
            previous,
            chunk.GetBlock(localX, worldY, localZ))
        {
            Source = change.Source
        });
    }

    private void MarkDirtyIfLoaded(Vector2<int> coord)
    {
        if (_chunks.TryGetValue(coord, out var chunk))
        {
            chunk.MarkDirty();
        }
    }

    /// <summary>
    /// Gets all currently loaded chunks.
    /// </summary>
    /// <returns>An enumerable of loaded chunks.</returns>
    public IEnumerable<Chunk> GetLoadedChunks() => _chunks.Values.ToArray();

    /// <inheritdoc />
    IEnumerable<IChunk> IWorld.GetLoadedChunks() => _chunks.Values.ToArray();
}