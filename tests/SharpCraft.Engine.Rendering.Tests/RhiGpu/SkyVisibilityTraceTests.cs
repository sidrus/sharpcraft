using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SkyVisibilityTraceTests(GpuDeviceFixture fixture)
{
    private const float DistanceTolerance = 1e-3f;
    private const float VisibilityTolerance = 1e-6f;
    private const float Escaped = -1.0f;
    private const float WorldHeight = 256.0f;
    private const float FloorBottom = 40.0f;
    private const float FloorTop = 44.0f;
    private const float RoofBottom = 48.0f;
    private const float RoofTop = 52.0f;
    private const float OddFloorTop = 63.0f;

    private static readonly Vector3[] _levelOrigins = [new(-32.0f, 32.0f, -32.0f), new(-64.0f, 0.0f, -64.0f), new(-128.0f, 0.0f, -128.0f)];

    private readonly Faker _faker = new();
    private readonly OccupancyClipmapWords _words = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_EmptyClipmapWithZeroTops_ShouldEscape(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-30.0f, 30.0f), _faker.Random.Float(34.0f, 94.0f), _faker.Random.Float(-30.0f, 30.0f));
        var probe = CreateProbe(0.0f) with { Position = position, Direction = CreateDirection(0.05f, 1.0f) };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(Escaped, DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_EmptyClipmapAndDownwardRay_ShouldReturnTheWorldFloorDistance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-8.0f, 8.0f), _faker.Random.Float(34.0f, 94.0f), _faker.Random.Float(-8.0f, 8.0f));
        var probe = CreateProbe(WorldHeight) with { Position = position, Direction = CreateDirection(-1.0f, -0.75f) };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(position.Y / -probe.Direction.Y, DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_OccupiedLevelZeroCellAlongTheRay_ShouldReturnItsEntryDistance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-8.0f, 8.0f), _faker.Random.Float(56.0f, 72.0f), _faker.Random.Float(-8.0f, 8.0f));
        var probe = CreateProbe(WorldHeight) with { Position = position, Direction = CreateObliqueDirection() };
        var cell = OccupyCell(0, position + (probe.Direction * _faker.Random.Float(3.0f, 20.0f)));

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(CalculateEntryDistance(probe, cell), DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_OccupiedLevelOneCellOutsideLevelZero_ShouldReturnItsEntryDistance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-3.0f, 3.0f), _faker.Random.Float(60.0f, 68.0f), _faker.Random.Float(-3.0f, 3.0f));
        var probe = CreateProbe(WorldHeight) with { Position = position, Direction = CreateAlongXDirection(0.9f) };
        var cell = OccupyCell(1, position + (probe.Direction * _faker.Random.Float(40.0f, 56.0f)));

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(CalculateEntryDistance(probe, cell), DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_OccupiedLevelTwoCellOutsideLevelOne_ShouldReturnItsEntryDistance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-2.0f, 2.0f), _faker.Random.Float(60.0f, 68.0f), _faker.Random.Float(-2.0f, 2.0f));
        var probe = CreateProbe(WorldHeight) with { Position = position, Direction = CreateAlongXDirection(0.95f) };
        var cell = OccupyCell(2, position + (probe.Direction * _faker.Random.Float(70.0f, 120.0f)));

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(CalculateEntryDistance(probe, cell), DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceOccupancy_UpwardRayAboveTheLastLevelTop_ShouldEscapePastOccupiedCells(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-8.0f, 8.0f), _faker.Random.Float(40.0f, 90.0f), _faker.Random.Float(-8.0f, 8.0f));
        var probe = CreateProbe(WorldHeight) with { Position = position, Direction = CreateDirection(0.9f, 1.0f) };
        probe = probe with { Level2 = probe.Level2 with { W = 100.0f } };
        OccupyCell(2, position + (probe.Direction * ((202.0f - position.Y) / probe.Direction.Y)));

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var distance = rig.Trace(probe);

        distance.Should().BeApproximately(Escaped, DistanceTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void EvaluateSkyVisibility_NoLevels_ShouldReturnOne(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var position = new Vector3(_faker.Random.Float(-30.0f, 30.0f), _faker.Random.Float(34.0f, 94.0f), _faker.Random.Float(-30.0f, 30.0f));
        var probe = CreatePixelProbe(WorldHeight) with { Position = position, Direction = Vector3.UnitY, LevelCount = 0 };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var visibility = rig.EvaluateVisibility(probe);

        visibility.Should().BeApproximately(1.0f, VisibilityTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void EvaluateSkyVisibility_UnderARoof_ShouldReturnZero(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        OccupyLayer(FloorBottom, FloorTop);
        OccupyLayer(RoofBottom, RoofTop);
        var position = new Vector3(_faker.Random.Float(-4.0f, 4.0f), _faker.Random.Float(RoofBottom - 1.0f, RoofBottom - 0.1f), _faker.Random.Float(-4.0f, 4.0f));
        var probe = CreatePixelProbe(WorldHeight) with { Position = position, Direction = Vector3.UnitY };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var visibility = rig.EvaluateVisibility(probe);

        visibility.Should().BeApproximately(0.0f, VisibilityTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void EvaluateSkyVisibility_SideNormalAboveAFloor_ShouldReturnHalf(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        OccupyLayer(FloorBottom, FloorTop);
        var position = new Vector3(_faker.Random.Float(-4.0f, 4.0f), FloorTop + _faker.Random.Float(0.01f, 0.1f), _faker.Random.Float(-4.0f, 4.0f));
        var probe = CreatePixelProbe(FloorTop) with { Position = position, Direction = Vector3.UnitX };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var visibility = rig.EvaluateVisibility(probe);

        visibility.Should().BeApproximately(0.5f, VisibilityTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12, 34.0f, 60.0f)]
    [InlineData(GpuBackend.D3D12, 68.0f, 124.0f)]
    [InlineData(GpuBackend.Vulkan, 34.0f, 60.0f)]
    [InlineData(GpuBackend.Vulkan, 68.0f, 124.0f)]
    public void EvaluateSkyVisibility_OpenFloorWithAnOddTopOutsideLevelZero_ShouldReturnOne(GpuBackend backend, float minimumX, float maximumX)
    {
        var device = fixture.GetDevice(backend);
        OccupyLayer(FloorBottom, OddFloorTop);
        var position = new Vector3(_faker.Random.Float(minimumX, maximumX), OddFloorTop + _faker.Random.Float(0.0f, 0.01f), _faker.Random.Float(-30.0f, 30.0f));
        var probe = CreatePixelProbe(WorldHeight) with { Position = position, Direction = Vector3.UnitY };

        using var rig = new SkyVisibilityProbeRig(device, _words);
        var visibility = rig.EvaluateVisibility(probe);

        visibility.Should().BeApproximately(1.0f, VisibilityTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static SkyVisibilityProbeConstants CreateProbe(float top) => new(
        new Vector4(_levelOrigins[0], top),
        new Vector4(_levelOrigins[1], top),
        new Vector4(_levelOrigins[2], top),
        Vector3.Zero,
        0,
        Vector3.UnitY,
        OccupancyClipmapWords.LevelCount,
        0,
        0,
        0,
        0);

    private static float CalculateEntryDistance(SkyVisibilityProbeConstants probe, (Vector3 Min, Vector3 Max) box)
    {
        var inverse = Vector3.One / probe.Direction;
        var toMin = (box.Min - probe.Position) * inverse;
        var toMax = (box.Max - probe.Position) * inverse;
        var near = Vector3.Min(toMin, toMax);
        return MathF.Max(near.X, MathF.Max(near.Y, near.Z));
    }

    private SkyVisibilityProbeConstants CreatePixelProbe(float top) => CreateProbe(top) with
    {
        PixelX = _faker.Random.UInt(0, 3839),
        PixelY = _faker.Random.UInt(0, 2159),
        FrameIndex = _faker.Random.UInt()
    };

    private Vector3 CreateDirection(float minimumY, float maximumY)
    {
        var y = _faker.Random.Float(minimumY, maximumY);
        var azimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var horizontal = MathF.Sqrt(1.0f - (y * y));
        return new Vector3(horizontal * MathF.Cos(azimuth), y, horizontal * MathF.Sin(azimuth));
    }

    private Vector3 CreateAlongXDirection(float minimumX)
    {
        var x = _faker.Random.Float(minimumX, 0.999f) * _faker.PickRandom(-1.0f, 1.0f);
        var angle = _faker.Random.Float(0.0f, MathF.Tau);
        var remainder = MathF.Sqrt(1.0f - (x * x));
        return new Vector3(x, remainder * MathF.Cos(angle), remainder * MathF.Sin(angle));
    }

    private Vector3 CreateObliqueDirection()
    {
        var components = _faker.Make(3, () => _faker.Random.Float(0.3f, 1.0f) * _faker.PickRandom(-1.0f, 1.0f));
        return Vector3.Normalize(new Vector3(components[0], components[1], components[2]));
    }

    private (Vector3 Min, Vector3 Max) OccupyCell(int level, Vector3 point)
    {
        var cellSize = (float)(1 << level);
        var scaled = (point - _levelOrigins[level]) / cellSize;
        var cell = new Vector3(MathF.Floor(scaled.X), MathF.Floor(scaled.Y), MathF.Floor(scaled.Z));
        _words.SetCell(level, (int)cell.X, (int)cell.Y, (int)cell.Z);
        var min = _levelOrigins[level] + (cell * cellSize);
        return (min, min + new Vector3(cellSize));
    }

    private void OccupyLayer(float bottom, float top)
    {
        for (var level = 0; level < OccupancyClipmapWords.LevelCount; level++)
        {
            var cellSize = (float)(1 << level);
            var first = Math.Max(0, (int)MathF.Floor((bottom - _levelOrigins[level].Y) / cellSize));
            var last = Math.Min(OccupancyClipmapWords.LevelSize, (int)MathF.Ceiling((top - _levelOrigins[level].Y) / cellSize));
            for (var y = first; y < last; y++)
            {
                for (var z = 0; z < OccupancyClipmapWords.LevelSize; z++)
                {
                    for (var x = 0; x < OccupancyClipmapWords.LevelSize; x++)
                    {
                        _words.SetCell(level, x, y, z);
                    }
                }
            }
        }
    }
}
