using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneShadowTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const int PillarX = 8;
    private const int PillarZ = -6;
    private const int PillarHeight = 8;
    private const float GroundTop = 1.0f;
    private const float ShadowDistanceFromPillar = 1.6f;
    private const float CameraX = 8.0f;
    private const float SampleRadiusPixels = 1.0f;
    private const float MinShadowContrast = 2.0f;

    private static readonly Vector2 _pillarCenter = new(PillarX + 0.5f, PillarZ + 0.5f);
    private static readonly Vector3 _lumaWeights = new(0.2126f, 0.7152f, 0.0722f);

    public static TheoryData<GpuBackend, float> SunElevations { get; } = BackendTheoryData.CrossWith([30.0f, 45.0f, 70.0f]);

    [Theory]
    [MemberData(nameof(SunElevations))]
    public void AddPasses_WhenAPillarStandsInTheSun_ShouldDarkenTheGroundInItsShadow(GpuBackend backend, float sunElevationDegrees)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.SunElevationDegrees = sunElevationDegrees;
        BuildPillar(scene);
        scene.RenderUntilMeshed();

        var frame = scene.CaptureFrame();

        var awayFromSun = -Vector2.Normalize(new Vector2(scene.ToSun.X, scene.ToSun.Z));
        var shadowed = _pillarCenter + (awayFromSun * ShadowDistanceFromPillar);
        var shadowedLuminance = CalculateMeanLuminance(frame.SceneColor, new Vector3(shadowed.X, GroundTop, shadowed.Y));
        var openLuminance = CalculateMeanLuminance(frame.SceneColor, new Vector3((2.0f * CameraX) - shadowed.X, GroundTop, shadowed.Y));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Sun at {sunElevationDegrees} degrees: shadowed {shadowedLuminance:G5}, open {openLuminance:G5}, contrast {openLuminance / shadowedLuminance:F2}."));
        openLuminance.Should().BeGreaterThan(MinShadowContrast * shadowedLuminance);
        frame.PassNames.Should().Contain(["Shadow cascade 0", "Shadow cascade 3"]);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void BuildPillar(SyntheticScene scene)
    {
        for (var y = 1; y <= PillarHeight; y++)
        {
            scene.World.SetBlock(PillarX, y, PillarZ, SyntheticScene.Stone);
        }

        scene.World.GetOrCreateChunk(new(0, -1)).MarkDirty();
    }

    private static float CalculateMeanLuminance(IReadOnlyList<Vector4> texels, Vector3 world)
    {
        var center = SyntheticScene.ProjectToPixel(world);
        return Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= SampleRadiusPixels)
            .Average(index => Vector3.Dot(new Vector3(texels[index].X, texels[index].Y, texels[index].Z), _lumaWeights));
    }
}
