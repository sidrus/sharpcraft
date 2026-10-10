using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class CrossBackendEquivalenceTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float ChannelTolerance = 4.0f / 255.0f;
    private const float MaxMismatchedFraction = 0.005f;
    private const float MinSkyToGroundDistance = 0.1f;

    [Fact]
    public void AddPasses_WhenBothBackendsRenderTheSyntheticScene_ShouldProduceEquivalentImages()
    {
        var direct3D = Render(GpuBackend.D3D12);
        var vulkan = Render(GpuBackend.Vulkan);

        var differences = direct3D
            .Zip(vulkan, (first, second) => Vector4.Abs(first - second))
            .Select(difference => MathF.Max(MathF.Max(difference.X, difference.Y), difference.Z))
            .ToList();
        var mismatched = differences.Count(difference => difference > ChannelTolerance) / (float)differences.Count;
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Largest channel difference {differences.Max() * 255.0f:F2}/255, mean {differences.Average() * 255.0f:F3}/255, {mismatched:P3} of texels beyond {ChannelTolerance * 255.0f}/255."));

        mismatched.Should().BeLessThanOrEqualTo(MaxMismatchedFraction);
        fixture.GetDevice(GpuBackend.D3D12).Diagnostics.ValidationErrorCount.Should().Be(0);
        fixture.GetDevice(GpuBackend.Vulkan).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheSyntheticScene_ShouldDrawSkyAboveTerrain(GpuBackend backend)
    {
        var image = Render(backend);

        var top = CalculateMeanColor(image.Take(SyntheticScene.Width));
        var bottom = CalculateMeanColor(image.Skip((SyntheticScene.Height - 1) * SyntheticScene.Width));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Top row {top}, bottom row {bottom}."));

        Vector3.Distance(top, bottom).Should().BeGreaterThan(MinSkyToGroundDistance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector3 CalculateMeanColor(IEnumerable<Vector4> texels)
    {
        var row = texels.ToList();
        var sum = row.Aggregate(Vector4.Zero, (total, texel) => total + texel);
        return new Vector3(sum.X, sum.Y, sum.Z) / row.Count;
    }

    private Vector4[] Render(GpuBackend backend)
    {
        using var scene = new SyntheticScene(fixture.GetDevice(backend));
        scene.MakeFramesRepeatable();
        return scene.RenderUntilMeshed();
    }
}
