using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class DepthClampTests(GpuDeviceFixture fixture)
{
    private const float BeyondFarPlane = 1.5f;
    private const float DepthRangeEnd = 1f;
    private const float ColorTolerance = 1f / 255f;
    private const float DepthTolerance = 1e-6f;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenClampIsSetAndTheQuadLiesPastTheDepthRange_ShouldDrawAtTheClampedDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), new DepthTest(Format.D32Float, DepthCompare.GreaterEqual, true, true));
        var color = CreateColor();

        scene.Draw(_faker.Random.Float(0f, 0.9f), [new DepthQuadConstants(color, BeyondFarPlane)]);
        var colors = scene.ReadColor();
        var depths = scene.ReadDepth();
        scene.Release();

        colors.ShouldBeApproximately(Enumerable.Repeat(color, colors.Length).ToList(), ColorTolerance);
        depths.ShouldBeApproximately(Enumerable.Repeat(new Vector4(DepthRangeEnd, 0f, 0f, 1f), depths.Length).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Draw_WhenClampIsUnsetAndTheQuadLiesPastTheDepthRange_ShouldKeepTheClearedTargets(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var scene = new DepthQuadScene(new GpuProbe(device), new DepthTest(Format.D32Float, DepthCompare.GreaterEqual, true));
        var clearDepth = _faker.Random.Float(0f, 0.9f);

        scene.Draw(clearDepth, [new DepthQuadConstants(CreateColor(), BeyondFarPlane)]);
        var colors = scene.ReadColor();
        var depths = scene.ReadDepth();
        scene.Release();

        colors.ShouldBeApproximately(Enumerable.Repeat(Vector4.Zero, colors.Length).ToList(), ColorTolerance);
        depths.ShouldBeApproximately(Enumerable.Repeat(new Vector4(clearDepth, 0f, 0f, 1f), depths.Length).ToList(), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector4 CreateColor() => new(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
}
