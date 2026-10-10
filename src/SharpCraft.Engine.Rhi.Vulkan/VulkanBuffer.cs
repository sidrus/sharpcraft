using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// A buffer's native handle, its memory, and its persistent mapping.
/// </summary>
/// <param name="Buffer">The buffer.</param>
/// <param name="Allocation">The buffer's memory.</param>
/// <param name="Mapped">The persistent mapping of upload and readback buffers, or zero for device-local buffers.</param>
/// <param name="Size">The size in bytes.</param>
/// <param name="Memory">The memory kind.</param>
internal sealed record VulkanBuffer(VkBuffer Buffer, VmaAllocation Allocation, nint Mapped, long Size, MemoryKind Memory);
