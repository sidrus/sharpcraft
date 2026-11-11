using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class BlockTextureArrayBuilderTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Build_WhenGivenSeveralMaterials_ShouldAssignLayersInInputOrder()
    {
        var materials = Enumerable.Range(0, _faker.Random.Int(2, 6))
            .Select(_ => GenerateMaterial(1 << _faker.Random.Int(0, 3)))
            .ToList();

        var arrays = BlockTextureArrayBuilder.Build(materials);

        arrays.Layers.Should().BeEquivalentTo(materials
            .Select((material, layer) => (material.Key, new BlockTextureLayer(layer, material.Value.TilesVertically)))
            .ToDictionary());
    }

    [Fact]
    public void Build_WhenMaterialSizesDiffer_ShouldSizeEveryArrayToTheLargestMaterial()
    {
        var largest = 1 << _faker.Random.Int(2, 4);
        var materials = new[] { GenerateMaterial(largest / 4), GenerateMaterial(largest), GenerateMaterial(largest / 2) };

        var arrays = BlockTextureArrayBuilder.Build(materials);

        new[] { arrays.Albedo.Size, arrays.Normal.Size, arrays.Specular.Size }.Should().Equal(largest, largest, largest);
    }

    [Fact]
    public void Build_WhenASingleTexelMaterialSitsBesideALargerOne_ShouldReplicateItsTexelAcrossItsLayer()
    {
        var large = GenerateMaterial(2);
        var small = GenerateMaterial(1);

        var arrays = BlockTextureArrayBuilder.Build([large, small]);

        var expected = large.Value.Albedo
            .Concat(Enumerable.Repeat(small.Value.Albedo, 4).SelectMany(texel => texel));
        arrays.Albedo.Mips[0].Should().Equal(expected);
    }

    [Fact]
    public void Build_WhenGivenNoMaterials_ShouldThrow()
    {
        var build = () => BlockTextureArrayBuilder.Build([]);

        build.Should().Throw<ArgumentException>().WithParameterName("materials");
    }

    private KeyValuePair<ResourceLocation, BlockMaterialImages> GenerateMaterial(int size)
    {
        var location = new ResourceLocation(_faker.Internet.DomainWord(), _faker.Random.Guid().ToString("N"));
        var images = new BlockMaterialImages(
            size,
            _faker.Random.Bytes(size * size * 4),
            _faker.Random.Bytes(size * size * 4),
            _faker.Random.Bytes(size * size * 4))
        {
            TilesVertically = _faker.Random.Bool()
        };
        return KeyValuePair.Create(location, images);
    }
}
