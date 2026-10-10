using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class AtlasPackerTests
{
    private static readonly byte[] _flatNormal = [128, 128, 255, 255];

    private readonly Faker _faker = new();

    [Fact]
    public void Pack_WhenTexturesShareATileSize_ShouldPlaceThemInASquareGrid()
    {
        var width = _faker.Random.Int(4, 32);
        var height = _faker.Random.Int(4, 32);
        var textures = GenerateTextures(4, width, height);

        var atlas = AtlasPacker.Pack(textures);

        atlas.Uvs.Should().BeEquivalentTo(new Dictionary<ResourceLocation, (float U, float V, float Width, float Height)>
        {
            [textures[0].Key] = (0.0f, 0.0f, 0.5f, 0.5f),
            [textures[1].Key] = (0.5f, 0.0f, 0.5f, 0.5f),
            [textures[2].Key] = (0.0f, 0.5f, 0.5f, 0.5f),
            [textures[3].Key] = (0.5f, 0.5f, 0.5f, 0.5f)
        });
    }

    [Fact]
    public void Pack_WhenATextureHasNoNormalMap_ShouldFillItsTileWithTheFlatNormal()
    {
        var size = _faker.Random.Int(4, 32);
        var textures = GenerateTextures(2, size, size);
        textures[1] = new KeyValuePair<ResourceLocation, TextureData>(textures[1].Key, textures[1].Value with { NormalData = null });

        var atlas = AtlasPacker.Pack(textures);

        var secondTile = Enumerable.Range(0, size)
            .SelectMany(y => atlas.Normal.Skip(((y * atlas.Width) + size) * 4).Take(size * 4))
            .ToArray();
        secondTile.Should().Equal(Enumerable.Repeat(_flatNormal, size * size).SelectMany(pixel => pixel));
    }

    private List<KeyValuePair<ResourceLocation, TextureData>> GenerateTextures(int count, int width, int height) =>
        new Faker<TextureData>()
            .CustomInstantiator(faker => new TextureData(
                width,
                height,
                faker.Random.Bytes(width * height * 4),
                faker.Random.Bytes(width * height * 4)))
            .Generate(count)
            .Select(texture => new KeyValuePair<ResourceLocation, TextureData>(
                new ResourceLocation(_faker.Internet.DomainWord(), _faker.Random.Guid().ToString("N")),
                texture))
            .ToList();
}
