using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Textures;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class BlockMaterialImagesTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Create_WhenTheNormalMapIsMissing_ShouldFillTheFlatNormal()
    {
        var size = GenerateSize();

        var images = BlockMaterialImages.Create(GenerateImage(size, size), null, GenerateImage(size, size));

        images.Normal.Should().Equal(Fill(size, 128, 128, 255, 255));
    }

    [Fact]
    public void Create_WhenTheSpecularMapIsMissing_ShouldFillTheDefaultDielectric()
    {
        var size = GenerateSize();

        var images = BlockMaterialImages.Create(GenerateImage(size, size), GenerateImage(size, size), null);

        images.Specular.Should().Equal(Fill(size, 77, 10, 0, 255));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 3)]
    public void Create_WhenTheAlbedoIsNotASquarePowerOfTwo_ShouldThrowNamingTheAlbedo(int width, int height)
    {
        var create = () => BlockMaterialImages.Create(GenerateImage(width, height), null, null);

        create.Should().Throw<ArgumentException>().WithParameterName("albedo");
    }

    [Fact]
    public void Create_WhenTheSpecularMapDiffersInSize_ShouldThrowNamingTheSpecularMap()
    {
        var size = GenerateSize();

        var create = () => BlockMaterialImages.Create(GenerateImage(size, size), null, GenerateImage(size * 2, size * 2));

        create.Should().Throw<ArgumentException>().WithParameterName("specular");
    }

    [Fact]
    public void Create_WhenTheNormalMapDiffersInSize_ShouldThrowNamingTheNormalMap()
    {
        var size = GenerateSize();

        var create = () => BlockMaterialImages.Create(GenerateImage(size * 2, size * 2), GenerateImage(size, size), null);

        create.Should().Throw<ArgumentException>().WithParameterName("normal");
    }

    private int GenerateSize() => 1 << _faker.Random.Int(0, 4);

    private RgbaImage GenerateImage(int width, int height) => new(width, height, _faker.Random.Bytes(width * height * 4));

    private static byte[] Fill(int size, byte red, byte green, byte blue, byte alpha) =>
        Enumerable.Repeat(new[] { red, green, blue, alpha }, size * size)
            .SelectMany(texel => texel)
            .ToArray();
}
