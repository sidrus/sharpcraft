using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class BloomPyramidTests(GpuDeviceFixture fixture)
{
    private const int Size = 64;
    private const int BloomSize = Size / 2;
    private const float Threshold = 1.0f;
    private const float Ceiling = 4.0f;
    private const float CeilingTolerance = 1e-3f;
    private const float UniformTolerance = 1e-3f;
    private const float RelativeTolerance = 1e-3f;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copyDest = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly GraphicsPipelineKey _copyPipeline = new("fullscreen_vs", "copy_ps", Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);

    private readonly Faker _faker = new();

    public static TheoryData<GpuBackend, float> FarAboveTheCeiling =>
        BackendTheoryData.CrossWith([100.0f, 5000.0f, Photometry.HalfPrecisionSceneCeiling]);

    [Theory]
    [MemberData(nameof(FarAboveTheCeiling))]
    public void Add_ForASourceFarAboveTheCeiling_ShouldClampToTheCeiling(GpuBackend backend, float sourceLuminance)
    {
        var bloom = Render(backend, sourceLuminance, Ceiling);

        bloom.Max(texel => MathF.Max(texel.X, MathF.Max(texel.Y, texel.Z))).Should().BeLessThanOrEqualTo(Ceiling + CeilingTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForASourceBelowTheCeiling_ShouldPreserveIt(GpuBackend backend)
    {
        const float source = 2.0f;

        var bloom = Render(backend, source, Ceiling);

        bloom.Max(texel => texel.X).Should().BeGreaterThan(0.0f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAUniformSourceAboveTheThreshold_ShouldProduceTheUniformExcessOverTheThreshold(GpuBackend backend)
    {
        var source = _faker.Random.Float(Threshold * 2.0f, Threshold * 3.0f);
        var maxLuminance = _faker.Random.Float(Threshold * 4.0f, Photometry.HalfPrecisionSceneCeiling);
        var excess = (float)(Half)source - Threshold;

        var bloom = Render(backend, source, maxLuminance);

        var center = bloom[(BloomSize / 2 * BloomSize) + (BloomSize / 2)];
        bloom.ShouldBeApproximately([.. Enumerable.Repeat(center, bloom.Length)], UniformTolerance);
        center.X.Should().BeApproximately(excess, excess * RelativeTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenTheSourceIsTooSmallForAnyLevel_ShouldReturnNullAndAddNoPass(GpuBackend backend)
    {
        const int tooSmall = 4;
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        var graph = new RenderGraph();
        var source = new TextureRef(_faker.Random.Int(0, 8), TextureRef.AllMips, TextureRef.AllLayers);

        var bloom = BloomGraphPass.Add(new ScenePass(graph, pipelines, default, default), new BloomDraw(source, tooSmall, tooSmall, Threshold, Ceiling));

        bloom.Should().BeNull();
        graph.Describe().Passes.Should().BeEmpty();
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector4[] Render(GpuBackend backend, float sourceLuminance, float maxLuminance)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var source = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var texel = new[] { (Half)sourceLuminance, (Half)sourceLuminance, (Half)sourceLuminance, Half.One };
        probe.WriteTexture(source, [MemoryMarshal.AsBytes(Enumerable.Repeat(texel, Size * Size).SelectMany(values => values).ToArray().AsSpan()).ToArray()]);
        var target = probe.CreateTexture(new TextureDesc(BloomSize, BloomSize, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var sourceRef = graph.ImportTexture("Bloom source", source.Handle, source.Desc, _copyDest, null);
        var targetRef = graph.ImportTexture("Bloom readback", target.Handle, target.Desc, _undefined, _copySource);
        var bloom = BloomGraphPass.Add(new ScenePass(graph, pipelines, default, default), new BloomDraw(sourceRef, Size, Size, Threshold, maxLuminance))
            ?? throw new InvalidOperationException("A 64 by 64 source produced no bloom level.");
        graph.AddPass(
            "Bloom copy",
            pass =>
            {
                pass.ReadTexture(bloom);
                pass.WriteColor(targetRef, LoadOp.DontCare);
            },
            context =>
            {
                context.Commands.SetPipeline(pipelines.Get(_copyPipeline));
                context.Commands.PushConstants(new CopyConstants { SourceIndex = context.ResolveBindless(bloom).Value });
                context.Commands.Draw(3, 1, 0, 0);
            });
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, BloomSize, BloomSize));

        device.Release(source.Handle);
        device.Release(target.Handle);
        return texels;
    }
}
