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

    [Fact]
    public void Validate_WhenArrayLayersIsBelowOne_ShouldThrowArgumentOutOfRangeException()
    {
        var desc = CreateDesc(_faker.PickRandom(_colorFormats), TextureUsage.ShaderResource) with { ArrayLayers = _faker.Random.Int(-8, 0) };

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("desc");
    }

    [Fact]
    public void Validate_WhenACubeDoesNotHaveSixLayers_ShouldThrowArgumentException()
    {
        var size = _faker.Random.Int(1, 64);
        var layers = _faker.Random.Bool() ? _faker.Random.Int(1, 5) : _faker.Random.Int(7, 12);
        var desc = new TextureDesc(size, size, 1, _faker.PickRandom(_colorFormats), TextureUsage.ShaderResource, TextureDimension.Cube, layers);

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("desc");
    }

    [Fact]
    public void Validate_WhenACubeIsNotSquare_ShouldThrowArgumentException()
    {
        var width = _faker.Random.Int(1, 64);
        var height = width + _faker.Random.Int(1, 64);
        var desc = new TextureDesc(width, height, 1, _faker.PickRandom(_colorFormats), TextureUsage.ShaderResource, TextureDimension.Cube, 6);

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("desc");
    }

    [Fact]
    public void Validate_WhenARenderTargetHasSeveralLayers_ShouldThrowArgumentException()
    {
        var desc = CreateDesc(_faker.PickRandom(_colorFormats), TextureUsage.RenderTarget) with { ArrayLayers = _faker.Random.Int(2, 8) };

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("desc");
    }

    [Fact]
    public void Validate_WhenASquareCubeHasSixLayers_ShouldNotThrow()
    {
        var size = _faker.Random.Int(1, 64);
        var desc = new TextureDesc(size, size, _faker.Random.Int(1, 4), _faker.PickRandom(_colorFormats), TextureUsage.ShaderResource | TextureUsage.UnorderedAccess, TextureDimension.Cube, 6);

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().NotThrow();
    }

    [Fact]
    public void Validate_WhenADepthArrayHasSeveralLayers_ShouldNotThrow()
    {
        var desc = CreateDesc(Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource) with { ArrayLayers = _faker.Random.Int(2, 8) };

        var validate = () => TextureDescValidator.Validate(desc);

        validate.Should().NotThrow();
    }

    private TextureDesc CreateDesc(Format format, TextureUsage usage) =>
        new(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), 1, format, usage);
}
