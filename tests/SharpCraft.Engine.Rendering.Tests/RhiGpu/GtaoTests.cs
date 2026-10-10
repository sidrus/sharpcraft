using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class GtaoTests(GpuDeviceFixture fixture)
{
    private const float DepthTolerance = 1e-4f;
    private const float OpenGroundMinimum = 0.95f;
    private const float BlockBaseMaximum = 0.9f;
    private const float BlockFrontFace = 0.5f;
    private const int BlockBaseSamples = 32;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForAGroundPointInFrontOfTheBlock_ShouldStoreTheDepthTheViewProjectionGives(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var texel = scene.FindTexel(new Vector3(_faker.Random.Float(-4.0f, 4.0f), 0.0f, _faker.Random.Float(2.0f, 8.0f)));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Depth, texel).Should().BeApproximately(scene.CalculateGroundDepth(texel), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhereTheBlockIsCutOut_ShouldStoreTheDepthOfTheGroundBehindIt(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device) { CutOutBlock = true };
        var texel = scene.FindTexel(new Vector3(_faker.Random.Float(-0.4f, 0.4f), _faker.Random.Float(0.1f, 0.9f), BlockFrontFace));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Depth, texel).Should().BeApproximately(scene.CalculateGroundDepth(texel), DepthTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForTheSkyAlongTheTopRow_ShouldStoreTheClearedDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        frame.Depth.Take(GtaoScene.Width).Select(texel => texel.X).Should().AllSatisfy(depth => depth.Should().Be(0.0f));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhereTheDepthIsCleared_ShouldStoreNoOcclusion(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var sky = frame.Depth
            .Select((texel, index) => (texel.X, index))
            .Where(texel => texel.X == 0.0f)
            .Select(texel => frame.Occlusion[texel.index].X)
            .ToList();
        sky.Should().NotBeEmpty();
        sky.Should().AllSatisfy(occlusion => occlusion.Should().Be(1.0f));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForOpenFlatGroundFarFromTheBlock_ShouldStoreAlmostNoOcclusion(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var side = _faker.PickRandom(-1.0f, 1.0f);
        var texel = scene.FindTexel(new Vector3(side * _faker.Random.Float(3.0f, 5.0f), 0.0f, _faker.Random.Float(2.0f, 6.0f)));

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        Read(frame.Occlusion, texel).Should().BeGreaterThanOrEqualTo(OpenGroundMinimum);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForTheGroundAlongTheBlockBase_ShouldStoreVisibleOcclusion(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new GtaoScene(device);
        var gap = _faker.Random.Float(0.02f, 0.1f);
        var texels = Enumerable
            .Range(0, BlockBaseSamples)
            .Select(sample => scene.FindTexel(new Vector3(-0.3f + (0.6f * sample / (BlockBaseSamples - 1)), 0.0f, BlockFrontFace + gap)))
            .Distinct()
            .ToList();

        var frame = scene.Render(_faker.Random.Int(0, 1000));

        var ground = texels
            .Where(texel => MathF.Abs(Read(frame.Depth, texel) - scene.CalculateGroundDepth(texel)) < DepthTolerance)
            .ToList();
        ground.Should().NotBeEmpty();
        ground.Average(texel => Read(frame.Occlusion, texel)).Should().BeLessThan(BlockBaseMaximum);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float Read(Vector4[] texels, (int X, int Y) texel) => texels[(texel.Y * GtaoScene.Width) + texel.X].X;
}
