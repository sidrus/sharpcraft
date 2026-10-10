using AwesomeAssertions;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests;

public class RendererSelectionTests
{
    public static TheoryData<RendererRequest, string, GpuBackend[]> Cases => new()
    {
        { RendererRequest.Auto, "WINDOWS", [GpuBackend.D3D12, GpuBackend.Vulkan] },
        { RendererRequest.Auto, "LINUX", [GpuBackend.Vulkan] },
        { RendererRequest.D3D12, "WINDOWS", [GpuBackend.D3D12] },
        { RendererRequest.D3D12, "LINUX", [] },
        { RendererRequest.Vulkan, "WINDOWS", [GpuBackend.Vulkan] },
        { RendererRequest.Vulkan, "LINUX", [GpuBackend.Vulkan] }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Resolve_ForRequestAndPlatform_ShouldReturnTheOrderedCandidates(RendererRequest request, string platform, GpuBackend[] expected)
    {
        var candidates = RendererSelection.Resolve(request, OSPlatform.Create(platform));

        candidates.Should().Equal(expected);
    }
}
