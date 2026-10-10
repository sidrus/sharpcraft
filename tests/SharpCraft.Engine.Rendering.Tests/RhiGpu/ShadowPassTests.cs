using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class ShadowPassTests(GpuDeviceFixture fixture)
{
    private const float DepthTolerance = 1e-4f;
    private const float BlockTop = 1.0f;
    private const float BesideDistance = 3.0f;
    private const int MapSize = (int)ShadowMapSettings.MapSize;

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_WhenTheBlockFallsInsideACascade_ShouldStoreTheBlockTopDepthAboveTheGroundBesideIt(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, _faker.Random.Float(30.0f, 80.0f));
        var groundBeside = scene.Beside * BesideDistance;

        var layers = Render(device, scene);

        var checkedLayers = 0;
        for (var cascade = 0; cascade < layers.Length; cascade++)
        {
            var matrix = scene.Cascades.LightSpaceMatrices[cascade];
            if (FindTexel(matrix, new Vector3(0.0f, BlockTop, 0.0f)) is not { } top || FindTexel(matrix, groundBeside) is not { } beside)
            {
                continue;
            }

            var topDepth = Read(layers[cascade], top);
            var besideDepth = Read(layers[cascade], beside);
            topDepth.Should().BeApproximately(CalculateDepthOnPlane(matrix, top, BlockTop), DepthTolerance);
            besideDepth.Should().BeApproximately(CalculateDepthOnPlane(matrix, beside, 0.0f), DepthTolerance);
            topDepth.Should().BeGreaterThan(besideDepth);
            checkedLayers++;
        }

        checkedLayers.Should().BePositive();
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Add_ForATexelOutsideTheCasters_ShouldStoreTheClearedDepth(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var scene = new ShadowScene(device, _faker.Random.Float(30.0f, 80.0f));

        var layers = Render(device, scene);

        foreach (var layer in layers)
        {
            Read(layer, (0, 0)).Should().Be(0.0f);
            Read(layer, (MapSize - 1, MapSize - 1)).Should().Be(0.0f);
        }

        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector4[][] Render(IGpuDevice device, ShadowScene scene)
    {
        using var map = new ShadowMap(device);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        using var executor = new RenderGraphExecutor(device);
        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        scene.AddPasses(graph, pipelines, map);
        executor.Execute(graph, commands);
        device.EndFrame(commands);

        var probe = new GpuProbe(device);
        var texture = new ProbeTexture(map.Texture, map.Desc);
        _ = texture.TransitionTo(TextureState.DepthStencilWrite);
        return
        [
            .. Enumerable
                .Range(0, ShadowMapSettings.CascadeCount)
                .Select(layer => probe.ReadTexture(texture, new TextureRegion(0, 0, 0, MapSize, MapSize, layer)))
        ];
    }

    private static float Read(Vector4[] layer, (int X, int Y) texel) => layer[(texel.Y * MapSize) + texel.X].X;

    private static (int X, int Y)? FindTexel(Matrix4x4 lightSpace, Vector3 position)
    {
        var projected = Vector4.Transform(position, lightSpace);
        var x = (int)MathF.Floor(((projected.X * 0.5f) + 0.5f) * MapSize);
        var y = (int)MathF.Floor((0.5f - (projected.Y * 0.5f)) * MapSize);
        return x is >= 0 and < MapSize && y is >= 0 and < MapSize ? (x, y) : null;
    }

    private static float CalculateDepthOnPlane(Matrix4x4 lightSpace, (int X, int Y) texel, float height)
    {
        Matrix4x4.Invert(lightSpace, out var inverse);
        var ndcX = (((texel.X + 0.5f) / MapSize) * 2.0f) - 1.0f;
        var ndcY = 1.0f - (((texel.Y + 0.5f) / MapSize) * 2.0f);
        var nearEnd = Vector4.Transform(new Vector4(ndcX, ndcY, 0.0f, 1.0f), inverse);
        var farEnd = Vector4.Transform(new Vector4(ndcX, ndcY, 1.0f, 1.0f), inverse);
        return (height - nearEnd.Y) / (farEnd.Y - nearEnd.Y);
    }
}
