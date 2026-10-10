using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class LightClustersTests(GpuDeviceFixture fixture)
{
    private const int CountsSize = ClusterGrid.ClusterCount * sizeof(uint);
    private const int IndicesSize = ClusterGrid.ClusterCount * ClusterGrid.MaxLightsPerCluster * sizeof(uint);
    private const float TieMargin = 5e-3f;
    private const float PastTheScreenSpread = 1.2f;
    private const float OnScreenSpread = 0.95f;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPass_WithFakerLightsInFrontOfTheCamera_ShouldMatchTheCpuAssignmentInEveryCluster(GpuBackend backend)
    {
        var camera = CreateCamera();
        var allBounds = CreateAllBounds(camera.Projection);
        var lights = Enumerable.Range(0, _faker.Random.Int(32, 96))
            .Select(_ => CreateLightClearOfClusterFaces(camera, allBounds))
            .ToList();
        var spheres = lights
            .Select(light => new ViewSpaceSphere(Vector3.Transform(light.Position, camera.View), light.Range))
            .ToList();

        var lists = Run(backend, new LightClusterFrame(camera.View, camera.Projection, lights));

        lists.Should().BeEquivalentTo(allBounds.Select(bounds => ClusterLightAssignment.Assign(bounds, spheres)), options => options.WithStrictOrdering());
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPass_WithMoreLightsThanTheFrameCap_ShouldNeverListALightPastTheCap(GpuBackend backend)
    {
        var camera = CreateCamera();
        var culled = Enumerable.Range(0, ClusterGrid.MaxLights).Select(_ => CreateLight(camera, PastTheScreenSpread));
        var beyondCap = Enumerable.Range(0, 300 - ClusterGrid.MaxLights).Select(_ => new PointLightData(camera.Position, Vector3.One, Range: 1000f));

        var lists = Run(backend, new LightClusterFrame(camera.View, camera.Projection, [.. culled, .. beyondCap]));

        var listed = lists.SelectMany(list => list).ToList();
        listed.Should().NotBeEmpty();
        listed.Max().Should().BeLessThan(ClusterGrid.MaxLights);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPass_WithMoreLightsAtOnePointThanTheClusterCap_ShouldListTheLowestIndicesWhereThePointLies(GpuBackend backend)
    {
        var camera = CreateCamera();
        var light = CreateLight(camera, OnScreenSpread);
        var center = Vector3.Transform(light.Position, camera.View);
        var containing = CreateAllBounds(camera.Projection)
            .Select((bounds, index) => (Bounds: bounds, Index: index))
            .Where(cluster => Vector3.Clamp(center, cluster.Bounds.Min, cluster.Bounds.Max) == center)
            .Select(cluster => cluster.Index)
            .ToList();

        var lists = Run(backend, new LightClusterFrame(camera.View, camera.Projection, Enumerable.Repeat(light, 120).ToList()));

        containing.Should().NotBeEmpty();
        containing.Select(index => lists[index]).Should().AllBeEquivalentTo(Enumerable.Range(0, ClusterGrid.MaxLightsPerCluster), options => options.WithStrictOrdering());
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static List<ClusterBounds> CreateAllBounds(Matrix4x4 projection)
    {
        var tanHalfFov = new Vector2(1f / projection.M11, 1f / projection.M22);
        return Enumerable.Range(0, ClusterGrid.ClusterCount)
            .Select(index => ClusterGrid.CalculateBounds(index, tanHalfFov))
            .ToList();
    }

    private static float MeasureGapToSurface(ClusterBounds bounds, ViewSpaceSphere sphere) =>
        Vector3.Distance(Vector3.Clamp(sphere.Center, bounds.Min, bounds.Max), sphere.Center) - sphere.Radius;

    private List<int[]> Run(GpuBackend backend, LightClusterFrame frame)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var executor = new RenderGraphExecutor(device);
        using var clusters = new LightClusters(device, pipelines);
        var countsReadback = device.CreateBuffer(new BufferDesc(CountsSize, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Cluster counts readback");
        var indicesReadback = device.CreateBuffer(new BufferDesc(IndicesSize, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Cluster indices readback");

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var views = clusters.AddPass(graph, frame);
        graph.AddPass(
            "Readback",
            pass =>
            {
                pass.CopySource(views.CountsBuffer);
                pass.CopySource(views.IndicesBuffer);
                pass.MarkSideEffects();
            },
            context =>
            {
                context.Commands.CopyBuffer(context.ResolveBuffer(views.CountsBuffer), 0, countsReadback, 0, CountsSize);
                context.Commands.CopyBuffer(context.ResolveBuffer(views.IndicesBuffer), 0, indicesReadback, 0, IndicesSize);
            });
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        device.WaitIdle();

        var counts = MemoryMarshal.Cast<byte, uint>(device.MapBuffer(countsReadback)).ToArray();
        var indices = MemoryMarshal.Cast<byte, uint>(device.MapBuffer(indicesReadback)).ToArray();
        device.Release(countsReadback);
        device.Release(indicesReadback);
        return counts
            .Select((count, cluster) => indices
                .Skip(cluster * ClusterGrid.MaxLightsPerCluster)
                .Take((int)count)
                .Select(index => (int)index)
                .ToArray())
            .ToList();
    }

    private ClusterCamera CreateCamera()
    {
        var position = new Vector3(_faker.Random.Float(-50f, 50f), _faker.Random.Float(-50f, 50f), _faker.Random.Float(-50f, 50f));
        var yaw = float.DegreesToRadians(_faker.Random.Float(-180f, 180f));
        var pitch = float.DegreesToRadians(_faker.Random.Float(-60f, 60f));
        var forward = new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw));
        var aspect = _faker.Random.Float(1f, 2.4f);
        return new ClusterCamera(
            position,
            Matrix4x4.CreateLookAt(position, position + forward, Vector3.UnitY),
            ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(50f, 100f)), aspect, ClusterGrid.NearDepth));
    }

    private PointLightData CreateLight(ClusterCamera camera, float screenSpread)
    {
        var depth = _faker.Random.Float(0.5f, 80f);
        var viewPosition = new Vector3(
            _faker.Random.Float(-screenSpread, screenSpread) * depth / camera.Projection.M11,
            _faker.Random.Float(-screenSpread, screenSpread) * depth / camera.Projection.M22,
            -depth);
        Matrix4x4.Invert(camera.View, out var inverseView);
        return new PointLightData(
            Vector3.Transform(viewPosition, inverseView),
            new Vector3(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float()),
            _faker.Random.Float(0.1f, 10f),
            _faker.Random.Float(0.5f, 2f),
            _faker.Random.Float(0f, 0.5f),
            _faker.Random.Float(0f, 0.1f),
            _faker.Random.Float(0.5f, 10f));
    }

    private PointLightData CreateLightClearOfClusterFaces(ClusterCamera camera, List<ClusterBounds> allBounds)
    {
        while (true)
        {
            var light = CreateLight(camera, PastTheScreenSpread);
            var sphere = new ViewSpaceSphere(Vector3.Transform(light.Position, camera.View), light.Range);
            if (allBounds.All(bounds => MathF.Abs(MeasureGapToSurface(bounds, sphere)) > TieMargin))
            {
                return light;
            }
        }
    }
}
