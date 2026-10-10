using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Resolves a renderer request into the backends to try.
/// </summary>
public static class RendererSelection
{
    private static readonly GpuBackend[] _windowsAuto = [GpuBackend.D3D12, GpuBackend.Vulkan];
    private static readonly GpuBackend[] _d3d12Only = [GpuBackend.D3D12];
    private static readonly GpuBackend[] _vulkanOnly = [GpuBackend.Vulkan];

    /// <summary>
    /// Returns the backends to try for <paramref name="request"/> on <paramref name="platform"/>, in order, or an empty list when the platform cannot run it.
    /// </summary>
    public static IReadOnlyList<GpuBackend> Resolve(RendererRequest request, OSPlatform platform) => request switch
    {
        RendererRequest.Auto when platform == OSPlatform.Windows => _windowsAuto,
        RendererRequest.Auto => _vulkanOnly,
        RendererRequest.D3D12 when platform == OSPlatform.Windows => _d3d12Only,
        RendererRequest.D3D12 => [],
        RendererRequest.Vulkan => _vulkanOnly,
        _ => throw new ArgumentOutOfRangeException(nameof(request), request, null)
    };
}
