using AwesomeAssertions;
using Bogus;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.Universe;
using System.Runtime.CompilerServices;

namespace SharpCraft.Engine.Tests.Universe;

public class ChunkTests
{
    private static readonly ResourceLocation Stone = new("sharpcraft", "stone");

    private readonly Faker _faker = new();

    private static BlockRegistry Blocks()
    {
        var registry = new BlockRegistry();
        registry.Register(Stone, new BlockDefinition(Stone, "Stone"));
        return registry;
    }

    private static void NoUvs(ushort blockId, Direction dir, Span<float> uvs)
    {
    }

    [Fact]
    public void GenerateMesh_BlockEditedWhileMeshing_ShouldIncludeEditOnNextMesh()
    {
        var coord = new Vector2<int>(_faker.Random.Int(-1000, 1000), _faker.Random.Int(-1000, 1000));
        using var chunk = new Chunk(coord, Blocks());
        var world = Substitute.For<IWorld>();
        var y = _faker.Random.Int(1, Chunk.Height - 2);
        var firstX = _faker.Random.Int(1, 5);
        var secondX = _faker.Random.Int(8, Chunk.Size - 2);
        var z = _faker.Random.Int(1, Chunk.Size - 2);
        chunk.SetBlock(firstX, y, z, Stone);
        var edited = false;

        chunk.GenerateMesh(world, (_, _, _) =>
        {
            if (!edited)
            {
                edited = true;
                chunk.SetBlock(secondX, y, z, Stone);
            }
        });
        chunk.GenerateMesh(world, NoUvs);

        (chunk.OpaqueMesh.Indices.Length / 6).Should().Be(12);
    }

    [Fact]
    public void GenerateMesh_WhenTheThreadHasMeshedBefore_ShouldAllocateLessThanOneBlockSnapshot()
    {
        var snapshotBytes = (long)Chunk.Size * Chunk.Height * Chunk.Size * Unsafe.SizeOf<Block>();
        var coord = new Vector2<int>(_faker.Random.Int(-1000, 1000), _faker.Random.Int(-1000, 1000));
        using var chunk = new Chunk(coord, Blocks());
        var world = Substitute.For<IWorld>();
        for (var placed = _faker.Random.Int(1, 40); placed > 0; placed--)
        {
            chunk.SetBlock(_faker.Random.Int(0, Chunk.Size - 1), _faker.Random.Int(0, Chunk.Height - 1), _faker.Random.Int(0, Chunk.Size - 1), Stone);
        }

        chunk.GenerateMesh(world, NoUvs);
        chunk.MarkDirty();

        var before = GC.GetAllocatedBytesForCurrentThread();
        chunk.GenerateMesh(world, NoUvs);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThan(snapshotBytes);
    }
}
