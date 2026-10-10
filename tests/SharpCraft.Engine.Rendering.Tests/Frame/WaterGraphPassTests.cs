using System.Numerics;
using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class WaterGraphPassTests
{
    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");

    private readonly Faker _faker = new();

    [Fact]
    public void Add_WithNoWaterMesh_ShouldAddNoPass()
    {
        var graph = new RenderGraph();
        using var pipelines = new PipelineLibrary(Substitute.For<IGpuDevice>(), new ShaderLibrary(_shaderRoot, GpuBackend.D3D12));
        var scene = new ScenePass(graph, pipelines, default, CreateContext());
        var targets = new SceneTargets(new TextureRef(0, TextureRef.AllMips, TextureRef.AllLayers), new TextureRef(1, TextureRef.AllMips, TextureRef.AllLayers));

        WaterGraphPass.Add(scene, new WaterDraw(targets, [], [], default, null, null, null));

        graph.Describe().Passes.Should().BeEmpty();
    }

    [Fact]
    public void Add_WhenNoWaterMeshIsInTheFrustum_ShouldAddNoPass()
    {
        var graph = new RenderGraph();
        using var pipelines = new PipelineLibrary(Substitute.For<IGpuDevice>(), new ShaderLibrary(_shaderRoot, GpuBackend.D3D12));
        var context = CreateContext();
        var scene = new ScenePass(graph, pipelines, default, context);
        var targets = new SceneTargets(new TextureRef(0, TextureRef.AllMips, TextureRef.AllLayers), new TextureRef(1, TextureRef.AllMips, TextureRef.AllLayers));
        var behind = new GpuChunkMesh(default, default, default, 6, new Vector3(-8.0f, -128.0f, _faker.Random.Float(20.0f, 200.0f)));

        WaterGraphPass.Add(scene, new WaterDraw(targets, [behind], [], default, null, null, null));

        graph.Describe().Passes.Should().BeEmpty();
    }

    private RenderContext CreateContext() => new(
        new CameraData(
            Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 1.0f, 0.1f),
            Vector3.Zero,
            _faker.Random.Int(64, 1920),
            _faker.Random.Int(64, 1080)),
        default,
        default,
        default,
        default,
        default,
        new EffectSettings(false, false, 0.0f, 0.0f, true, false),
        false,
        _faker.Random.Float(0.0f, 100.0f));
}
