using System.Diagnostics;
using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rhi;
using SharpCraft.Engine.Universe;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class BlockEditRemeshTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 1.0f / 255.0f;
    private const float MinChangedFraction = 0.01f;

    private static readonly TimeSpan _remeshTimeout = TimeSpan.FromSeconds(30);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void AddPasses_WhenABlockIsEdited_ShouldDrawTheEditFromTheFrameItsUploadLands(GpuBackend backend)
    {
        using var scene = new SyntheticScene(fixture.GetDevice(backend));
        scene.MakeFramesRepeatable();
        scene.Settings.UseSkyVisibility = false;
        var before = scene.RenderUntilMeshed();
        var chunk = scene.World.GetOrCreateChunk(new(0, -1));

        for (var y = 1; y <= 3; y++)
        {
            scene.World.SetBlock(8, y, -8, SyntheticScene.Stone);
        }

        chunk.MarkDirty();
        var (stale, landed, next) = RenderUntilUploadLands(scene, chunk);

        stale.Should().AllSatisfy(frame => frame.ShouldBeApproximately(before, Tolerance));
        CalculateChangedFraction(before, landed).Should().BeGreaterThan(MinChangedFraction);
        next.ShouldBeApproximately(landed, Tolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static (IReadOnlyList<Vector4[]> Stale, Vector4[] Landed, Vector4[] Next) RenderUntilUploadLands(SyntheticScene scene, Chunk chunk)
    {
        var stale = new List<Vector4[]>();
        var resident = FindMesh(scene, chunk);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < _remeshTimeout)
        {
            var frame = scene.RenderFrame();
            if (FindMesh(scene, chunk) != resident)
            {
                return (stale, frame, scene.RenderFrame());
            }

            stale.Add(frame);
        }

        throw new TimeoutException($"The edited chunk's mesh was not uploaded within {_remeshTimeout}.");
    }

    private static GpuChunkMesh FindMesh(SyntheticScene scene, Chunk chunk) =>
        scene.Chunks.Meshes.Single(mesh => mesh.Origin == chunk.WorldPosition);

    private static float CalculateChangedFraction(IReadOnlyList<Vector4> first, IReadOnlyList<Vector4> second) =>
        first
            .Zip(second, (a, b) => Vector4.Abs(a - b))
            .Count(difference => MathF.Max(MathF.Max(difference.X, difference.Y), difference.Z) > Tolerance)
        / (float)first.Count;
}
