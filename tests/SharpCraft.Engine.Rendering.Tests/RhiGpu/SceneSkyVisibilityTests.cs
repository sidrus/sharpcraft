using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Universe;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Numerics;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneSkyVisibilityTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const float MaxSealedChamberRatio = 0.1f;
    private const float MaxOpenGroundChange = 0.01f;
    private const float MinRooflessChamberRatio = 0.2f;
    private const float GroundTop = 1.0f;
    private const float GroundRadiusPixels = 3.0f;

    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheCaveChamberIsSealed_ShouldRemoveItsSkyAmbient(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateUnlitCave(device);
        scene.Settings.UseSkyVisibility = false;
        var visible = MeasureChamberLuminance(scene);
        scene.Settings.UseSkyVisibility = true;

        var occluded = MeasureChamberLuminance(scene);

        var ratio = occluded / visible;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Chamber {visible:G5} cd/m² without sky visibility, {occluded:G5} cd/m² with it, ratio {ratio:G4}."));
        ratio.Should().BeLessThan(MaxSealedChamberRatio);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenGroundIsOpenToTheSky_ShouldKeepItsLuminance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        var ground = new Vector3(_faker.Random.Float(7.0f, 9.0f), GroundTop, _faker.Random.Float(-6.0f, -4.0f));
        var texels = SelectTexels(SyntheticScene.ProjectToPixel(ground), GroundRadiusPixels);
        scene.Settings.UseSkyVisibility = false;
        var visible = MeasureLuminance(scene, texels);
        scene.Settings.UseSkyVisibility = true;

        var traced = MeasureLuminance(scene, texels);

        var change = MathF.Abs(traced - visible) / visible;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Ground at {ground}: {visible:G6} cd/m² without sky visibility, {traced:G6} cd/m² with it, change {change:P3}."));
        change.Should().BeLessThan(MaxOpenGroundChange);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenTheCaveRoofIsRemoved_ShouldReturnSkyAmbientToTheChamber(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = CreateUnlitCave(device);
        scene.SunElevationDegrees = _faker.Random.Float(-6.0f, -1.0f);
        MeasureChamberLuminance(scene);
        RemoveRoof(scene);

        var traced = MeasureChamberLuminance(scene);

        scene.Settings.UseSkyVisibility = false;
        var visible = MeasureChamberLuminance(scene);
        var ratio = traced / visible;
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Roofless chamber {visible:G5} cd/m² without sky visibility, {traced:G5} cd/m² with it, ratio {ratio:G4}."));
        ratio.Should().BeGreaterThan(MinRooflessChamberRatio);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static SyntheticScene CreateUnlitCave(IGpuDevice device)
    {
        var scene = new SyntheticScene(device, SyntheticPreset.Cave);
        scene.MakeFramesRepeatable();
        scene.PointLights = [];
        return scene;
    }

    private static void RemoveRoof(SyntheticScene scene)
    {
        var shell = SyntheticScene.CaveShell;
        for (var x = shell.Min.X; x <= shell.Max.X; x++)
        {
            for (var z = shell.Min.Z; z <= shell.Max.Z; z++)
            {
                scene.World.SetBlock(x, shell.Max.Y, z, SyntheticScene.Air);
            }
        }

        for (var chunkX = ChunkCoords.ToChunk(shell.Min.X); chunkX <= ChunkCoords.ToChunk(shell.Max.X); chunkX++)
        {
            for (var chunkZ = ChunkCoords.ToChunk(shell.Min.Z); chunkZ <= ChunkCoords.ToChunk(shell.Max.Z); chunkZ++)
            {
                scene.World.GetOrCreateChunk(new Vector2<int>(chunkX, chunkZ)).MarkDirty();
            }
        }
    }

    private static float MeasureChamberLuminance(SyntheticScene scene) =>
        MeasureLuminance(scene, [.. Enumerable.Range(SyntheticScene.Width * (SyntheticScene.Height / 2), SyntheticScene.Width * (SyntheticScene.Height / 2))]);

    private static float MeasureLuminance(SyntheticScene scene, IReadOnlyList<int> texels)
    {
        scene.RenderUntilMeshed();
        var frame = scene.CaptureFrame();
        var mean = texels.Average(index => Vector3.Dot(new Vector3(frame.SceneColor[index].X, frame.SceneColor[index].Y, frame.SceneColor[index].Z), _lumaWeights));
        return mean / frame.PreExposure;
    }

    private static List<int> SelectTexels(Vector2 center, float radius) =>
        Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= radius)
            .ToList();
}
