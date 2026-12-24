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
    public void PlaceBlock(BlockPosition position, ResourceLocation blockId, IPlayer? requestedBy = null)
    {
        PlaceBlock(position, blockId, IdentifySource(requestedBy));
    }

    /// <summary>
    /// Queues placing a block on behalf of a source.
    /// </summary>
    public void PlaceBlock(BlockPosition position, ResourceLocation blockId, ChangeSource source)
    {
        if (!blocks.TryGet(blockId, out _))
        {
            throw new ArgumentException($"Block '{blockId}' isn't registered.", nameof(blockId));
        }

        _pending.Enqueue(new BlockChange(position, blockId, source));
    }

    /// <inheritdoc />
    public void RemoveBlock(BlockPosition position, IPlayer? requestedBy = null)
    {
        RemoveBlock(position, IdentifySource(requestedBy));
    }

    /// <summary>
    /// Queues clearing a position on behalf of a source.
    /// </summary>
    public void RemoveBlock(BlockPosition position, ChangeSource source)
    {
        _pending.Enqueue(new BlockChange(position, null, source));
    }

    /// <summary>
    /// Applies queued changes to the world in the order they were queued, up to the limit for one step. Call only from the simulation thread.
    /// </summary>
    public void ApplyPending(World world)
    {
        for (var applied = 0; applied < maxChangesPerStep && _pending.TryDequeue(out var change); applied++)
        {
            if (world.IsChunkLoaded(change.Position.X, change.Position.Z))
            {
                world.ApplyChange(change);
            }
        }
    }

    private static ChangeSource IdentifySource(IPlayer? requestedBy) =>
        requestedBy is null ? new GameSource() : new PlayerSource(requestedBy);
}