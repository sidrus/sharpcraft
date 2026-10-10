using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// A native pipeline and the bind point it binds to.
/// </summary>
/// <param name="Pipeline">The pipeline.</param>
/// <param name="BindPoint">Graphics or compute.</param>
internal sealed record VulkanPipeline(VkPipeline Pipeline, VkPipelineBindPoint BindPoint);
