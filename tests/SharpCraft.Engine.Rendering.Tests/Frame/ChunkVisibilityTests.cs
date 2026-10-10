using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class ChunkVisibilityTests
{
    private const float ChunkSize = 16.0f;
    private const float ChunkHeight = 256.0f;

    private static readonly Matrix4x4 _viewProjection =
        Matrix4x4.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY)
        * ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 1.0f, 0.1f);

    private readonly Faker _faker = new();

    [Fact]
    public void SelectVisible_WhenChunksSurroundTheCamera_ShouldKeepOnlyTheChunkInsideTheFrustum()
    {
        var distance = _faker.Random.Float(20.0f, 200.0f);
        var ahead = CreateMesh(new Vector3(-ChunkSize / 2, -ChunkHeight / 2, -distance - ChunkSize));
        var behind = CreateMesh(new Vector3(-ChunkSize / 2, -ChunkHeight / 2, distance));
        var beside = CreateMesh(new Vector3(distance * 10.0f, -ChunkHeight / 2, -distance - ChunkSize));

        var visible = ChunkVisibility.SelectVisible([behind, ahead, beside], _viewProjection);

        visible.Should().Equal(ahead);
    }

    [Fact]
    public void SelectVisible_WhenAChunkStraddlesTheFrustumEdge_ShouldKeepIt()
    {
        var distance = _faker.Random.Float(20.0f, 200.0f);
        var edgeX = distance * MathF.Tan(float.DegreesToRadians(35.0f));
        var straddling = CreateMesh(new Vector3(edgeX - (ChunkSize / 2), -ChunkHeight / 2, -distance - (ChunkSize / 2)));

        var visible = ChunkVisibility.SelectVisible([straddling], _viewProjection);

        visible.Should().Equal(straddling);
    }

    private GpuChunkMesh CreateMesh(Vector3 origin) => new(
        new BufferHandle(_faker.Random.UInt(), 1),
        new BindlessIndex(_faker.Random.UInt()),
        new BufferHandle(_faker.Random.UInt(), 1),
        _faker.Random.Int(1, 1000),
        origin);
}
