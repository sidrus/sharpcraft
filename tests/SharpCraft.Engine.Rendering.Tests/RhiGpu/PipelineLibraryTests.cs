using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class PipelineLibraryTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1f / 255f;
    private const string ReplacedShader = "output_ps";

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly GraphicsPipelineKey _key = new("fullscreen_vs", ReplacedShader, Format.Rgba8Unorm, CullMode.None, BlendMode.Opaque, null);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Get_WhenKeysAreEqual_ShouldReturnTheSameHandle(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));

        var first = pipelines.Get(_key);
        var second = pipelines.Get(_key with { });

        second.Should().Be(first);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ApplyPendingReplacements_WhenShaderIsReplaced_ShouldDrawWithTheReplacement(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        Vector4[] colors = [CreateColor(), CreateColor()];
        pipelines.Get(_key);

        var drawn = new List<Vector4[]>();
        foreach (var color in colors)
        {
            pipelines.Replace(ReplacedShader, probe.CompileShader(CreateDefinedColorEntry(color)));
            pipelines.ApplyPendingReplacements();
            drawn.Add(Draw(probe, pipelines.Get(_key)));
        }

        drawn[0].ShouldBeApproximately(Enumerable.Repeat(colors[0], drawn[0].Length).ToList(), Tolerance);
        drawn[1].ShouldBeApproximately(Enumerable.Repeat(colors[1], drawn[1].Length).ToList(), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ApplyPendingReplacements_WhenNothingIsPending_ShouldKeepTheHandle(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        var cached = pipelines.Get(_key);

        pipelines.ApplyPendingReplacements();

        pipelines.Get(_key).Should().Be(cached);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static ShaderManifestEntry CreateDefinedColorEntry(Vector4 color) => new(
        "defined_color_ps",
        "DefinedColor.hlsl",
        "PSMain",
        ShaderStage.Pixel,
        [string.Create(CultureInfo.InvariantCulture, $"FILL_COLOR=float4({color.X:R}, {color.Y:R}, {color.Z:R}, {color.W:R})")]);

    private Vector4 CreateColor() => new(
        _faker.Random.Byte() / 255f,
        _faker.Random.Byte() / 255f,
        _faker.Random.Byte() / 255f,
        _faker.Random.Byte() / 255f);

    private Vector4[] Draw(GpuProbe probe, PipelineHandle pipeline)
    {
        var device = probe.Device;
        var width = _faker.Random.Int(1, 64);
        var height = _faker.Random.Int(1, 64);
        var target = probe.CreateTexture(new TextureDesc(width, height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));

        var commands = device.BeginFrame();
        commands.Barrier([], [], [target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, Vector4.Zero)], new Rectangle(0, 0, width, height)));
        commands.SetPipeline(pipeline);
        commands.PushConstants(Vector4.One);
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, width, height));
        device.Release(target.Handle);
        return texels;
    }
}
