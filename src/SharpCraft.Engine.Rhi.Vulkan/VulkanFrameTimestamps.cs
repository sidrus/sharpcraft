using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The timestamp query pool and written slots of one frame slot.
/// </summary>
/// <param name="pool">The timestamp query pool of <see cref="TimestampQueries.Capacity"/> queries.</param>
internal sealed class VulkanFrameTimestamps(VkQueryPool pool)
{
    /// <summary>
    /// The timestamp query pool.
    /// </summary>
    public VkQueryPool Pool { get; } = pool;

    /// <summary>
    /// The slots the frame recorded in this slot wrote.
    /// </summary>
    public TimestampWrites Writes { get; } = new();

    /// <summary>
    /// The number of the frame last recorded in this slot, or 0 when none has been.
    /// </summary>
    public ulong FrameNumber { get; set; }
}
