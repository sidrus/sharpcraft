using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneRenderScaleTests(GpuDeviceFixture fixture)
{
    private const float HalfScale = 0.5f;
    private const int TileSize = 16;
    private const int TemporalFrames = 8;
    private const float MaxMeanTileDifference = 0.03f;
    private const float MinInterpolatedStep = 0.1f;

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_AtHalfRenderScale_ShouldRenderTheSceneAtHalfTheOutputSize(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.Settings.RenderScale = HalfScale;

        var frame = scene.CaptureFrame();

        frame.SceneSize.Should().Be(new Extent2D(80, 48));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_AtHalfRenderScale_ShouldDisplayTheSameViewAsFullScale(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        var fullScale = scene.RenderUntilMeshed();
        scene.Settings.RenderScale = HalfScale;

        var halfScale = scene.RenderUntilMeshed();

        CalculateMeanTileDifference(fullScale, halfScale).Should().BeLessThan(MaxMeanTileDifference);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheRenderScaleChangesUnderTemporalAntialiasing_ShouldKeepDisplayingTheSameView(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.RenderUntilMeshed();
        var before = RenderFrames(scene);
        scene.Settings.RenderScale = HalfScale;

        var after = RenderFrames(scene);

        CalculateMeanTileDifference(before, after).Should().BeLessThan(MaxMeanTileDifference);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_AtHalfRenderScale_ShouldInterpolateWithinTheOutputTexelsOfOneSceneTexel(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.Settings.RenderScale = HalfScale;

        var display = scene.RenderUntilMeshed();

        FindLargestStepInsideSceneTexels(display).Should().BeGreaterThan(MinInterpolatedStep);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float FindLargestStepInsideSceneTexels(Vector4[] display) =>
        display
            .Chunk(2)
            .Max(pair => Vector4.Distance(pair[0], pair[1]));

    private static Vector4[] RenderFrames(SyntheticScene scene) =>
        Enumerable.Range(0, TemporalFrames)
            .Select(_ => scene.RenderFrame())
            .Last();

    private static float CalculateMeanTileDifference(Vector4[] first, Vector4[] second) =>
        CalculateTileMeans(first)
            .Zip(CalculateTileMeans(second), Vector3.Distance)
            .Average();

    private static List<Vector3> CalculateTileMeans(Vector4[] image) =>
        image
            .Select((texel, index) => (Texel: texel, Tile: (index % SyntheticScene.Width / TileSize, index / SyntheticScene.Width / TileSize)))
            .GroupBy(entry => entry.Tile)
            .OrderBy(group => group.Key)
            .Select(group => new Vector3(group.Average(entry => entry.Texel.X), group.Average(entry => entry.Texel.Y), group.Average(entry => entry.Texel.Z)))
            .ToList();
}
