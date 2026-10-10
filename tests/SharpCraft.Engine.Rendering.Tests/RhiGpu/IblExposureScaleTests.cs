using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class IblExposureScaleTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float GroundTop = 1.0f;
    private const float GroundRadiusPixels = 3.0f;
    private const float SubBakeMoveDegrees = 0.5f;
    private const float RatioTolerance = 0.01f;
    private const int PoolMinX = 6;
    private const int PoolMaxX = 10;
    private const int PoolMinZ = -7;
    private const int PoolMaxZ = -4;
    private const int PoolY = 1;

    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);
    private static readonly Vector3 _poolCenter = new(8.5f, 2.0f, -5.5f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenThePreExposureChangesWithoutARebake_ShouldScaleTheIblAmbientByTheNewPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.Settings.UseIbl = true;
        var bakedElevation = _faker.Random.Float(-6.0f, -2.0f);
        scene.SunElevationDegrees = bakedElevation;
        scene.AdaptedExposureOverride = CalculatePreExposure(bakedElevation);
        scene.RenderUntilMeshed();
        var baked = scene.CaptureFrame().SceneColor;
        scene.SunElevationDegrees = bakedElevation + SubBakeMoveDegrees;
        scene.AdaptedExposureOverride = CalculatePreExposure(bakedElevation + SubBakeMoveDegrees);

        var rescaled = scene.CaptureFrame().SceneColor;

        var ground = SelectTexels(SyntheticScene.ProjectToPixel(new Vector3(_faker.Random.Float(6.0f, 10.0f), GroundTop, _faker.Random.Float(-8.0f, -5.0f))));
        var expected = CalculatePreExposure(bakedElevation + SubBakeMoveDegrees) / CalculatePreExposure(bakedElevation);
        var ratio = CalculateMeanLuminance(rescaled, ground) / CalculateMeanLuminance(baked, ground);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Sun at {bakedElevation:F2} degrees, luminance ratio {ratio:G5}, pre-exposure ratio {expected:G5}."));
        ratio.Should().BeApproximately(expected, expected * RatioTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenThePreExposureChangesWithoutARebake_ShouldReflectTheSkyInTheWaterAsAFrameBakedAtTheNewPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var elevation = _faker.Random.Float(-6.0f, -2.0f);
        var bakedPreExposure = CalculatePreExposure(elevation);
        var shownPreExposure = bakedPreExposure * _faker.Random.Float(4.0f, 8.0f);
        using var rescaledScene = CreatePoolScene(device, elevation, bakedPreExposure);
        rescaledScene.AdaptedExposureOverride = shownPreExposure;
        var rescaled = rescaledScene.CaptureFrame().SceneColor;
        using var bakedScene = CreatePoolScene(device, elevation, shownPreExposure);

        var baked = bakedScene.CaptureFrame().SceneColor;

        var pool = SelectTexels(SyntheticScene.ProjectToPixel(_poolCenter));
        var ratio = CalculateMeanLuminance(rescaled, pool) / CalculateMeanLuminance(baked, pool);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Sun at {elevation:F2} degrees, water luminance ratio {ratio:G5}."));
        ratio.Should().BeApproximately(1.0f, RatioTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static SyntheticScene CreatePoolScene(IGpuDevice device, float elevationDegrees, float preExposure)
    {
        var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.Settings.UseIbl = true;
        scene.SunElevationDegrees = elevationDegrees;
        scene.AdaptedExposureOverride = preExposure;
        for (var x = PoolMinX; x <= PoolMaxX; x++)
        {
            for (var z = PoolMinZ; z <= PoolMaxZ; z++)
            {
                scene.World.SetBlock(x, PoolY, z, SyntheticScene.Water);
            }
        }

        scene.RenderUntilMeshed();
        return scene;
    }

    private static float CalculatePreExposure(float elevationDegrees) => DaylightModel.PreExposure(float.DegreesToRadians(elevationDegrees));

    private static List<int> SelectTexels(Vector2 center) =>
        Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= GroundRadiusPixels)
            .ToList();

    private static float CalculateMeanLuminance(IReadOnlyList<Vector4> texels, IReadOnlyList<int> indices) =>
        indices.Average(index => Vector3.Dot(new Vector3(texels[index].X, texels[index].Y, texels[index].Z), _lumaWeights));
}
