using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class TextureDescValidatorTests
{
    private static readonly Format[] _colorFormats = [Format.Rgba8Unorm, Format.Rgba8UnormSrgb, Format.Bgra8Unorm, Format.Rgba16Float, Format.Rgba32Float];

    private readonly Faker _faker = new();

    [Fact]
    public void Validate_WhenADepthStencilTextureIsNotD32Float_ShouldThrowArgumentException()
    {
        var desc = CreateDesc(_faker.PickRandom(_colorFormats), TextureUsage.DepthStencil | _faker.PickRandom(TextureUsage.None, TextureUsage.ShaderResource, TextureUsage.CopySource));

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().Throw<ArgumentException>().WithParameterName("desc");
    }

    [Fact]
    public void Validate_WhenADepthStencilTextureIsD32Float_ShouldNotThrow()
    {
        var desc = CreateDesc(Format.D32Float, TextureUsage.DepthStencil | _faker.PickRandom(TextureUsage.None, TextureUsage.ShaderResource, TextureUsage.CopySource));

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().NotThrow();
    }

    [Fact]
    public void Validate_WhenAColorTextureHasNoDepthStencilUsage_ShouldNotThrow()
    {
        var desc = CreateDesc(_faker.PickRandom(_colorFormats), _faker.PickRandom(TextureUsage.RenderTarget, TextureUsage.ShaderResource, TextureUsage.UnorderedAccess));

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().NotThrow();
    }

    private TextureDesc CreateDesc(Format format, TextureUsage usage) =>
        new(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, format, usage);
}
