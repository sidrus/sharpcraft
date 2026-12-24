using System.Globalization;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SceneWaterTests(GpuDeviceFixture fixture, ITestOutputHelper output)
{
    private const int PoolMinX = 6;
    private const int PoolMaxX = 10;
    private const int PoolMinZ = -7;
    private const int PoolMaxZ = -4;
    private const int PoolY = 1;
    private const float SampleRadiusPixels = 3.0f;
    private const float MinMeanChange = 0.02f;

    private static readonly Vector3 _poolCenter = new(8.5f, 2.0f, -5.5f);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenAWaterPoolIsInView_ShouldBlendFiniteWaterOverTheGround(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new SyntheticScene(device);
        scene.MakeFramesRepeatable();
        scene.RenderUntilMeshed();
        var dry = scene.CaptureFrame();
        FillPool(scene);
        scene.RenderUntilMeshed();

        var wet = scene.CaptureFrame();

        var pool = SelectTexels(SyntheticScene.ProjectToPixel(_poolCenter));
        var meanChange = pool.Average(index => CalculateLargestChannelDifference(dry.Display[index], wet.Display[index]));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Mean display change over {pool.Count} pool texels {meanChange:F4}."));
        meanChange.Should().BeGreaterThan(MinMeanChange);
        scene.Chunks.WaterMeshes.Should().ContainSingle();
        wet.PassNames.Should().Contain(["Opaque snapshot", "Hi-Z build", "Water"]);
        wet.SceneColor.Count(texel => !(float.IsFinite(texel.X) && float.IsFinite(texel.Y) && float.IsFinite(texel.Z) && float.IsFinite(texel.W))).Should().Be(0);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void FillPool(SyntheticScene scene)
    {
        for (var x = PoolMinX; x <= PoolMaxX; x++)
        {
            for (var z = PoolMinZ; z <= PoolMaxZ; z++)
            {
                scene.World.SetBlock(x, PoolY, z, SyntheticScene.Water);
            }
        }

        scene.World.GetOrCreateChunk(new(0, -1)).MarkDirty();
    }

    private static List<int> SelectTexels(Vector2 center) =>
        Enumerable.Range(0, SyntheticScene.Width * SyntheticScene.Height)
            .Where(index => Vector2.Distance(new Vector2((index % SyntheticScene.Width) + 0.5f, (index / SyntheticScene.Width) + 0.5f), center) <= SampleRadiusPixels)
            .ToList();

    private static float CalculateLargestChannelDifference(Vector4 first, Vector4 second)
    {
        var difference = Vector4.Abs(first - second);
        return MathF.Max(MathF.Max(difference.X, difference.Y), difference.Z);
    }
}
