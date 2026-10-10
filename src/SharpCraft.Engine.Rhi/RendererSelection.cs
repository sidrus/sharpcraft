using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Resolves a renderer request into the backends to try, in order.
/// </summary>
public static class RendererSelection
{
    private static readonly GpuBackend[] _d3d12 = [GpuBackend.D3D12];
    private static readonly GpuBackend[] _vulkan = [GpuBackend.Vulkan];

    /// <summary>
    /// Returns the backends to try for <paramref name="request"/> on <paramref name="platform"/>, in order.
    /// </summary>
    public static IReadOnlyList<GpuBackend> Candidates(RendererRequest request, OSPlatform platform) => request switch
    {
        RendererRequest.D3D12 when platform == OSPlatform.Windows => _d3d12,
        RendererRequest.D3D12 => [],
        RendererRequest.Vulkan => _vulkan,
        _ => throw new ArgumentOutOfRangeException(nameof(request), request, null)
    };
}
