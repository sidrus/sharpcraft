using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ParallaxTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1e-4f;
    private const int LayerCount = 2;
    private const byte SurfaceHeight = 255;
    private const byte DeepestHeight = 0;
    private const byte HalfHeight = 128;
    private const float StepBoundary = 0.5f;
    private const float GrazingFadeStart = 0.5f;
    private const float GrazingFadeEnd = 0.2f;
    private const float SteepestView = 0.95f;
    private const float FlattestView = 0.02f;

    private static readonly (float Min, float Max) _fullCircle = (0f, MathF.Tau);
    private static readonly (float Min, float Max) _beforeTheFade = (GrazingFadeStart, SteepestView);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void CalculateCotangentFrame_WhenPositionAndUvAreLinearInScreenPosition_ShouldReturnTheUvAxes(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var rotation = Quaternion.CreateFromYawPitchRoll(CreateAngle(), CreateAngle(), CreateAngle());
        var tangent = Vector3.Transform(Vector3.UnitX, rotation);
        var bitangent = Vector3.Transform(Vector3.UnitY, rotation);
        var normal = Vector3.Transform(Vector3.UnitZ, rotation) * _faker.PickRandom(-1f, 1f);
        var worldPerU = _faker.Random.Float(0.5f, 2f);
        var worldPerV = _faker.Random.Float(0.5f, 2f);
        var angle = CreateAngle();
        var uvPerPixelX = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * _faker.Random.Float(0.02f, 0.1f);
        var uvPerPixelY = new Vector2(-MathF.Sin(angle), MathF.Cos(angle)) * _faker.Random.Float(0.02f, 0.1f) * _faker.PickRandom(-1f, 1f);
        var constants = new ParallaxProbeConstants(
            CreateVector(8f),
            0f,
            MapToWorld(uvPerPixelX),
            0,
            MapToWorld(uvPerPixelY),
            0f,
            normal,
            0,
            Vector3.Zero,
            0,
            new Vector2(_faker.Random.Float(), _faker.Random.Float()),
            uvPerPixelX,
            uvPerPixelY);

        var frame = new ParallaxProbeRig(new GpuProbe(device)).DrawFrame(constants);

        frame[0].ShouldBeApproximately(RepeatPerPixel(new Vector4(tangent, 0f)), Tolerance);
        frame[1].ShouldBeApproximately(RepeatPerPixel(new Vector4(bitangent, 0f)), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);

        Vector3 MapToWorld(Vector2 uvDelta) => (tangent * worldPerU * uvDelta.X) - (bitangent * worldPerV * uvDelta.Y);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheHeightIsTheSurface_ShouldReturnTheUv(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var constants = CreateTraceConstants(CreateObliqueView(_beforeTheFade, _fullCircle));

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(SurfaceHeight, SurfaceHeight)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, Vector2.Zero), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheViewIsHeadOn_ShouldReturnTheUv(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var height = _faker.Random.Byte();
        var constants = CreateTraceConstants(Vector3.UnitZ);

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(height, height)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, Vector2.Zero), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheHeightIsTheDeepest_ShouldShiftTheUvByTheFullDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var constants = CreateTraceConstants(CreateObliqueView(_beforeTheFade, _fullCircle));

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(DeepestHeight, DeepestHeight)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, CalculateFullShift(constants)), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheViewIsWithinTheGrazingFade_ShouldScaleTheFullShiftByTheFade(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var view = CreateObliqueView((GrazingFadeEnd, GrazingFadeStart), _fullCircle);
        var constants = CreateTraceConstants(view);
        var fade = (view.Z - GrazingFadeEnd) / (GrazingFadeStart - GrazingFadeEnd);

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(DeepestHeight, DeepestHeight)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, CalculateFullShift(constants) * fade), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheViewIsFlatterThanTheGrazingFade_ShouldReturnTheUv(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var constants = CreateTraceConstants(CreateObliqueView((FlattestView, GrazingFadeEnd), _fullCircle));

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(DeepestHeight, DeepestHeight)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, Vector2.Zero), Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TraceParallaxOcclusion_WhenTheRayMeetsAHalfHighStep_ShouldStopAtTheStep(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var view = CreateObliqueView(_beforeTheFade, (MathF.PI * 0.6f, MathF.PI * 1.4f));
        var traced = CreateTraceConstants(view);
        var fullShift = CalculateFullShift(traced);
        var wallFraction = _faker.Random.Float(0.6f, 0.9f);
        var constants = traced with
        {
            UvOrigin = new Vector2(StepBoundary - (wallFraction * fullShift.X), _faker.Random.Float()),
            UvPerPixelX = new Vector2(0f, traced.UvPerPixelX.Y),
            UvPerPixelY = new Vector2(0f, traced.UvPerPixelY.Y)
        };
        var stepCount = (int)float.Lerp(constants.MaxSteps, constants.MinSteps, view.Z);

        var uvs = new ParallaxProbeRig(new GpuProbe(device)).Trace(CreateHeightLayers(constants, CreateRows(DeepestHeight, HalfHeight)), constants);

        uvs.ShouldBeApproximately(CalculateUvs(constants, fullShift * wallFraction), (fullShift.Length() / stepCount) + Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector2 CalculateFullShift(ParallaxProbeConstants constants) =>
        new Vector2(-constants.ViewTangent.X, constants.ViewTangent.Y) * constants.Depth / constants.ViewTangent.Z;

    private static List<Vector4> CalculateUvs(ParallaxProbeConstants constants, Vector2 shift) =>
        Enumerable.Range(0, ParallaxProbeRig.Size * ParallaxProbeRig.Size)
            .Select(pixel => constants.UvOrigin
                + (constants.UvPerPixelX * ((pixel % ParallaxProbeRig.Size) + 0.5f))
                + (constants.UvPerPixelY * ((pixel / ParallaxProbeRig.Size) + 0.5f))
                + shift)
            .Select(uv => new Vector4(uv, 0f, 0f))
            .ToList();

    private static List<Vector4> RepeatPerPixel(Vector4 texel) => Enumerable.Repeat(texel, ParallaxProbeRig.Size * ParallaxProbeRig.Size).ToList();

    private static IReadOnlyList<byte[][]> CreateHeightLayers(ParallaxProbeConstants constants, byte[][] tracedRows) =>
        Enumerable.Range(0, LayerCount)
            .Select(layer => layer == (int)constants.Layer
                ? tracedRows
                : tracedRows.Select(row => row.Select(alpha => (byte)(byte.MaxValue - alpha)).ToArray()).ToArray())
            .ToList();

    private ParallaxProbeConstants CreateTraceConstants(Vector3 viewTangent)
    {
        var minSteps = _faker.Random.UInt(16, 32);
        return new ParallaxProbeConstants(
            Vector3.Zero,
            _faker.Random.Float(0.05f, 0.3f),
            Vector3.Zero,
            0,
            Vector3.Zero,
            _faker.Random.Int(0, LayerCount - 1),
            Vector3.Zero,
            minSteps,
            viewTangent,
            minSteps + _faker.Random.UInt(0, 32),
            new Vector2(_faker.Random.Float(), _faker.Random.Float()),
            CreateUvPerPixel(),
            CreateUvPerPixel());
    }

    private Vector2 CreateUvPerPixel() => new(_faker.Random.Float(-0.01f, 0.01f), _faker.Random.Float(-0.01f, 0.01f));

    private Vector3 CreateObliqueView((float Min, float Max) cosine, (float Min, float Max) azimuth)
    {
        var z = _faker.Random.Float(cosine.Min, cosine.Max);
        var angle = _faker.Random.Float(azimuth.Min, azimuth.Max);
        var sine = MathF.Sqrt(1f - (z * z));
        return new Vector3(sine * MathF.Cos(angle), sine * MathF.Sin(angle), z);
    }

    private byte[][] CreateRows(byte left, byte right)
    {
        var width = _faker.Random.Int(1, 8) * 2;
        return Enumerable.Range(0, _faker.Random.Int(1, 8))
            .Select(_ => Enumerable.Range(0, width).Select(column => column < width / 2 ? left : right).ToArray())
            .ToArray();
    }

    private Vector3 CreateVector(float extent) => new(_faker.Random.Float(-extent, extent), _faker.Random.Float(-extent, extent), _faker.Random.Float(-extent, extent));

    private float CreateAngle() => _faker.Random.Float(0f, MathF.Tau);
}
