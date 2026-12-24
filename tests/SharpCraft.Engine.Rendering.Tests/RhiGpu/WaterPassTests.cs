using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Meshes;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using Xunit.Abstractions;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class WaterPassTests
{
    private const int Size = 64;
    private const float WaterLevel = 1.0f;
    private const float WaterHalfExtent = 64.0f;
    private const float ChunkCenter = 8.0f;
    private const float WaterIor = 1.333f;
    private const float RelativeTolerance = 0.02f;
    private const float UnchangedTolerance = 1e-3f;
    private const float NearPlane = 0.1f;
    private const float VerticalFieldOfViewDegrees = 70.0f;
    private const float ReflectionGain = 1.5f;
    private const float ReflectedBarGain = 1e-4f;
    private const float BarDistance = 20.0f;
    private const float BarHalfThickness = 0.3f;
    private const float WaterAlphaThreshold = 0.5f;
    private const float HazeDifference = 1e-2f;
    private const float MinimumAngleFromVerticalDegrees = 55.0f;
    private const float MaximumAngleFromVerticalDegrees = 80.0f;
    private const int VertexStride = 32;
    private const int UploadAlignment = 16;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly uint[] _quadIndices = [0, 1, 2, 0, 2, 3];
    private static readonly int[] _centerTexels = [(Size / 2 - 1) * Size + Size / 2 - 1, (Size / 2 - 1) * Size + Size / 2, Size / 2 * Size + Size / 2 - 1, Size / 2 * Size + Size / 2];
    private static readonly Vector3 _extinction = new Vector3(0.340f, 0.0565f, 0.00922f) + new Vector3(0.05f);
    private static readonly float _normalReflectance = MathF.Pow((1.0f - WaterIor) / (1.0f + WaterIor), 2.0f);
    private static readonly GraphicsPipelineKey _opaquePipeline = new(
        "static_mesh_vs",
        "static_mesh_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true));

    private readonly GpuDeviceFixture _fixture;
    private readonly ITestOutputHelper _output;
    private readonly Faker _faker = new();
    private readonly Vector3 _origin;
    private readonly Vector3 _sunDirection;
    private readonly float _sunIlluminance;
    private readonly float _time;
    private readonly float _normalStrength;

    public WaterPassTests(GpuDeviceFixture fixture, ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
        _origin = new Vector3(_faker.Random.Int(-8, 8) * 16.0f, _faker.Random.Int(0, 64), _faker.Random.Int(-8, 8) * 16.0f);
        var azimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var elevation = float.DegreesToRadians(_faker.Random.Float(20.0f, 40.0f));
        _sunDirection = -new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
        _sunIlluminance = _faker.Random.Float(0.5f, 3.0f);
        _time = _faker.Random.Float(0.0f, 100.0f);
        _normalStrength = _faker.Random.Float(0.5f, 1.5f);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_LookingStraightDownOverABed_ShouldTransmitTheBedByTheMediumsTransmittance(GpuBackend backend)
    {
        var target = CalculateCenter();
        var height = _faker.Random.Float(3.0f, 8.0f);
        var bedDepth = _faker.Random.Float(0.5f, 4.0f);
        var first = CreateClearColor(0.0f, 0.3f);
        var second = CreateClearColor(0.7f, 1.0f);
        var scene = new WaterScene(
            target + new Vector3(0.0f, height, 0.0f),
            target,
            Vector3.UnitZ,
            first,
            null,
            [_origin],
            false,
            NormalStrength: 0.0f,
            ClearDepth: NearPlane / (height + bedDepth));

        var overFirst = Render(backend, scene);
        var overSecond = Render(backend, scene with { ClearColor = second });

        var transmittance = Exp(-_extinction * (bedDepth + CalculateWaveHeightAtCenter()));
        var expected = Expand((1.0f - _normalReflectance) * transmittance * Truncate(first - second));
        var measured = Truncate(overFirst[_centerTexels[0]] - overSecond[_centerTexels[0]]) / ((1.0f - _normalReflectance) * Truncate(first - second));
        _output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Bed {bedDepth:F3} m: measured transmittance {measured}, expected {transmittance}."));
        _centerTexels.Select(index => overFirst[index] - overSecond[index]).ToList().ShouldBeApproximatelyRelative([.. _centerTexels.Select(_ => expected)], RelativeTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_LookingUpBeyondTheCriticalAngle_ShouldReflectTheWholeSurface(GpuBackend backend)
    {
        var eye = CalculateCenter() - new Vector3(0.0f, _faker.Random.Float(1.0f, 3.0f), 0.0f);
        var elevation = float.DegreesToRadians(30.0f);
        var scene = new WaterScene(
            eye,
            eye + new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f),
            Vector3.UnitY,
            CreateClearColor(0.0f, 0.3f),
            null,
            [_origin],
            false,
            NormalStrength: 0.0f);

        var overFirst = Render(backend, scene);
        var overSecond = Render(backend, scene with { ClearColor = CreateClearColor(0.7f, 1.0f) });

        var beyondCriticalAngle = SelectTexelsByAngleFromVertical(scene);
        beyondCriticalAngle.Should().NotBeEmpty();
        beyondCriticalAngle.Select(index => overFirst[index]).ToList().ShouldBeApproximately(beyondCriticalAngle.Select(index => overSecond[index]).ToList(), UnchangedTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_LookingStraightUpFromBelow_ShouldTransmitTheSceneAboveByOneMinusTheNormalReflectance(GpuBackend backend)
    {
        var eye = CalculateCenter() - new Vector3(0.0f, _faker.Random.Float(1.0f, 3.0f), 0.0f);
        var first = CreateClearColor(0.0f, 0.3f);
        var second = CreateClearColor(0.7f, 1.0f);
        var scene = new WaterScene(eye, eye + Vector3.UnitY, Vector3.UnitZ, first, null, [_origin], false, NormalStrength: 0.0f);

        var overFirst = Render(backend, scene);
        var overSecond = Render(backend, scene with { ClearColor = second });

        var expected = Expand((1.0f - _normalReflectance) * Truncate(first - second));
        _centerTexels.Select(index => overFirst[index] - overSecond[index]).ToList().ShouldBeApproximatelyRelative([.. _centerTexels.Select(_ => expected)], RelativeTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_UnderwaterWithNoWaterMeshInView_ShouldAttenuateTheSceneByTheTransmittanceOfItsDistance(GpuBackend backend)
    {
        var eye = CalculateCenter() - new Vector3(0.0f, _faker.Random.Float(2.0f, 10.0f), 0.0f);
        var planeDistance = _faker.Random.Float(1.0f, 4.0f);
        var first = CreateClearColor(0.0f, 0.3f);
        var second = CreateClearColor(0.7f, 1.0f);
        var scene = new WaterScene(
            eye,
            eye + Vector3.UnitZ,
            Vector3.UnitY,
            first,
            null,
            [],
            false,
            ClearDepth: NearPlane / planeDistance,
            IsUnderwater: true);

        var overFirst = Render(backend, scene);
        var overSecond = Render(backend, scene with { ClearColor = second });

        var halfHeight = MathF.Tan(float.DegreesToRadians(VerticalFieldOfViewDegrees) * 0.5f);
        var expected = Enumerable.Range(0, Size * Size)
            .Select(index => CalculateTexelNdc(index) * halfHeight)
            .Select(offset => planeDistance * MathF.Sqrt(1.0f + offset.LengthSquared()))
            .Select(distance => Expand(Exp(-_extinction * distance) * Truncate(first - second)))
            .ToList();
        overFirst.Zip(overSecond, (a, b) => a - b).ToList().ShouldBeApproximatelyRelative(expected, RelativeTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhereOpaqueGeometryIsNearerThanTheWater_ShouldLeaveThoseTexelsUnchanged(GpuBackend backend)
    {
        var scene = CreateTopDownScene(CreateClearColor(0.0f, 1.0f));
        var height = scene.Eye.Y - _origin.Y - WaterLevel;
        var occluder = new OpaqueQuad(
            CreateHorizontalQuad(height * 0.2f),
            scene.Target + new Vector3(0.0f, height * 0.5f, 0.0f),
            CreateColor());
        scene = scene with { Opaque = occluder };

        var baseline = Render(backend, scene with { WaterOrigins = [] });
        var withWater = Render(backend, scene);

        var covered = Enumerable.Range(0, baseline.Length).Where(index => baseline[index].W > WaterAlphaThreshold).ToList();
        var uncovered = Enumerable.Range(0, baseline.Length).Except(covered).ToList();
        covered.Should().NotBeEmpty();
        uncovered.Should().NotBeEmpty();
        covered.Select(index => withWater[index]).ToList().ShouldBeApproximately(covered.Select(index => baseline[index]).ToList(), UnchangedTolerance);
        uncovered.Select(index => withWater[index].W).Should().AllSatisfy(alpha => alpha.Should().BeApproximately(1.0f, UnchangedTolerance));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithSsrAndABrightWallInTheReflectedDirection_ShouldBrightenTheReflection(GpuBackend backend)
    {
        var wall = new OpaqueQuad(
            CreateWall(),
            _origin + new Vector3(ChunkCenter, WaterLevel, 20.0f),
            [.. _faker.Make(3, () => _faker.Random.Byte(150, 255))]);
        var scene = new WaterScene(
            _origin + new Vector3(ChunkCenter, WaterLevel + 3.0f, -4.0f),
            CalculateCenter(),
            Vector3.UnitY,
            new Vector4(_faker.Random.Float(0.0f, 0.1f), _faker.Random.Float(0.0f, 0.1f), _faker.Random.Float(0.0f, 0.1f), 1.0f),
            wall,
            [_origin],
            false);

        var withoutSsr = CalculateMeanLowerHalfRadiance(Render(backend, scene));
        var withSsr = CalculateMeanLowerHalfRadiance(Render(backend, scene with { UseSsr = true }));

        withSsr.Should().BeGreaterThan(withoutSsr * ReflectionGain);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithSsrAndThinBarsAboveCalmWater_ShouldReflectEveryBar(GpuBackend backend)
    {
        float[] barHeights = [6.5f, 8.5f, 10.6f, 12.2f];
        var surface = _origin + new Vector3(ChunkCenter, WaterLevel, 0.0f);
        var eye = surface + new Vector3(0.0f, 10.0f, 0.0f);
        var barPosition = surface + new Vector3(0.0f, 0.0f, BarDistance);
        var vertices = barHeights.SelectMany(CreateBar).ToArray();
        var scene = new WaterScene(
            eye,
            eye + new Vector3(0.0f, -0.4f, 1.0f),
            Vector3.UnitY,
            Vector4.Zero,
            new OpaqueQuad(vertices, barPosition, [0, 0, 0]),
            [_origin],
            true,
            NormalStrength: 0.0f);

        var withBlackBars = Render(backend, scene);
        var withWhiteBars = Render(backend, scene with { Opaque = new OpaqueQuad(vertices, barPosition, [255, 255, 255]) });

        var reflectedTexels = barHeights.Select(height => ProjectToTexel(scene, barPosition - new Vector3(0.0f, height, 0.0f))).ToList();
        var gains = reflectedTexels.Select(texel => withWhiteBars[texel].X - withBlackBars[texel].X).ToList();
        _output.WriteLine($"Reflected bar gains {string.Join(", ", gains.Select(gain => gain.ToString("E2", CultureInfo.InvariantCulture)))}.");
        gains.Should().AllSatisfy(gain => gain.Should().BeGreaterThan(ReflectedBarGain));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithTheAerialPerspectiveOfAnEmptyAtmosphere_ShouldMatchTheOutputWithoutAerialPerspective(GpuBackend backend)
    {
        var scene = CreateTopDownScene(CreateClearColor(0.0f, 1.0f));
        var emptyAtmosphere = new AtmosphereSettings(0.0f, 0.0f, 0.0f, _faker.Random.Float(0.6f, 0.85f));

        var withoutAerialPerspective = Render(backend, scene);
        var withAerialPerspective = Render(backend, scene with { AerialPerspective = emptyAtmosphere });

        SelectColors(withAerialPerspective).ShouldBeApproximately(SelectColors(withoutAerialPerspective), UnchangedTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithTheAerialPerspectiveOfADenseAtmosphere_ShouldChangeEveryWaterTexel(GpuBackend backend)
    {
        var target = CalculateCenter();
        var scene = new WaterScene(
            target + new Vector3(0.0f, _faker.Random.Float(40.0f, 60.0f), 0.0f),
            target,
            Vector3.UnitZ,
            CreateClearColor(0.0f, 1.0f),
            null,
            [_origin],
            false,
            null,
            _faker.Random.Float(20.0f, 40.0f));
        var denseAtmosphere = new AtmosphereSettings(_faker.Random.Float(1500.0f, 2500.0f), 1.0f, 1.0f, _faker.Random.Float(0.6f, 0.85f));

        var withoutAerialPerspective = Render(backend, scene);
        var withAerialPerspective = Render(backend, scene with { AerialPerspective = denseAtmosphere });

        var water = Enumerable.Range(0, withoutAerialPerspective.Length).Where(index => withoutAerialPerspective[index].W > WaterAlphaThreshold).ToList();
        water.Should().HaveCount(Size * Size);
        water
            .Select(index => withAerialPerspective[index] - withoutAerialPerspective[index])
            .Select(difference => MathF.Max(MathF.Abs(difference.X), MathF.Max(MathF.Abs(difference.Y), MathF.Abs(difference.Z))))
            .Should()
            .AllSatisfy(difference => difference.Should().BeGreaterThan(HazeDifference));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static List<Vector4> SelectColors(Vector4[] texels) => [.. texels.Select(texel => texel with { W = 0.0f })];

    private static Vector3 Truncate(Vector4 color) => new(color.X, color.Y, color.Z);

    private static Vector4 Expand(Vector3 color) => new(color, 0.0f);

    private static Vector3 Exp(Vector3 exponent) => new(MathF.Exp(exponent.X), MathF.Exp(exponent.Y), MathF.Exp(exponent.Z));

    private static Vector2 CalculateTexelNdc(int index) => new(
        ((index % Size) + 0.5f) / Size * 2.0f - 1.0f,
        1.0f - ((index / Size) + 0.5f) / Size * 2.0f);

    private static List<int> SelectTexelsByAngleFromVertical(WaterScene scene)
    {
        var halfHeight = MathF.Tan(float.DegreesToRadians(VerticalFieldOfViewDegrees) * 0.5f);
        _ = Matrix4x4.Invert(Matrix4x4.CreateLookAt(scene.Eye, scene.Target, scene.Up), out var cameraToWorld);
        var minimumCosine = MathF.Cos(float.DegreesToRadians(MaximumAngleFromVerticalDegrees));
        var maximumCosine = MathF.Cos(float.DegreesToRadians(MinimumAngleFromVerticalDegrees));
        return
        [
            .. Enumerable.Range(0, Size * Size)
                .Where(index =>
                {
                    var ndc = CalculateTexelNdc(index) * halfHeight;
                    var direction = Vector3.Normalize(Vector3.TransformNormal(new Vector3(ndc, -1.0f), cameraToWorld));
                    return direction.Y > minimumCosine && direction.Y < maximumCosine;
                })
        ];
    }

    private static float CalculateMeanLowerHalfRadiance(Vector4[] texels) =>
        texels
            .Skip(Size * Size / 2)
            .Average(texel => texel.X + texel.Y + texel.Z);

    private static float[] CreateHorizontalQuad(float halfExtent) => CreateQuad(
        [
            new(-halfExtent, 0.0f, -halfExtent),
            new(halfExtent, 0.0f, -halfExtent),
            new(halfExtent, 0.0f, halfExtent),
            new(-halfExtent, 0.0f, halfExtent)
        ],
        new Vector2(0.5f, 0.25f),
        Vector3.UnitY);

    private static float[] CreateBar(float height) => CreateQuad(
        [
            new(-10.0f, height - BarHalfThickness, 0.0f),
            new(10.0f, height - BarHalfThickness, 0.0f),
            new(10.0f, height + BarHalfThickness, 0.0f),
            new(-10.0f, height + BarHalfThickness, 0.0f)
        ],
        new Vector2(0.5f, 0.5f),
        -Vector3.UnitZ);

    private static int ProjectToTexel(WaterScene scene, Vector3 position)
    {
        var viewProjection = Matrix4x4.CreateLookAt(scene.Eye, scene.Target, scene.Up)
            * ReversedZ.InfinitePerspective(float.DegreesToRadians(VerticalFieldOfViewDegrees), 1.0f, NearPlane);
        var clip = Vector4.Transform(position, viewProjection);
        var column = (int)((clip.X / clip.W * 0.5f + 0.5f) * Size);
        var row = (int)((0.5f - clip.Y / clip.W * 0.5f) * Size);
        return row * Size + column;
    }

    private static float[] CreateWall() => CreateQuad(
        [
            new(-28.0f, 0.0f, 0.0f),
            new(28.0f, 0.0f, 0.0f),
            new(28.0f, 11.0f, 0.0f),
            new(-28.0f, 11.0f, 0.0f)
        ],
        new Vector2(0.5f, 1.0f),
        -Vector3.UnitZ);

    private static float[] CreateQuad(Vector3[] corners, Vector2 uv, Vector3 normal) =>
    [
        .. _quadIndices.SelectMany(index => new[]
        {
            corners[index].X,
            corners[index].Y,
            corners[index].Z,
            uv.X,
            uv.Y,
            normal.X,
            normal.Y,
            normal.Z
        })
    ];

    private Vector3 CalculateCenter() => _origin + new Vector3(ChunkCenter, WaterLevel, ChunkCenter);

    private float CalculateWaveHeightAtCenter()
    {
        var first = _origin + new Vector3(ChunkCenter - WaterHalfExtent, WaterLevel, ChunkCenter - WaterHalfExtent);
        var opposite = _origin + new Vector3(ChunkCenter + WaterHalfExtent, WaterLevel, ChunkCenter + WaterHalfExtent);
        return (CalculateWaveHeight(first) + CalculateWaveHeight(opposite)) * 0.5f;
    }

    private float CalculateWaveHeight(Vector3 position) =>
        MathF.Sin(position.X * 0.5f + _time * 2.0f) * 0.02f
        + MathF.Sin(position.Z * 0.7f + _time * 1.5f) * 0.015f
        + MathF.Sin((position.X + position.Z) * 0.3f + _time * 2.5f) * 0.01f;

    private WaterScene CreateTopDownScene(Vector4 clearColor)
    {
        var target = CalculateCenter();
        return new WaterScene(
            target + new Vector3(0.0f, _faker.Random.Float(3.0f, 8.0f), 0.0f),
            target,
            Vector3.UnitZ,
            clearColor,
            null,
            [_origin],
            false);
    }

    private Vector4 CreateClearColor(float minimum, float maximum) => new(
        _faker.Random.Float(minimum, maximum),
        _faker.Random.Float(minimum, maximum),
        _faker.Random.Float(minimum, maximum),
        0.0f);

    private byte[] CreateColor() => [.. _faker.Make(3, () => _faker.Random.Byte(20, 255))];

    private RenderContext CreateContext(WaterScene scene)
    {
        var sunIlluminance = scene.SunIlluminance ?? _sunIlluminance;
        return new RenderContext(
            new CameraData(
                Matrix4x4.CreateLookAt(scene.Eye, scene.Target, scene.Up),
                ReversedZ.InfinitePerspective(float.DegreesToRadians(VerticalFieldOfViewDegrees), 1.0f, NearPlane),
                scene.Eye,
                Size,
                Size),
            default,
            new SceneLighting(
                new DirectionalLightData(_sunDirection, Vector3.One, sunIlluminance),
                [],
                sunIlluminance / DaylightModel.ExtraterrestrialIlluminanceLux),
            new PbrSettings(true, scene.NormalStrength ?? _normalStrength, false, 0.0f, false, false),
            default,
            scene.AerialPerspective ?? new AtmosphereSettings(1.0f, 1.0f, 1.0f, 0.8f),
            new EffectSettings(false, false, 0.0f, 0.0f, scene.UseSsr, false),
            scene.IsUnderwater,
            _time);
    }

    private Vector4[] Render(GpuBackend backend, WaterScene scene)
    {
        var device = _fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource | TextureUsage.CopySource));
        var depthDesc = new TextureDesc(Size, Size, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var context = CreateContext(scene);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var executor = new RenderGraphExecutor(device);
        using var clusters = new LightClusters(device, pipelines);
        using var hiZ = new HiZBuffer(device);

        var commands = device.BeginFrame();
        var opaque = scene.Opaque is { } quad ? UploadOpaque(commands, device, quad) : null;
        var water = scene.WaterOrigins.Select(origin => StageWaterQuad(device, origin)).ToList();
        var graph = new RenderGraph();
        var uploads = ChunkUploadGraphPass.Add(graph, water);
        var clusterViews = clusters.AddPass(graph, new LightClusterFrame(context.Camera.View, context.Camera.Projection, []));
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, clusterViews, null, 0), FrameCamera.Create(context.Camera, 0, false, null)));
        var scenePass = new ScenePass(graph, pipelines, frameConstants, context);
        var color = graph.ImportTexture("Scene color", target.Handle, target.Desc, _undefined, _copySource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Opaque",
            pass =>
            {
                depth = pass.CreateTexture("Scene depth", depthDesc);
                pass.WriteColor(color, LoadOp.Clear, scene.ClearColor);
                pass.WriteDepth(depth, LoadOp.Clear, scene.ClearDepth);
            },
            passContext =>
            {
                if (opaque is null)
                {
                    return;
                }

                passContext.Commands.SetPipeline(pipelines.Get(_opaquePipeline));
                passContext.Commands.SetConstantBuffer(scenePass.FrameConstants);
                opaque.Record(passContext.Commands);
            });
        var targets = new SceneTargets(color, depth);
        TextureRef? aerialPerspective = scene.AerialPerspective is null
            ? null
            : AerialPerspectiveGraphPass.Add(scenePass, new AerialPerspectiveDraw(targets, AtmosphereLutGraphPass.Add(scenePass)));
        WaterGraphPass.Add(scenePass, new WaterDraw(targets, [.. water.Select(upload => upload.Mesh)], uploads, clusterViews, null, aerialPerspective, null, hiZ));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, Size, Size));

        opaque?.Release();
        foreach (var upload in water)
        {
            device.Release(upload.Mesh.VertexView);
            device.Release(upload.Mesh.Vertices);
            device.Release(upload.Mesh.Indices);
        }

        device.Release(target.Handle);
        return texels;
    }

    private static GpuStaticMesh UploadOpaque(ICommandList commands, IGpuDevice device, OpaqueQuad quad)
    {
        var mesh = new StaticMeshUploader(device).Upload(commands, new StaticMeshData("Water test opaque quad", quad.Vertices, new RgbaImage(1, 1, [.. quad.Color, 255])));
        mesh.Place(quad.Position);
        return mesh;
    }

    private static ChunkUpload StageWaterQuad(IGpuDevice device, Vector3 origin)
    {
        var vertices = CreateQuadVertices();
        var vertexBytes = MemoryMarshal.AsBytes(vertices.AsSpan());
        var indexBytes = MemoryMarshal.AsBytes(_quadIndices.AsSpan());

        var vertexBuffer = device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexStride, BufferUsage.ShaderResource | BufferUsage.CopyDest, MemoryKind.DeviceLocal), "Water test vertices");
        var vertexView = device.CreateShaderResourceView(vertexBuffer, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        var indexBuffer = device.CreateBuffer(new BufferDesc(indexBytes.Length, sizeof(uint), BufferUsage.Index | BufferUsage.CopyDest, MemoryKind.DeviceLocal), "Water test indices");
        var stagedVertices = device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(stagedVertices.Span);
        var stagedIndices = device.AllocateUpload(indexBytes.Length, UploadAlignment);
        indexBytes.CopyTo(stagedIndices.Span);

        return new ChunkUpload(new GpuChunkMesh(vertexBuffer, vertexView, indexBuffer, _quadIndices.Length, origin), stagedVertices, stagedIndices);
    }

    private static float[] CreateQuadVertices()
    {
        Vector3[] corners =
        [
            new(ChunkCenter - WaterHalfExtent, WaterLevel, ChunkCenter - WaterHalfExtent),
            new(ChunkCenter + WaterHalfExtent, WaterLevel, ChunkCenter - WaterHalfExtent),
            new(ChunkCenter + WaterHalfExtent, WaterLevel, ChunkCenter + WaterHalfExtent),
            new(ChunkCenter - WaterHalfExtent, WaterLevel, ChunkCenter + WaterHalfExtent)
        ];
        return
        [
            .. corners.SelectMany(corner => new[] { corner.X, corner.Y, corner.Z, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f })
        ];
    }
}
