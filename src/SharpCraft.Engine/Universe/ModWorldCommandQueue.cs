using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// Queues one mod's world changes under that mod's ID.
/// </summary>
public sealed class ModWorldCommandQueue(string modId, WorldCommandQueue queue) : IWorldCommandQueue
{
    /// <inheritdoc />
    public void PlaceBlock(BlockPosition position, ResourceLocation blockId, IPlayer? requestedBy = null)
    {
        queue.PlaceBlock(position, blockId, new ModSource(modId, requestedBy));
    }

    /// <inheritdoc />
    public void RemoveBlock(BlockPosition position, IPlayer? requestedBy = null)
    {
        queue.RemoveBlock(position, new ModSource(modId, requestedBy));
    }
}