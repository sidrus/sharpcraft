using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class DepthTestTests(GpuDeviceFixture fixture)
{
    private const float ColorTolerance = 1f / 255f;
    private const float DepthTolerance = 1e-6f;

    private static readonly DepthTest _greaterWrite = new(Format.D32Float, DepthCompare.Greater, true);
    private static readonly DepthTest _greaterEqualReadOnly = new(Format.D32Float, DepthCompare.GreaterEqual, false);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenANearerQuadFollowsUnderGreaterWithWrite_ShouldKeepTheNearerColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), _greaterWrite);
        var nearer = CreateColor();

        scene.Draw(0f, [new DepthQuadConstants(CreateColor(), 0.25f), new DepthQuadConstants(nearer, 0.75f)]);
        var texels = scene.ReadColor();
        scene.Release();

        texels.ShouldBeApproximately(Enumerable.Repeat(nearer, texels.Length).ToList(), ColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenAFartherQuadFollowsUnderGreaterWithWrite_ShouldLeaveTheNearerColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), _greaterWrite);
        var nearer = CreateColor();

        scene.Draw(0f, [new DepthQuadConstants(CreateColor(), 0.25f), new DepthQuadConstants(nearer, 0.75f), new DepthQuadConstants(CreateColor(), 0.5f)]);
        var texels = scene.ReadColor();
        scene.Release();

        texels.ShouldBeApproximately(Enumerable.Repeat(nearer, texels.Length).ToList(), ColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenAQuadMatchesTheClearedDepthUnderGreaterEqual_ShouldDrawItsColor(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), _greaterEqualReadOnly);
        var clearDepth = _faker.Random.Float();
        var color = CreateColor();

        scene.Draw(clearDepth, [new DepthQuadConstants(color, clearDepth)]);
        var texels = scene.ReadColor();
        scene.Release();

        texels.ShouldBeApproximately(Enumerable.Repeat(color, texels.Length).ToList(), ColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenAPassingQuadDrawsWithoutDepthWrite_ShouldKeepTheClearedDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), _greaterEqualReadOnly);
        var clearDepth = _faker.Random.Float(0f, 0.5f);

        scene.Draw(clearDepth, [new DepthQuadConstants(CreateColor(), clearDepth), new DepthQuadConstants(CreateColor(), _faker.Random.Float(0.6f, 1f))]);
        var texels = scene.ReadDepth();
        scene.Release();

        texels.ShouldBeApproximately(Enumerable.Repeat(new Vector4(clearDepth, 0f, 0f, 1f), texels.Length).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CopyTextureToBuffer_WhenAQuadWroteTheDepth_ShouldReadBackThatDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), _greaterWrite);
        var depth = _faker.Random.Float(0.01f, 1f);

        scene.Draw(0f, [new DepthQuadConstants(CreateColor(), depth)]);
        var texels = scene.ReadDepth();
        scene.Release();

        texels.ShouldBeApproximately(Enumerable.Repeat(new Vector4(depth, 0f, 0f, 1f), texels.Length).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector4 CreateColor() => new(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
}
