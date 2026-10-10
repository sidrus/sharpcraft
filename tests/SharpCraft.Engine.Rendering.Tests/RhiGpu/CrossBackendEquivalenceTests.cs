using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Lighting;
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
    private const float MinNoonSkyBlueToRed = 2.0f;
    private const float MinNoonToDawnLuminance = 100.0f;
    private const float MinDawnToNightLuminance = 30.0f;
    private const float MinNoonSkyToCaveCeilingLuminance = 10.0f;
    private const float MinUnderwaterBlueToRed = 3.0f;

    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);

    [Theory]
    [InlineData(SyntheticPreset.Noon)]
    [InlineData(SyntheticPreset.Dawn)]
    [InlineData(SyntheticPreset.Night)]
    [InlineData(SyntheticPreset.Cave)]
    [InlineData(SyntheticPreset.Underwater)]
    public void AddPasses_WhenBothBackendsRenderAPreset_ShouldProduceEquivalentImages(SyntheticPreset preset)
    {
        var direct3D = Capture(GpuBackend.D3D12, preset).Display;
        var vulkan = Capture(GpuBackend.Vulkan, preset).Display;

        var differences = direct3D
            .Zip(vulkan, (first, second) => Vector4.Abs(first - second))
            .Select(difference => MathF.Max(MathF.Max(difference.X, difference.Y), difference.Z))
            .ToList();
        var mismatched = differences.Count(difference => difference > ChannelTolerance) / (float)differences.Count;
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{preset}: largest channel difference {differences.Max() * 255.0f:F2}/255, mean {differences.Average() * 255.0f:F3}/255, {mismatched:P3} of texels beyond {ChannelTolerance * 255.0f}/255."));

        mismatched.Should().BeLessThanOrEqualTo(MaxMismatchedFraction);
        fixture.GetDevice(GpuBackend.D3D12).Diagnostics.ValidationErrorCount.Should().Be(0);
        fixture.GetDevice(GpuBackend.Vulkan).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, SyntheticPreset.Noon)]
    [InlineData(GpuBackend.D3D12, SyntheticPreset.Dawn)]
    [InlineData(GpuBackend.D3D12, SyntheticPreset.Night)]
    [InlineData(GpuBackend.Vulkan, SyntheticPreset.Noon)]
    [InlineData(GpuBackend.Vulkan, SyntheticPreset.Dawn)]
    [InlineData(GpuBackend.Vulkan, SyntheticPreset.Night)]
    public void AddPasses_WhenRenderingAPresetThatShowsSky_ShouldDrawSkyAboveTerrain(GpuBackend backend, SyntheticPreset preset)
    {
        var image = Capture(backend, preset).Display;

        var top = CalculateMeanColor(SelectTopRow(image));
        var bottom = CalculateMeanColor(image.Skip((SyntheticScene.Height - 1) * SyntheticScene.Width));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Top row {top}, bottom row {bottom}."));

        Vector3.Distance(top, bottom).Should().BeGreaterThan(MinSkyToGroundDistance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheNoonPreset_ShouldShowABlueSkyAcrossTheTopRow(GpuBackend backend)
    {
        var sky = CalculateMeanColor(SelectTopRow(Capture(backend, SyntheticPreset.Noon).Luminance));

        var blueToRed = sky.Z / sky.X;

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noon sky {sky} cd/m², blue to red {blueToRed:F3}."));
        blueToRed.Should().BeGreaterThan(MinNoonSkyBlueToRed);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheDawnPreset_ShouldShowATwilightFarDarkerThanNoon(GpuBackend backend)
    {
        var noon = CalculateMeanLuminance(Capture(backend, SyntheticPreset.Noon).Luminance);
        var dawn = CalculateMeanLuminance(Capture(backend, SyntheticPreset.Dawn).Luminance);

        var ratio = noon / dawn;

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Mean luminance {noon:G5} cd/m² at noon, {dawn:G5} cd/m² at dawn, ratio {ratio:G4}."));
        ratio.Should().BeGreaterThan(MinNoonToDawnLuminance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheNightPreset_ShouldShowANightFarDarkerThanDawn(GpuBackend backend)
    {
        var dawn = CalculateMeanLuminance(Capture(backend, SyntheticPreset.Dawn).Luminance);
        var night = CalculateMeanLuminance(Capture(backend, SyntheticPreset.Night).Luminance);

        var ratio = dawn / night;

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Mean luminance {dawn:G5} cd/m² at dawn, {night:G5} cd/m² at night, ratio {ratio:G4}."));
        ratio.Should().BeGreaterThan(MinDawnToNightLuminance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheCavePreset_ShouldShowACeilingFarDarkerThanTheNoonSky(GpuBackend backend)
    {
        var sky = CalculateMeanLuminance(SelectTopRow(Capture(backend, SyntheticPreset.Noon).Luminance));
        var ceiling = CalculateMeanLuminance(SelectTopRow(Capture(backend, SyntheticPreset.Cave).Luminance));

        var ratio = sky / ceiling;

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Top row {sky:G5} cd/m² at noon, {ceiling:G5} cd/m² in the cave, ratio {ratio:G4}."));
        ratio.Should().BeGreaterThan(MinNoonSkyToCaveCeilingLuminance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenRenderingTheUnderwaterPreset_ShouldTintTheDisplayBlue(GpuBackend backend)
    {
        var mean = CalculateMeanColor(Capture(backend, SyntheticPreset.Underwater).Display);

        var blueToRed = mean.Z / mean.X;

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Underwater display mean {mean}, blue to red {blueToRed:F3}."));
        blueToRed.Should().BeGreaterThan(MinUnderwaterBlueToRed);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static IEnumerable<Vector4> SelectTopRow(IEnumerable<Vector4> image) => image.Take(SyntheticScene.Width);

    private static Vector3 CalculateMeanColor(IEnumerable<Vector4> texels)
    {
        var row = texels.ToList();
        var sum = row.Aggregate(Vector4.Zero, (total, texel) => total + texel);
        return new Vector3(sum.X, sum.Y, sum.Z) / row.Count;
    }

    private static float CalculateMeanLuminance(IEnumerable<Vector4> texels) => Vector3.Dot(CalculateMeanColor(texels), _lumaWeights);

    private PresetImage Capture(GpuBackend backend, SyntheticPreset preset)
    {
        using var scene = new SyntheticScene(fixture.GetDevice(backend), preset);
        scene.MakeFramesRepeatable();
        scene.RenderUntilMeshed();
        var frame = scene.CaptureFrame();
        var preExposure = DaylightModel.PreExposure(float.DegreesToRadians(scene.SunElevationDegrees));
        return new PresetImage(frame.Display, [.. frame.SceneColor.Select(texel => texel / preExposure)]);
    }
}
