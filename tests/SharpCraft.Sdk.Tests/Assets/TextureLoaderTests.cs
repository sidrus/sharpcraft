using AwesomeAssertions;
using Bogus;
using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.Assets;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.Sdk.Tests.Assets;

public class TextureLoaderTests
{
    private readonly Faker _faker = new();

    private string CreateMissingPath() =>
        Path.Combine(Path.GetTempPath(), _faker.Random.Guid().ToString("N"), _faker.System.FileName("png"));

    private Dictionary<string, int> CreateMapping() =>
        new()
        {
            { _faker.Random.AlphaNumeric(8), _faker.Random.Int(0, 255) }
        };

    [Fact]
    public void LoadTexturesFromAtlas_WhenAlbedoIsMissing_ShouldThrowTextureNotFoundForTheAlbedoPath()
    {
        var albedoPath = CreateMissingPath();
        var material = new Material(albedoPath);

        var act = () => TextureLoader.LoadTexturesFromAtlas(material, CreateMapping(), new CapturingLogger());

        act.Should().Throw<TextureNotFoundException>().Which.FileName.Should().Be(albedoPath);
    }

    [Fact]
    public void LoadTexturesFromAtlas_WhenAlbedoIsMissing_ShouldLogOneWarning()
    {
        var material = new Material(CreateMissingPath());
        var logger = new CapturingLogger();
        var act = () => TextureLoader.LoadTexturesFromAtlas(material, CreateMapping(), logger);

        act.Should().Throw<TextureNotFoundException>();

        logger.Levels.Should().Equal(LogLevel.Warning);
    }

    [Fact]
    public void TextureData_ShouldAssignPropertiesCorrectly()
    {
        // Arrange
        var data = new byte[] { 1 };
        var normal = new byte[] { 2 };
        var ao = new byte[] { 3 };
        var metallic = new byte[] { 4 };
        var roughness = new byte[] { 5 };

        // Act
        var textureData = new TextureData(1, 1, data, normal, ao, null, metallic, roughness);

        // Assert
        textureData.Data.Should().BeSameAs(data);
        textureData.NormalData.Should().BeSameAs(normal);
        textureData.AoData.Should().BeSameAs(ao);
        textureData.SpecularData.Should().BeNull();
        textureData.MetallicData.Should().BeSameAs(metallic);
        textureData.RoughnessData.Should().BeSameAs(roughness);
    }
}
