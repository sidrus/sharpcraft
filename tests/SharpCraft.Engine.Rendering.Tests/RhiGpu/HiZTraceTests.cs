using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class HiZTraceTests(GpuDeviceFixture fixture)
{
    private const uint MaxIterations = 64;
    private const uint FarWallIterations = 40;
    private const int FarWallWidth = 1024;
    private const int FarWallStart = 1008;
    private const float StartTexel = 2.5f;
    private const float TexelTolerance = 1.0f;
    private const float DepthTolerance = 1e-6f;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceHiZ_WhenTheRayPassesBehindTheWallWithinTheThickness_ShouldHitAtTheWallsEdge(GpuBackend backend)
    {
        var scene = CreateScene(_faker.Random.Int(96, 256));
        var overshoot = _faker.Random.Float(0.2f, 1.0f);
        var thickness = overshoot * _faker.Random.Float(1.5f, 3.0f);

        var hit = Trace(backend, scene, CreateRayBehindWall(scene, overshoot) with { Thickness = thickness, MaxIterations = MaxIterations });

        hit.Found.Should().Be(1);
        (hit.Uv.X * scene.Size.Width).Should().BeApproximately(scene.WallStart, TexelTolerance);
        hit.Depth.Should().BeApproximately(scene.WallDepth, scene.WallDepth * DepthTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceHiZ_WhenTheThicknessIsSmallerThanTheOvershoot_ShouldNotHit(GpuBackend backend)
    {
        var scene = CreateScene(_faker.Random.Int(96, 256));
        var overshoot = _faker.Random.Float(0.2f, 1.0f);
        var thickness = overshoot * _faker.Random.Float(0.1f, 0.6f);

        var hit = Trace(backend, scene, CreateRayBehindWall(scene, overshoot) with { Thickness = thickness, MaxIterations = MaxIterations });

        hit.Found.Should().Be(0);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceHiZ_WhenTheRayCrossesOnlySky_ShouldNotHit(GpuBackend backend)
    {
        var scene = CreateScene(_faker.Random.Int(96, 256));
        var start = new Vector3(StartTexel / scene.Size.Width, scene.RowUv, 2.0f * scene.WallDepth);
        var end = new Vector3((scene.WallStart - 2.0f) / scene.Size.Width, scene.RowUv, 0.5f * scene.WallDepth);

        var hit = Trace(backend, scene, CreateRay(scene, start, end));

        hit.Found.Should().Be(0);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceHiZ_WhenTheRayLeavesTheScreen_ShouldNotHit(GpuBackend backend)
    {
        var scene = CreateScene(_faker.Random.Int(96, 256));
        var start = new Vector3(0.5f * scene.WallStart / scene.Size.Width, scene.RowUv, 2.0f * scene.WallDepth);
        var end = new Vector3(-0.25f, scene.RowUv, 2.0f * scene.WallDepth);

        var hit = Trace(backend, scene, CreateRay(scene, start, end));

        hit.Found.Should().Be(0);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceHiZ_WhenAWallStandsAtTheFarEndOfAWideImage_ShouldHitWithinFortyIterations(GpuBackend backend)
    {
        var scene = CreateScene(FarWallWidth, FarWallStart);
        var crossing = _faker.Random.Float(FarWallStart + 2.0f, FarWallWidth - 6.0f);
        var startDepth = 2.0f * scene.WallDepth;
        var endTexel = FarWallWidth - 2.0f;
        var endDepth = startDepth + ((scene.WallDepth - startDepth) * (endTexel - StartTexel) / (crossing - StartTexel));
        var start = new Vector3(StartTexel / FarWallWidth, scene.RowUv, startDepth);
        var end = new Vector3(endTexel / FarWallWidth, scene.RowUv, endDepth);

        var hit = Trace(backend, scene, CreateRay(scene, start, end) with { Thickness = _faker.Random.Float(0.5f, 2.0f), MaxIterations = FarWallIterations });

        hit.Found.Should().Be(1);
        (hit.Uv.X * FarWallWidth).Should().BeApproximately(crossing, TexelTolerance);
        hit.Depth.Should().BeApproximately(scene.WallDepth, scene.WallDepth * DepthTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static HiZTraceProbeConstants CreateRay(HiZWallScene scene, Vector3 start, Vector3 end) =>
        new(start, scene.Near, end, 1.0f, Vector2.Zero, 0, MaxIterations, 0, 0);

    private static HiZTraceProbeConstants CreateRayBehindWall(HiZWallScene scene, float overshoot)
    {
        var startDepth = 2.0f * scene.WallDepth;
        var edgeDepth = scene.Near / (scene.WallDistance + overshoot);
        var endTexel = scene.WallStart + 4.0f;
        var endDepth = startDepth + ((edgeDepth - startDepth) * (endTexel - StartTexel) / (scene.WallStart - StartTexel));
        var start = new Vector3(StartTexel / scene.Size.Width, scene.RowUv, startDepth);
        var end = new Vector3(endTexel / scene.Size.Width, scene.RowUv, endDepth);
        return CreateRay(scene, start, end);
    }

    private HiZWallScene CreateScene(int width) => CreateScene(width, _faker.Random.Int(width / 2, width - 16));

    private HiZWallScene CreateScene(int width, int wallStart)
    {
        var size = new Extent2D(width, _faker.Random.Int(4, 64));
        var near = _faker.Random.Float(0.05f, 0.5f);
        var distance = _faker.Random.Float(5.0f, 50.0f);
        var row = _faker.Random.Int(0, size.Height - 1);
        return new HiZWallScene(size, wallStart, near, distance, (row + 0.5f) / size.Height);
    }

    private HiZTraceHit Trace(GpuBackend backend, HiZWallScene scene, HiZTraceProbeConstants constants)
    {
        using var rig = new HiZRig(fixture.GetDevice(backend));
        return rig.Trace(scene.Size, scene.CreateDepths(), constants);
    }
}
