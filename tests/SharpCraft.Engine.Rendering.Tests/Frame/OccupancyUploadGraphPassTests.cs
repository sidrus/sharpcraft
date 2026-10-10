using AwesomeAssertions;
using NSubstitute;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class OccupancyUploadGraphPassTests
{
    [Fact]
    public void Add_WhenAnEarlierFramesPixelShadersReadTheBuffer_ShouldWaitForThoseReadsBeforeTheCopy()
    {
        var graph = new RenderGraph();
        using var clipmap = new GpuOccupancyClipmap(Substitute.For<IGpuDevice>());

        var buffer = OccupancyUploadGraphPass.Add(graph, clipmap, new OccupancyUpload(clipmap.Buffer, []));

        var compiled = RenderGraphCompiler.Compile(graph.Describe());
        compiled.Passes[0].Barriers.Buffers.Should().Equal(
            new GraphBufferBarrier(buffer.Index, BarrierSync.PixelShading, BarrierSync.Copy, BarrierAccess.ShaderResource, BarrierAccess.CopyDest));
    }
}
