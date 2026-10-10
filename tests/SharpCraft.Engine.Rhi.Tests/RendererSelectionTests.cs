using AwesomeAssertions;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rhi.Tests;

public class RendererSelectionTests
{
    public static TheoryData<RendererRequest, string, GpuBackend[]> Cases => new()
    {
        { RendererRequest.D3D12, "WINDOWS", [GpuBackend.D3D12] },
        { RendererRequest.D3D12, "LINUX", [] },
        { RendererRequest.Vulkan, "WINDOWS", [GpuBackend.Vulkan] },
        { RendererRequest.Vulkan, "LINUX", [GpuBackend.Vulkan] }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Candidates_ForRequestAndPlatform_ShouldReturnTheOrderedBackends(RendererRequest request, string platform, GpuBackend[] expected)
    {
        var candidates = RendererSelection.Candidates(request, OSPlatform.Create(platform));

        candidates.Should().Equal(expected);
    }
}
