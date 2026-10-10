using System.Numerics;
using AwesomeAssertions;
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
public class SunPassTests(GpuDeviceFixture fixture)
{
    private const int Size = 64;
    private const float DiskCenterFieldOfViewDegrees = 5.0f;

    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly Vector4 _black = new(0.0f, 0.0f, 0.0f, 1.0f);

    public static TheoryData<GpuBackend, float> CeilingElevations { get; } = BackendTheoryData.CrossWith([45.0f, 90.0f]);

    public static TheoryData<GpuBackend, float> HeadroomElevations { get; } = BackendTheoryData.CrossWith([0.5f, 5.0f, 15.0f, 20.0f, 30.0f, 45.0f, 90.0f]);

    [Theory]
    [MemberData(nameof(CeilingElevations))]
    public void Add_WhenTheDiskFitsTheSceneCeiling_ShouldWriteThePreExposedDiskLuminance(GpuBackend backend, float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var expected = Photometry.SunDiskLuminance(DaylightModel.DirectNormalIlluminance(elevation))
            * DaylightModel.PreExposure(elevation);

        var center = RenderDiskCenter(backend, elevationDegrees);

        center.X.Should().BeApproximately(expected, expected * 0.01f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(HeadroomElevations))]
    public void Add_AtAnySunElevation_ShouldLeaveTheAdditivePassesHeadroom(GpuBackend backend, float elevationDegrees)
    {
        var center = RenderDiskCenter(backend, elevationDegrees);

        center.X.Should().BeLessThanOrEqualTo(Photometry.HalfPrecisionSceneCeiling);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_AtZenith_ShouldSubtendTheSolarAngularDiameter(GpuBackend backend)
    {
        const int wide = 512;
        const float fieldOfViewDegrees = 5.0f;
        var halfHeight = MathF.Tan(float.DegreesToRadians(fieldOfViewDegrees) * 0.5f);
        var expected = 2.0f * MathF.Tan(Photometry.SunAngularRadiusRadians) / halfHeight * (wide / 2.0f);

        var texels = Render(backend, 90.0f, wide, fieldOfViewDegrees);
        var lit = texels
            .Skip(wide / 2 * wide)
            .Take(wide)
            .Count(texel => texel.X > 0.0f);

        ((float)lit).Should().BeApproximately(expected, expected * 0.1f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector4 RenderDiskCenter(GpuBackend backend, float elevationDegrees) =>
        Render(backend, elevationDegrees, Size, DiskCenterFieldOfViewDegrees)[((Size / 2) * Size) + (Size / 2)];

    private Vector4[] Render(GpuBackend backend, float elevationDegrees, int size, float fieldOfViewDegrees)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = probe.CreateTexture(new TextureDesc(size, size, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var depthDesc = target.Desc with { Format = Format.D32Float, Usage = TextureUsage.DepthStencil };
        var context = CreateContext(elevationDegrees, size, fieldOfViewDegrees);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var color = graph.ImportTexture("Target", target.Handle, target.Desc, _undefined, _copySource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Clear",
            pass =>
            {
                depth = pass.CreateTexture("Depth", depthDesc);
                pass.WriteColor(color, LoadOp.Clear, _black);
                pass.WriteDepth(depth, LoadOp.Clear);
            },
            _ => { });
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), FrameCamera.Create(context.Camera, 0, false, null)));
        SunGraphPass.Add(new ScenePass(graph, pipelines, frameConstants, context), new SceneTargets(color, depth));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, size, size));
        device.Release(target.Handle);
        return texels;
    }

    private static RenderContext CreateContext(float elevationDegrees, int size, float fieldOfViewDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var travelDirection = new Vector3(-MathF.Cos(elevation), -MathF.Sin(elevation), 0.0f);
        var toSun = -travelDirection;

        return RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(Vector3.Zero, toSun, Vector3.UnitZ),
            projection: Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(fieldOfViewDegrees), 1.0f, 0.1f, 1000.0f),
            cameraPosition: Vector3.Zero,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: size,
            screenHeight: size,
            sun: new DirectionalLightData(travelDirection, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: null);
    }
}
