using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneLightingTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float GroundTop = 1.0f;
    private const float LightHeight = 0.3f;
    private const float LightRange = 2.0f;
    private const float LightIlluminanceToSun = 4.0f;
    private const float NearRadiusPixels = 2.0f;
    private const float FarRadiusPixels = 40.0f;
    private const float MinNearBrightening = 1.5f;
    private const float SceneColorTolerance = 1e-3f;
    private const float MinAmbientChange = 0.05f;
    private const float FaceRadiusPixels = 1.0f;

    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);
    private static readonly Vector3[] _sunlessFaceCenters = [new(4.5f, 3.5f, 6.0f), new(12.5f, 2.5f, 10.0f)];
    private static readonly byte[] _white = [255, 255, 255, 255];

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenAPointLightSitsAboveTheGround_ShouldBrightenOnlyTheGroundAroundIt(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.RenderUntilMeshed();
        var unlit = scene.CaptureFrame().SceneColor;
        var position = new Vector3(_faker.Random.Float(6.0f, 10.0f), GroundTop + LightHeight, _faker.Random.Float(-8.0f, -5.0f));
        var flux = 4.0f * MathF.PI * LightIlluminanceToSun * scene.SunIlluminance * LightHeight * LightHeight;
        scene.PointLights = [new PointLightData(position, Vector3.One, flux, LightRange)];

        var lit = scene.CaptureFrame().SceneColor;

        var center = SyntheticScene.ProjectToPixel(position with { Y = GroundTop });
        var near = SelectTexels(center, distance => distance <= NearRadiusPixels);
        var far = SelectTexels(center, distance => distance > FarRadiusPixels);
        var brightening = CalculateMeanLuminance(lit, near) / CalculateMeanLuminance(unlit, near);
        var largestFarChange = far.Max(index => CalculateLargestChannelDifference(lit[index], unlit[index]));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Light at {position}, pixel {center}, brightening {brightening:F3}, largest far change {largestFarChange:G3}."));
        brightening.Should().BeGreaterThan(MinNearBrightening);
        far.Select(index => lit[index]).ToList().ShouldBeApproximately(far.Select(index => unlit[index]).ToList(), SceneColorTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenIblIsEnabled_ShouldShadeFacesAwayFromTheSunWithFiniteIblAmbient(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.Settings.UseIbl = false;
        scene.RenderUntilMeshed();
        var fallback = scene.CaptureFrame();
        scene.Settings.UseIbl = true;

        var ibl = scene.CaptureFrame();

        var shaded = _sunlessFaceCenters
            .SelectMany(center => SelectTexels(SyntheticScene.ProjectToPixel(center), distance => distance <= FaceRadiusPixels))
            .ToList();
        var fallbackLuminance = CalculateMeanLuminance(fallback.SceneColor, shaded);
        var iblLuminance = CalculateMeanLuminance(ibl.SceneColor, shaded);
        var change = MathF.Abs(iblLuminance - fallbackLuminance) / fallbackLuminance;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Ambient luminance {fallbackLuminance:G5} with the fallback, {iblLuminance:G5} with IBL."));
        change.Should().BeGreaterThan(MinAmbientChange);
        ibl.SceneColor.Count(texel => !(float.IsFinite(texel.X) && float.IsFinite(texel.Y) && float.IsFinite(texel.Z))).Should().Be(0);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenAStaticMeshIsPlacedInView_ShouldDrawItInsideTheTerrainPass(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.RenderUntilMeshed();
        var without = scene.CaptureFrame();
        var mesh = scene.AddStaticMesh(CreateGlowingQuad(), new RgbaImage(1, 1, _white));
        var position = new Vector3(_faker.Random.Float(7.0f, 9.0f), GroundTop, _faker.Random.Float(-8.0f, -6.0f));
        mesh.Place(position);

        var with = scene.CaptureFrame();

        var glow = CalculateLuminance(with.Display[ToIndex(SyntheticScene.ProjectToPixel(position + new Vector3(0.0f, 0.5f, 0.0f)))]);
        var brightestTerrain = Enumerable.Range((SyntheticScene.Height / 2) * SyntheticScene.Width, (SyntheticScene.Height / 2) * SyntheticScene.Width)
            .Max(index => CalculateLuminance(without.Display[index]));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Glow {glow:F4}, brightest terrain {brightestTerrain:F4}."));
        glow.Should().BeGreaterThan(brightestTerrain);
        with.PassNames.Should().Equal(without.PassNames);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float[] CreateGlowingQuad()
    {
        Vector3[] corners = [new(-0.5f, 0.0f, 0.0f), new(-0.5f, 1.0f, 0.0f), new(0.5f, 1.0f, 0.0f), new(-0.5f, 0.0f, 0.0f), new(0.5f, 1.0f, 0.0f), new(0.5f, 0.0f, 0.0f)];
        return [.. corners.SelectMany(corner => new[] { corner.X, corner.Y, corner.Z, 0.5f, 1.0f, 0.0f, 0.0f, -1.0f })];
    }

    private static List<int> SelectTexels(Vector2 center, Func<float, bool> predicate) =>
        Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => predicate(Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center)))
            .ToList();

    private static float CalculateLargestChannelDifference(Vector4 first, Vector4 second)
    {
        var difference = Vector4.Abs(first - second);
        return MathF.Max(MathF.Max(difference.X, difference.Y), difference.Z);
    }

    private static int ToIndex(Vector2 pixel) => ((int)pixel.Y * SyntheticScene.Width) + (int)pixel.X;

    private static float CalculateLuminance(Vector4 texel) => Vector3.Dot(new Vector3(texel.X, texel.Y, texel.Z), _lumaWeights);

    private static float CalculateMeanLuminance(IReadOnlyList<Vector4> texels, IReadOnlyList<int> indices) =>
        indices.Average(index => CalculateLuminance(texels[index]));
}
