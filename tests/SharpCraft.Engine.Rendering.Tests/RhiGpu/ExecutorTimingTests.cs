using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ExecutorTimingTests(GpuDeviceFixture fixture)
{
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void LastTimings_WhenTwoPassesRanForFourFrames_ShouldTimeBothPassesInOrder(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var target = CreateTarget(device);
        var names = CreateDistinctNames();
        using var executor = new RenderGraphExecutor(device);

        for (var frame = 0; frame < 4; frame++)
        {
            ExecuteFrame(device, executor, BuildTwoPassGraph(target, names));
        }

        var timings = executor.LastTimings;
        device.WaitIdle();
        device.Release(target.Handle);

        timings.Select(timing => timing.Name).Should().Equal(names);
        timings.Should().AllSatisfy(timing => timing.Milliseconds.Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(1000));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void LastTimings_WhenAFrameRanNoGraph_ShouldPairTimingsWithTheFrameThatRecordedThem(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var target = CreateTarget(device);
        var namesPerFrame = Enumerable.Range(0, 5)
            .Select(_ => CreateDistinctNames())
            .ToList();
        using var executor = new RenderGraphExecutor(device);

        ExecuteFrame(device, executor, BuildTwoPassGraph(target, namesPerFrame[0]));
        ExecuteFrame(device, executor, BuildTwoPassGraph(target, namesPerFrame[1]));
        device.EndFrame(device.BeginFrame());
        ExecuteFrame(device, executor, BuildTwoPassGraph(target, namesPerFrame[3]));
        ExecuteFrame(device, executor, BuildTwoPassGraph(target, namesPerFrame[4]));
        ExecuteFrame(device, executor, BuildTwoPassGraph(target, CreateDistinctNames()));
        var timings = executor.LastTimings;
        device.WaitIdle();
        device.Release(target.Handle);

        timings.Select(timing => timing.Name).Should().Equal(namesPerFrame[3]);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void ExecuteFrame(IGpuDevice device, RenderGraphExecutor executor, RenderGraph graph)
    {
        var commands = device.BeginFrame();
        executor.Execute(graph, commands);
        device.EndFrame(commands);
    }

    private static RenderGraph BuildTwoPassGraph(ProbeTexture target, string[] names)
    {
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        graph.AddPass(names[0], pass => pass.WriteColor(output, LoadOp.Clear), _ => { });
        graph.AddPass(names[1], pass => pass.WriteColor(output, LoadOp.Load), _ => { });
        return graph;
    }

    private ProbeTexture CreateTarget(IGpuDevice device) =>
        new GpuProbe(device).CreateTexture(new TextureDesc(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));

    private string[] CreateDistinctNames() =>
        [_faker.Lorem.Word() + "-first", _faker.Lorem.Word() + "-second"];
}
