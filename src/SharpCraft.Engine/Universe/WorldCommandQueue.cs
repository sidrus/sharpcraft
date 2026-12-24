using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// Runtime implementation of the world command queue.
/// </summary>
public sealed class WorldCommandQueue(IBlockRegistry blocks, int maxChangesPerStep) : IWorldCommandQueue
{
    private readonly ConcurrentQueue<BlockChange> _pending = new();

    /// <inheritdoc />
    public void PlaceBlock(BlockPosition position, ResourceLocation blockId)
    {
        if (!blocks.TryGet(blockId, out _))
        {
            throw new ArgumentException($"Block '{blockId}' isn't registered.", nameof(blockId));
        }

        _pending.Enqueue(new BlockChange(position, blockId));
    }

    /// <inheritdoc />
    public void RemoveBlock(BlockPosition position)
    {
        _pending.Enqueue(new BlockChange(position, null));
    }

    /// <summary>
    /// Applies queued changes to the world in the order they were queued, up to the limit for one step. Call only from the simulation thread.
    /// </summary>
    public void ApplyPending(World world)
    {
        for (var applied = 0; applied < maxChangesPerStep && _pending.TryDequeue(out var change); applied++)
        {
            Apply(world, change);
        }
    }

    private static void Apply(World world, BlockChange change)
    {
        var (x, y, z) = change.Position;
        if (!world.IsChunkLoaded(x, z))
        {
            return;
        }

        if (change.PlacedBlockId is { } blockId)
        {
            world.SetBlock(x, y, z, blockId);
        }
        else
        {
            world.RemoveBlock(x, y, z);
        }
    }
}