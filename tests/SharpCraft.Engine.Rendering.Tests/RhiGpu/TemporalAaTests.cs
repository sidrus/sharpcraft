using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class TemporalAaTests(GpuDeviceFixture fixture)
{
    private const int ConvergenceSize = 16;
    private const int ConvergenceFrames = 64;
    private const float PassThroughTolerance = 1e-3f;
    private const int JitterCycleFrames = 8;
    private const float PreExposureTolerance = 1e-3f;
    private const float ColorSteps = 8.0f;
    private const float RatioSteps = 32.0f;

    private readonly Faker _faker = new();

    public static TheoryData<GpuBackend, float> Luminances { get; } = BackendTheoryData.CrossWith([1.0f, 1000.0f, 32000.0f]);

    [Theory]
    [MemberData(nameof(Luminances))]
    public void Add_OverManyFramesOfAStaticFrame_ShouldConvergeToItsLuminance(GpuBackend backend, float luminance)
    {
        var device = fixture.GetDevice(backend);
        var size = new Extent2D(ConvergenceSize, ConvergenceSize);
        using var rig = new TaaResolveRig(device);

        for (var frame = 0; frame < ConvergenceFrames; frame++)
        {
            rig.ResolveClearColor(size, new Vector4(luminance, luminance, luminance, 1.0f));
        }

        var center = rig.ReadOutput()[(ConvergenceSize / 2 * ConvergenceSize) + (ConvergenceSize / 2)];

        center.X.Should().BeApproximately(luminance, luminance * 0.05f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithNoValidHistory_ShouldWriteTheCurrentFrame(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var (current, texels) = CreateCurrentFrame(probe, CreateSize());
        using var rig = new TaaResolveRig(device);

        rig.ResolveTexture(current);
        var resolved = rig.ReadOutput();
        device.Release(current.Handle);

        resolved.ShouldBeApproximately(texels, PassThroughTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_AfterTheHistoryIsPreparedAtANewSize_ShouldWriteTheCurrentFrame(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var size = CreateSize();
        var (earlier, _) = CreateCurrentFrame(probe, size);
        var (current, texels) = CreateCurrentFrame(probe, size with { Height = size.Height + _faker.Random.Int(1, 16) });
        using var rig = new TaaResolveRig(device);

        for (var frame = _faker.Random.Int(1, 4); frame > 0; frame--)
        {
            rig.ResolveTexture(earlier);
        }

        rig.ResolveTexture(current);
        var resolved = rig.ReadOutput();
        device.Release(earlier.Handle);
        device.Release(current.Handle);

        resolved.ShouldBeApproximately(texels, PassThroughTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_OverAJitterCycleOfAStaticFrame_ShouldKeepTheResolvedFrameAlignedWithIt(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var size = CreateSize();
        var (current, texels) = CreateCurrentFrame(probe, size);
        using var rig = new TaaResolveRig(device);

        for (var frame = 0; frame < JitterCycleFrames; frame++)
        {
            rig.Jitter = TemporalJitter.CalculateOffset(frame, size.Width, size.Height);
            rig.ResolveTexture(current);
        }

        var resolved = rig.ReadOutput();
        device.Release(current.Handle);

        resolved.ShouldBeApproximately(texels, PassThroughTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenThePreExposureChanges_ShouldRescaleTheHistoryToTheNewPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var size = CreateSize();
        var preExposure = MathF.Pow(2.0f, _faker.Random.Int(-10, 6));
        var ratio = (_faker.Random.Bool() ? _faker.Random.Int(34, 48) : _faker.Random.Int(22, 30)) / RatioSteps;
        var colors = CreateExactColors(size);
        var (earlier, _) = UploadFrame(probe, size, colors);
        var (current, texels) = UploadFrame(probe, size, ScaleColors(colors, ratio));
        using var rig = new TaaResolveRig(device);

        rig.PreExposure = preExposure;
        for (var frame = 0; frame < JitterCycleFrames; frame++)
        {
            rig.ResolveTexture(earlier);
        }

        rig.PreExposure = preExposure * ratio;
        rig.ResolveTexture(current);
        var resolved = rig.ReadOutput();
        device.Release(earlier.Handle);
        device.Release(current.Handle);

        resolved.Should().BeEquivalentTo(
            texels,
            options => options
                .ComparingByMembers<Vector4>()
                .WithStrictOrdering()
                .Using<float>(context => context.Subject.Should().BeApproximately(context.Expectation, context.Expectation * PreExposureTolerance))
                .WhenTypeIs<float>());
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Extent2D CreateSize() => new(_faker.Random.Int(4, 32), _faker.Random.Int(4, 32));

    private (ProbeTexture Texture, List<Vector4> Texels) CreateCurrentFrame(GpuProbe probe, Extent2D size) =>
        UploadFrame(
            probe,
            size,
            Enumerable.Range(0, size.Width * size.Height)
                .Select(_ => new[] { (Half)_faker.Random.Float(0.0f, 4.0f), (Half)_faker.Random.Float(0.0f, 4.0f), (Half)_faker.Random.Float(0.0f, 4.0f), Half.One })
                .ToList());

    private List<Half[]> CreateExactColors(Extent2D size) =>
        Enumerable.Range(0, size.Width * size.Height)
            .Select(_ => new[] { CreateExactChannel(), CreateExactChannel(), CreateExactChannel(), Half.One })
            .ToList();

    private Half CreateExactChannel() => (Half)(_faker.Random.Int(4, 32) / ColorSteps);

    private static List<Half[]> ScaleColors(List<Half[]> colors, float scale) =>
        colors
            .Select(texel => new[] { (Half)((float)texel[0] * scale), (Half)((float)texel[1] * scale), (Half)((float)texel[2] * scale), texel[3] })
            .ToList();

    private static (ProbeTexture Texture, List<Vector4> Texels) UploadFrame(GpuProbe probe, Extent2D size, List<Half[]> halves)
    {
        var texture = probe.CreateTexture(new TextureDesc(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        probe.WriteTexture(texture, [MemoryMarshal.AsBytes(halves.SelectMany(texel => texel).ToArray().AsSpan()).ToArray()]);
        var texels = halves
            .Select(texel => new Vector4((float)texel[0], (float)texel[1], (float)texel[2], (float)texel[3]))
            .ToList();
        return (texture, texels);
    }
}
