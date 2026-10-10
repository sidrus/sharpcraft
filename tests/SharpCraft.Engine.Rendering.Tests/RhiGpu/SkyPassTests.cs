using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.UI;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SkyPassTests(GpuDeviceFixture fixture)
{
    private const int Size = 33;
    private const float FieldOfViewDegrees = 70.0f;
    private const float AdaptedExposureHeadroom = 1.0e4f;

    private static readonly AtmosphereSettings _earth = new(1.0f, 1.0f, 1.0f, 0.8f);
    private static readonly AtmosphereSettings _vacuum = new(0.0f, 0.0f, 0.0f, 0.8f);
    private static readonly Vector3 _nightZenithTint = new(0.45f, 0.70f, 1.40f);
    private static readonly Vector3 _nightHorizonTint = new(1.00f, 1.00f, 1.10f);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly ShaderManifestEntry _copyVertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _copyPixel = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithoutAnAtmosphere_ShouldDrawOnlyTheNightSky(GpuBackend backend)
    {
        var view = CreateDirection(_faker.Random.Float(-30.0f, 60.0f), _faker.Random.Float(0.0f, 360.0f));
        var context = CreateContext(new SkyScene(_faker.Random.Float(10.0f, 80.0f), view, _vacuum, _faker.Random.Float(1.0f, 100.0f)));
        var expected = CalculateTexelDirections(context)
            .Select(direction => CalculateNightSkyRadiance(direction, Photometry.NightSkyLuminance * context.Lighting.PreExposure))
            .ToList();

        var texels = Render(backend, context);

        texels.Zip(expected).Should().AllSatisfy(pair =>
        {
            pair.First.X.Should().BeApproximately(pair.Second.X, pair.Second.X * 1.0e-3f);
            pair.First.Y.Should().BeApproximately(pair.Second.Y, pair.Second.Y * 1.0e-3f);
            pair.First.Z.Should().BeApproximately(pair.Second.Z, pair.Second.Z * 1.0e-3f);
        });
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_LookingAtTheNoonSunUnderADarkAdaptedExposure_ShouldStayUnderTheSceneCeiling(GpuBackend backend)
    {
        var adaptedExposure = DaylightModel.PreExposure(float.DegreesToRadians(90.0f)) * AdaptedExposureHeadroom;
        var context = CreateContext(new SkyScene(90.0f, Vector3.UnitY, _earth, adaptedExposure));

        var texels = Render(backend, context);

        texels
            .SelectMany(texel => new[] { texel.X, texel.Y, texel.Z })
            .Should()
            .AllSatisfy(channel => channel.Should().BeInRange(0.0f, Photometry.HalfPrecisionSceneCeiling));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_LookingAboveTheHorizon_ShouldDrawTheSkyViewLutPlusTheNightSky(GpuBackend backend)
    {
        var direction = CreateDirection(_faker.Random.Float(5.0f, 85.0f), _faker.Random.Float(0.0f, 360.0f));
        var context = CreateContext(new SkyScene(_faker.Random.Float(10.0f, 80.0f), direction, _earth, null));
        var expected = ReadSkyView(backend, context, direction)
            + CalculateNightSkyRadiance(direction, Photometry.NightSkyLuminance * context.Lighting.PreExposure);

        var center = Render(backend, context)[(Size / 2 * Size) + (Size / 2)];

        center.X.Should().BeApproximately(expected.X, expected.X * 0.02f);
        center.Y.Should().BeApproximately(expected.Y, expected.Y * 0.02f);
        center.Z.Should().BeApproximately(expected.Z, expected.Z * 0.02f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector3 CreateDirection(float elevationDegrees, float azimuthDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var azimuth = float.DegreesToRadians(azimuthDegrees);
        return new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
    }

    private static Vector4 CalculateNightSkyRadiance(Vector3 direction, float nightSkyLuminance)
    {
        var radiance = Vector3.Lerp(_nightHorizonTint, _nightZenithTint, Math.Clamp(direction.Y, 0.0f, 1.0f)) * nightSkyLuminance;
        return new Vector4(radiance, 1.0f);
    }

    private static IEnumerable<Vector3> CalculateTexelDirections(RenderContext context)
    {
        Matrix4x4.Invert(context.Camera.ViewProjection, out var inverse);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var ndc = new Vector2(((x + 0.5f) / Size * 2.0f) - 1.0f, 1.0f - ((y + 0.5f) / Size * 2.0f));
                var world = Vector4.Transform(new Vector4(ndc, 0.5f, 1.0f), inverse);
                yield return Vector3.Normalize((new Vector3(world.X, world.Y, world.Z) / world.W) - context.Camera.CameraPosition);
            }
        }
    }

    private static RenderContext CreateContext(SkyScene scene)
    {
        var elevation = float.DegreesToRadians(scene.SunElevationDegrees);
        var toSun = new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f);
        var up = MathF.Abs(scene.ViewDirection.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;
        return RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(Vector3.Zero, scene.ViewDirection, up),
            projection: Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(FieldOfViewDegrees), 1.0f, 0.1f, 1000.0f),
            cameraPosition: Vector3.Zero,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: Size,
            screenHeight: Size,
            sun: new DirectionalLightData(-toSun, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: scene.Atmosphere.RayleighScale,
            atmosphereMie: scene.Atmosphere.MieScale,
            atmosphereOzone: scene.Atmosphere.OzoneScale,
            atmosphereMieG: scene.Atmosphere.MieG,
            adaptedExposure: scene.AdaptedExposure);
    }

    private Vector4 ReadSkyView(GpuBackend backend, RenderContext context, Vector3 direction)
    {
        using var rig = new AtmosphereLutRig(fixture.GetDevice(backend));
        return rig.Read(context, [AtmosphereLutQuery.ReadSkyView(direction)])[0];
    }

    private Vector4[] Render(GpuBackend backend, RenderContext context)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var copy = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_copyVertex), probe.CompileShader(_copyPixel), [Format.Rgba16Float], CullMode.None, BlendMode.Opaque),
            _copyPixel.Name);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var output = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), FrameCamera.Create(context.Camera, 0, false, null)));
        var scene = new ScenePass(graph, pipelines, frameConstants, context);
        var targets = SkyGraphPass.Add(scene, AtmosphereLutGraphPass.Add(scene));
        graph.AddPass(
            "Sky copy",
            pass =>
            {
                pass.ReadTexture(targets.Color);
                pass.WriteColor(output, LoadOp.DontCare);
            },
            passContext =>
            {
                passContext.Commands.SetPipeline(copy);
                passContext.Commands.PushConstants(new GraphProbeConstants(Vector4.Zero, passContext.ResolveBindless(targets.Color).Value, 0.0f));
                passContext.Commands.Draw(3, 1, 0, 0);
            });
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, Size, Size));
        device.WaitIdle();
        device.Release(copy);
        device.Release(target.Handle);
        return texels;
    }
}
