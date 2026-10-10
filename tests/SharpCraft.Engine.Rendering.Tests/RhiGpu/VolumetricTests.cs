using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class VolumetricTests
{
    private const int Size = 64;
    private const float NearPlane = 0.1f;
    private const float UnchangedTolerance = 1e-3f;
    private const float BlendTolerance = 3e-3f;
    private const float ShadowedScatterRatio = 0.5f;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    private readonly GpuDeviceFixture _fixture;
    private readonly Faker _faker = new();
    private readonly Vector3 _sunDirection;
    private readonly RenderContext _context;

    public VolumetricTests(GpuDeviceFixture fixture)
    {
        _fixture = fixture;
        var azimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var elevation = float.DegreesToRadians(_faker.Random.Float(10.0f, 30.0f));
        _sunDirection = -new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
        var eye = new Vector3(_faker.Random.Float(-100.0f, 100.0f), _faker.Random.Float(60.0f, 66.0f), _faker.Random.Float(-100.0f, 100.0f));
        var horizon = new Vector3(MathF.Cos(azimuth), 0.0f, MathF.Sin(azimuth));
        var sunColor = new Vector3(_faker.Random.Float(0.8f, 1.0f), _faker.Random.Float(0.8f, 1.0f), _faker.Random.Float(0.8f, 1.0f));
        var fogColor = new Vector3(_faker.Random.Float(0.02f, 0.1f), _faker.Random.Float(0.02f, 0.1f), _faker.Random.Float(0.02f, 0.1f));
        _context = new RenderContext(
            new CameraData(
                Matrix4x4.CreateLookAt(eye, eye + horizon, Vector3.UnitY),
                ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 1.0f, NearPlane),
                eye,
                Size,
                Size),
            new FogData(fogColor, 0.0f, 0.0f),
            new SceneLighting(new DirectionalLightData(_sunDirection,sunColor, _faker.Random.Float(0.2f, 0.5f)), []),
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
    public void Add_WithZeroDensity_ShouldLeaveTheSceneUnchanged(GpuBackend backend)
    {
        var clearColor = CreateClearColor(0.0f, 1.0f);
        var fog = CreateFog() with { Density = 0.0f };

        var texels = Render(backend, clearColor, fog, false);

        var colors = texels.Select(texel => texel with { W = 0.0f }).ToList();
        colors.ShouldBeApproximately([.. Enumerable.Repeat(clearColor with { W = 0.0f }, texels.Length)], UnchangedTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithFog_ShouldScaleTheSceneByOneTransmittanceAcrossTheChannels(GpuBackend backend)
    {
        var first = CreateClearColor(0.0f, 0.4f);
        var second = CreateClearColor(0.6f, 1.0f);
        var fog = CreateFog();
        var clearDifference = new Vector3(first.X - second.X, first.Y - second.Y, first.Z - second.Z);

        var overFirst = Render(backend, first, fog, false);
        var overSecond = Render(backend, second, fog, false);

        var differences = overFirst.Zip(overSecond, (a, b) => new Vector4(a.X - b.X, a.Y - b.Y, a.Z - b.Z, 0.0f)).ToList();
        var transmittances = differences
            .Select(difference => Vector3.Dot(new Vector3(difference.X, difference.Y, difference.Z), clearDifference) / clearDifference.LengthSquared())
            .ToList();
        transmittances.Should().AllSatisfy(transmittance => transmittance.Should().BeInRange(BlendTolerance, 1.0f - BlendTolerance));
        differences.ShouldBeApproximately([.. transmittances.Select(transmittance => new Vector4(clearDifference * transmittance, 0.0f))], BlendTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WithAFullyBlockingShadowMap_ShouldScatterLessThanHalfTheUnshadowedLight(GpuBackend backend)
    {
        var black = new Vector4(0.0f, 0.0f, 0.0f, 1.0f);
        var fog = CreateFog();

        var unshadowed = CalculateMeanInScatter(Render(backend, black, fog, false));
        var shadowed = CalculateMeanInScatter(Render(backend, black, fog, true));

        unshadowed.Should().BePositive();
        shadowed.Should().BeLessThan(unshadowed * ShadowedScatterRatio);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float CalculateMeanInScatter(Vector4[] texels) =>
        texels.Average(texel => (texel.X + texel.Y + texel.Z) / 3.0f);

    private Vector4 CreateClearColor(float minimum, float maximum) => new(
        _faker.Random.Float(minimum, maximum),
        _faker.Random.Float(minimum, maximum),
        _faker.Random.Float(minimum, maximum),
        1.0f);

    private VolumetricFog CreateFog() => new(
        _faker.Random.Float(0.04f, 0.08f),
        _faker.Random.Float(0.005f, 0.02f),
        _faker.Random.Float(0.5f, 0.9f),
        _faker.Random.Int(64, 128),
        _faker.Random.Int(0, 1000));

    private Vector4[] Render(GpuBackend backend, Vector4 clearColor, VolumetricFog fog, bool shadowed)
    {
        var device = _fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var target = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource | TextureUsage.CopySource));
        var depthDesc = new TextureDesc(Size, Size, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var executor = new RenderGraphExecutor(device);
        using var shadowMap = shadowed ? new ShadowMap(device) : null;

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var shadows = shadowMap is null
            ? null
            : new ShadowLighting(ShadowCascades.ComputeReversedDepth(_context.Camera, _sunDirection), shadowMap.View);
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(_context, new FrameLighting(shadows, null, null, null, 0), FrameCamera.Create(_context.Camera, 0, false, null)));
        var scene = new ScenePass(graph, pipelines, frameConstants, _context);
        var color = graph.ImportTexture("Scene color", target.Handle, target.Desc, _undefined, _copySource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Scene",
            pass =>
            {
                depth = pass.CreateTexture("Scene depth", depthDesc);
                pass.WriteColor(color, LoadOp.Clear, clearColor);
                pass.WriteDepth(depth, LoadOp.Clear);
            },
            _ => { });
        var map = shadowMap is null ? (TextureRef?)null : AddBlockingShadowMap(graph, shadowMap);
        VolumetricGraphPass.Add(
            scene,
            new VolumetricDraw(new SceneTargets(color, depth), map, fog.Density, fog.Extinction, fog.Intensity, fog.Samples, fog.FrameIndex));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = probe.ReadTexture(target, new TextureRegion(0, 0, 0, Size, Size));

        device.Release(target.Handle);
        return texels;
    }

    private static TextureRef AddBlockingShadowMap(RenderGraph graph, ShadowMap shadowMap)
    {
        var map = graph.ImportTexture("Shadow map", shadowMap.Texture, shadowMap.Desc, _undefined, null);
        for (var cascade = 0; cascade < ShadowMapSettings.CascadeCount; cascade++)
        {
            var layer = map.SelectLayer(cascade);
            graph.AddPass($"Shadow clear {cascade}", pass => pass.WriteDepth(layer, LoadOp.Clear, 1.0f), _ => { });
        }

        return map;
    }
}
