using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class AerialPerspectiveTests
{
    private const int Size = 64;
    private const int SliceCount = 32;
    private const int SliceSize = 32;
    private const float SliceDepth = 128.0f;
    private const float MaximumDistance = 4096.0f;
    private const float RayStep = 64.0f;
    private const float NearPlane = 0.1f;
    private const float ZeroDistanceTolerance = 1e-3f;
    private const float IntegrationTolerance = 0.03f;
    private const float TransmittanceTolerance = 1e-3f;
    private const float BlendTolerance = 3e-3f;
    private const float UnchangedTolerance = 1e-3f;

    private readonly GpuDeviceFixture _fixture;
    private readonly Faker _faker = new();
    private readonly Vector3 _eye;
    private readonly RenderContext _context;

    public AerialPerspectiveTests(GpuDeviceFixture fixture)
    {
        _fixture = fixture;
        _eye = new Vector3(_faker.Random.Float(-500.0f, 500.0f), _faker.Random.Float(60.0f, 70.0f), _faker.Random.Float(-500.0f, 500.0f));
        var viewAzimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var pitch = float.DegreesToRadians(_faker.Random.Float(-20.0f, 20.0f));
        var forward = new Vector3(MathF.Cos(pitch) * MathF.Cos(viewAzimuth), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Sin(viewAzimuth));
        var sunAzimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var sunElevation = float.DegreesToRadians(_faker.Random.Float(10.0f, 60.0f));
        var toSun = new Vector3(MathF.Cos(sunElevation) * MathF.Cos(sunAzimuth), MathF.Sin(sunElevation), MathF.Cos(sunElevation) * MathF.Sin(sunAzimuth));
        _context = new RenderContext(
            new CameraData(
                Matrix4x4.CreateLookAt(_eye, _eye + forward, Vector3.UnitY),
                ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 1.0f, NearPlane),
                _eye,
                Size,
                Size),
            default,
            new SceneLighting(new DirectionalLightData(-toSun, Vector3.One, DaylightModel.DirectNormalIlluminance(sunElevation)), [], _faker.Random.Float(2e-5f, 5e-5f)),
            default,
            default,
            new AtmosphereSettings(1.0f, 1.0f, 1.0f, _faker.Random.Float(0.6f, 0.85f)),
            default,
            false,
            0.0f);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleAerialPerspective_AtDistanceZero_ShouldReturnNoInScatterAndFullTransmittance(GpuBackend backend)
    {
        var uv = new Vector2(_faker.Random.Float(), _faker.Random.Float());

        var probes = ReadProbes(backend, [AerialPerspectiveQuery.Sample(uv, 0.0f)]);

        probes.ShouldBeApproximately([new Vector4(0.0f, 0.0f, 0.0f, 1.0f)], ZeroDistanceTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleAerialPerspective_AtASliceDistance_ShouldMatchTheDirectIntegrationAlongTheTexelRay(GpuBackend backend)
    {
        var slice = _faker.Random.Int(0, SliceCount - 1);
        var distance = (slice + 1) * SliceDepth;
        var uv = new Vector2(
            (_faker.Random.Int(0, SliceSize - 1) + 0.5f) / SliceSize,
            (_faker.Random.Int(0, SliceSize - 1) + 0.5f) / SliceSize);

        var probes = ReadProbes(backend, [AerialPerspectiveQuery.Sample(uv, distance), AerialPerspectiveQuery.Integration(CalculateMarchDirection(uv), distance)]);

        var sampled = probes[0];
        var integrated = probes[1];
        sampled.X.Should().BeApproximately(integrated.X, integrated.X * IntegrationTolerance);
        sampled.Y.Should().BeApproximately(integrated.Y, integrated.Y * IntegrationTolerance);
        sampled.Z.Should().BeApproximately(integrated.Z, integrated.Z * IntegrationTolerance);
        sampled.W.Should().BeApproximately(integrated.W, TransmittanceTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleAerialPerspective_AlongOneRay_ShouldNeverLoseInScatterOrGainTransmittance(GpuBackend backend)
    {
        var uv = new Vector2(_faker.Random.Float(), _faker.Random.Float());
        var stepCount = (int)(MaximumDistance / RayStep);

        var probes = ReadProbes(backend, [.. Enumerable.Range(0, stepCount + 1).Select(step => AerialPerspectiveQuery.Sample(uv, step * RayStep))]);

        var steps = probes.Zip(probes.Skip(1), (near, far) => far - near).ToList();
        steps.Select(step => MathF.Min(step.X, MathF.Min(step.Y, step.Z))).Should().AllSatisfy(gain => gain.Should().BeGreaterThanOrEqualTo(0.0f));
        steps.Select(step => step.W).Should().AllSatisfy(change => change.Should().BeLessThanOrEqualTo(0.0f));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_OverSceneDepth_ShouldBlendEachTexelAsColorTimesTransmittancePlusInScatter(GpuBackend backend)
    {
        var clearColor = CreateClearColor();
        var depth = NearPlane / _faker.Random.Float(200.0f, 3000.0f);
        var texels = Enumerable.Range(0, Size * Size).Select(index => new Vector2((index % Size + 0.5f) / Size, (index / Size + 0.5f) / Size)).ToList();

        var frame = Render(backend, new AerialPerspectiveScene(_context, clearColor, depth, [.. texels.Select(uv => AerialPerspectiveQuery.Sample(uv, CalculateDistance(uv, depth)))]));

        var expected = frame.Probes.Select(sample => new Vector4(clearColor.X * sample.W + sample.X, clearColor.Y * sample.W + sample.Y, clearColor.Z * sample.W + sample.Z, 0.0f)).ToList();
        SelectColors(frame).ShouldBeApproximately(expected, BlendTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_OverTheSky_ShouldLeaveTheSceneUnchanged(GpuBackend backend)
    {
        var clearColor = CreateClearColor();

        var frame = Render(backend, new AerialPerspectiveScene(_context, clearColor, 0.0f, []));

        SelectColors(frame).ShouldBeApproximately([.. Enumerable.Repeat(clearColor with { W = 0.0f }, frame.Scene.Length)], UnchangedTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithoutAnAtmosphere_ShouldLeaveTheSceneUnchanged(GpuBackend backend)
    {
        var clearColor = CreateClearColor();
        var depth = NearPlane / _faker.Random.Float(200.0f, 3000.0f);
        var context = _context with { Atmosphere = _context.Atmosphere with { RayleighScale = 0.0f, MieScale = 0.0f, OzoneScale = 0.0f } };

        var frame = Render(backend, new AerialPerspectiveScene(context, clearColor, depth, []));

        SelectColors(frame).ShouldBeApproximately([.. Enumerable.Repeat(clearColor with { W = 0.0f }, frame.Scene.Length)], UnchangedTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static List<Vector4> SelectColors(AerialPerspectiveFrame frame) => [.. frame.Scene.Select(texel => texel with { W = 0.0f })];

    private Vector4 CreateClearColor() => new(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float(), 1.0f);

    private Vector3 CalculateMarchDirection(Vector2 uv)
    {
        var direction = Vector3.Normalize(Unproject(uv, 0.5f) - _eye);
        return Vector3.Normalize(direction with { Y = MathF.Max(direction.Y, 0.0f) });
    }

    private float CalculateDistance(Vector2 uv, float depth) => Vector3.Distance(Unproject(uv, depth), _eye);

    private Vector3 Unproject(Vector2 uv, float depth)
    {
        Matrix4x4.Invert(_context.Camera.ViewProjection, out var inverse);
        var world = Vector4.Transform(new Vector4(uv.X * 2.0f - 1.0f, 1.0f - uv.Y * 2.0f, depth, 1.0f), inverse);
        return new Vector3(world.X, world.Y, world.Z) / world.W;
    }

    private Vector4[] ReadProbes(GpuBackend backend, IReadOnlyList<AerialPerspectiveQuery> queries) =>
        Render(backend, new AerialPerspectiveScene(_context, CreateClearColor(), 0.0f, queries)).Probes;

    private AerialPerspectiveFrame Render(GpuBackend backend, AerialPerspectiveScene scene)
    {
        using var rig = new AerialPerspectiveRig(_fixture.GetDevice(backend));
        return rig.Render(scene);
    }
}
