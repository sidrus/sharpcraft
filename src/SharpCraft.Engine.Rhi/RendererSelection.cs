using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Resolves a renderer request into the backend to create.
/// </summary>
public static class RendererSelection
{
    /// <summary>
    /// Returns the backend for <paramref name="request"/> on <paramref name="platform"/>, or null when the platform cannot run it.
    /// </summary>
    public static GpuBackend? Resolve(RendererRequest request, OSPlatform platform) => request switch
    {
        RendererRequest.D3D12 when platform == OSPlatform.Windows => GpuBackend.D3D12,
        RendererRequest.D3D12 => null,
        RendererRequest.Vulkan => GpuBackend.Vulkan,
        _ => throw new ArgumentOutOfRangeException(nameof(request), request, null)
    };
}
