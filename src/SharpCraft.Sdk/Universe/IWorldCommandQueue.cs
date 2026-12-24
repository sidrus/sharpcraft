using SharpCraft.Sdk.Resources;

namespace SharpCraft.Sdk.Universe;

/// <summary>
/// Accepts world changes from any thread and applies them in order on the simulation thread, at the start of a fixed step.
/// A change is dropped when its position is outside the world's height or its chunk isn't loaded at that point.
/// </summary>
public interface IWorldCommandQueue
{
    /// <summary>
    /// Queues placing a block, replacing whatever occupies the position.
    /// </summary>
    /// <exception cref="ArgumentException">The block isn't registered.</exception>
    void PlaceBlock(BlockPosition position, ResourceLocation blockId);

    /// <summary>
    /// Queues clearing a position to air.
    /// </summary>
    void RemoveBlock(BlockPosition position);
}