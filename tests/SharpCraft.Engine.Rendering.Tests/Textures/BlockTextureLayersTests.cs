using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class BlockTextureLayersTests
{
    private readonly Faker _faker = new();
    private readonly BlockRegistry _blocks = new();
    private readonly Dictionary<ResourceLocation, BlockTextureLayer> _layers = [];

    [Theory]
    [InlineData(Direction.Up, 0)]
    [InlineData(Direction.Down, 1)]
    [InlineData(Direction.North, 2)]
    [InlineData(Direction.South, 2)]
    [InlineData(Direction.East, 2)]
    [InlineData(Direction.West, 2)]
    public void ResolveUvs_WhenEveryFaceHasAMaterial_ShouldUseTheMaterialOfTheFace(Direction direction, int face)
    {
        var materials = new[] { GenerateMaterial(), GenerateMaterial(), GenerateMaterial() };
        var blockId = RegisterBlock(GenerateBlock() with
        {
            MaterialTop = materials[0],
            MaterialBottom = materials[1],
            MaterialSides = materials[2]
        });

        var uvs = ResolveUvs(blockId, direction);

        uvs.Should().Equal(ExpectCorners(_layers[materials[face]].Index));
    }

    [Fact]
    public void ResolveUvs_WhenTheMaterialDoesNotTileVertically_ShouldRaiseEveryVByTwo()
    {
        var sides = GenerateMaterial();
        _layers[sides] = _layers[sides] with { TilesVertically = false };
        var blockId = RegisterBlock(GenerateBlock() with { MaterialSides = sides });

        var uvs = ResolveUvs(blockId, _faker.PickRandom<Direction>());

        uvs.Should().Equal(ExpectCorners(_layers[sides].Index).Select((value, index) => index % 2 == 1 ? value + 2f : value));
    }

    [Theory]
    [InlineData(Direction.Up)]
    [InlineData(Direction.Down)]
    public void ResolveUvs_WhenTheTopAndBottomHaveNoMaterial_ShouldFallBackToTheSides(Direction direction)
    {
        var sides = GenerateMaterial();
        var blockId = RegisterBlock(GenerateBlock() with { MaterialSides = sides });

        var uvs = ResolveUvs(blockId, direction);

        uvs.Should().Equal(ExpectCorners(_layers[sides].Index));
    }

    [Fact]
    public void ResolveUvs_WhenTheBlockIsUnknown_ShouldWriteZeros()
    {
        var uvs = ResolveUvs(_faker.Random.UShort(1), _faker.PickRandom<Direction>());

        uvs.Should().Equal(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
    }

    [Fact]
    public void ResolveUvs_WhenTheMaterialHasNoLayer_ShouldWriteZeros()
    {
        var blockId = RegisterBlock(GenerateBlock() with { MaterialSides = GenerateLocation() });

        var uvs = ResolveUvs(blockId, _faker.PickRandom<Direction>());

        uvs.Should().Equal(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
    }

    [Fact]
    public void ResolveUvs_WhenTheBlockHasNoMaterial_ShouldWriteZeros()
    {
        var blockId = RegisterBlock(GenerateBlock());

        var uvs = ResolveUvs(blockId, _faker.PickRandom<Direction>());

        uvs.Should().Equal(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
    }

    private ResourceLocation GenerateLocation() => new(_faker.Internet.DomainWord(), _faker.Random.Guid().ToString("N"));

    private ResourceLocation GenerateMaterial()
    {
        var location = GenerateLocation();
        _layers[location] = new BlockTextureLayer(_faker.Random.Int(0, 2047), true);
        return location;
    }

    private BlockDefinition GenerateBlock() => new(GenerateLocation(), _faker.Commerce.ProductName());

    private ushort RegisterBlock(BlockDefinition block)
    {
        _blocks.Register(block.Id, block);
        return _blocks.GetId(block.Id);
    }

    private float[] ResolveUvs(ushort blockId, Direction direction)
    {
        var uvs = Enumerable.Repeat(_faker.Random.Float(1f, 9f), 8).ToArray();
        new BlockTextureLayers(_layers, _blocks).ResolveUvs(blockId, direction, uvs);
        return uvs;
    }

    private static float[] ExpectCorners(int layer)
    {
        var left = 2f * layer;
        return [left, 1f, left + 1f, 1f, left + 1f, 0f, left, 0f];
    }
}
