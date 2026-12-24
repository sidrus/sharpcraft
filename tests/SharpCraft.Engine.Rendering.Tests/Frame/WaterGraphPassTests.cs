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
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class WaterGraphPassTests
{
    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly SceneTargets _targets = new(new TextureRef(0, TextureRef.AllMips, TextureRef.AllLayers), new TextureRef(1, TextureRef.AllMips, TextureRef.AllLayers));

    private readonly Faker _faker = new();

    [Fact]
    public void Add_WithNoWaterMeshAboveWater_ShouldAddNoPass()
    {
        var names = DescribePassNames(CreateContext(_faker.Random.Bool(), false), []);

        names.Should().BeEmpty();
    }

    [Fact]
    public void Add_WhenNoWaterMeshIsInTheFrustumAboveWater_ShouldAddNoPass()
    {
        var behind = new GpuChunkMesh(default, default, default, 6, new Vector3(-8.0f, -128.0f, _faker.Random.Float(20.0f, 200.0f)));

        var names = DescribePassNames(CreateContext(_faker.Random.Bool(), false), [behind]);

        names.Should().BeEmpty();
    }

    [Fact]
    public void Add_WithAVisibleWaterMeshAndSsrOff_ShouldAddTheSnapshotAndTheWater()
    {
        var ahead = CreateVisibleMesh();

        var names = DescribePassNames(CreateContext(false, false), [ahead]);

        names.Should().Equal("Opaque snapshot", "Water");
    }

    [Fact]
    public void Add_WithAVisibleWaterMeshAndSsrOn_ShouldBuildTheHiZPyramidBeforeTheWater()
    {
        var ahead = CreateVisibleMesh();

        var names = DescribePassNames(CreateContext(true, false), [ahead]);

        names.Should().Equal("Opaque snapshot", "Hi-Z build", "Water");
    }

    [Fact]
    public void Add_UnderwaterWithNoVisibleWaterMesh_ShouldAddOnlyTheUnderwaterSnapshotAndTheMedium()
    {
        var behind = new GpuChunkMesh(default, default, default, 6, new Vector3(-8.0f, -128.0f, _faker.Random.Float(20.0f, 200.0f)));

        var names = DescribePassNames(CreateContext(_faker.Random.Bool(), true), [behind]);

        names.Should().Equal("Underwater snapshot", "Underwater medium");
    }

    [Fact]
    public void Add_UnderwaterWithAVisibleWaterMesh_ShouldAddTheMediumAfterTheWater()
    {
        var ahead = CreateVisibleMesh();

        var names = DescribePassNames(CreateContext(false, true), [ahead]);

        names.Should().Equal("Opaque snapshot", "Water", "Underwater snapshot", "Underwater medium");
    }

    private static List<string> DescribePassNames(RenderContext context, IReadOnlyCollection<GpuChunkMesh> meshes)
    {
        var graph = new RenderGraph();
        var device = Substitute.For<IGpuDevice>();
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, GpuBackend.D3D12));
        using var hiZ = new HiZBuffer(device);
        var scene = new ScenePass(graph, pipelines, default, context);

        WaterGraphPass.Add(scene, new WaterDraw(_targets, meshes, [], default, null, null, null, hiZ));

        return [.. graph.Describe().Passes.Select(pass => pass.Name)];
    }

    private GpuChunkMesh CreateVisibleMesh() => new(default, default, default, 6, new Vector3(-8.0f, -128.0f, -_faker.Random.Float(20.0f, 200.0f)));

    private RenderContext CreateContext(bool useSsr, bool isUnderwater) => new(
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
        new EffectSettings(false, false, 0.0f, 0.0f, useSsr, false),
        isUnderwater,
        _faker.Random.Float(0.0f, 100.0f));
}
