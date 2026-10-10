using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class TextureViewDescValidatorTests
{
    private const int CubeFaces = TextureDescValidator.CubeFaces;

    private readonly Faker _faker = new();

    [Fact]
    public void ValidateShaderResource_WhenTheMipRangeRunsPastTheTexture_ShouldThrowArgumentOutOfRangeException()
    {
        var texture = CreateArray(_faker.Random.Int(1, 4));
        var firstMip = _faker.Random.Int(0, texture.MipLevels - 1);
        var view = new TextureViewDesc(texture.Format, firstMip, texture.MipLevels - firstMip + _faker.Random.Int(1, 3));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenTheMipCountIsBelowOne_ShouldThrowArgumentOutOfRangeException()
    {
        var texture = CreateArray(_faker.Random.Int(1, 4));
        var view = new TextureViewDesc(texture.Format, 0, _faker.Random.Int(-2, 0));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenTheLayerRangeRunsPastTheTexture_ShouldThrowArgumentOutOfRangeException()
    {
        var texture = CreateArray(_faker.Random.Int(2, 8));
        var firstLayer = _faker.Random.Int(0, texture.ArrayLayers - 1);
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Texture2DArray, firstLayer, texture.ArrayLayers - firstLayer + _faker.Random.Int(1, 3));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenTheFirstLayerIsNegative_ShouldThrowArgumentOutOfRangeException()
    {
        var texture = CreateArray(_faker.Random.Int(2, 8));
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Texture2D, _faker.Random.Int(-4, -1));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenATexture2DViewSpansSeveralLayers_ShouldThrowArgumentException()
    {
        var texture = CreateArray(_faker.Random.Int(2, 8));
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Texture2D, 0, _faker.Random.Int(2, texture.ArrayLayers));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenACubeViewTargetsAnArray_ShouldThrowArgumentException()
    {
        var texture = CreateArray(CubeFaces);
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Cube, 0, CubeFaces);

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenACubeViewCoversFewerThanSixLayers_ShouldThrowArgumentException()
    {
        var texture = CreateCube();
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Cube, 0, _faker.Random.Int(1, CubeFaces - 1));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenACubeViewStartsPastLayerZero_ShouldThrowArgumentException()
    {
        var texture = CreateCube();
        var firstLayer = _faker.Random.Int(1, CubeFaces - 1);
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Cube, firstLayer, CubeFaces - firstLayer);

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenATexture2DViewSelectsOneLayerOfAnArray_ShouldThrowArgumentException()
    {
        var texture = CreateArray(_faker.Random.Int(2, 8));
        var view = new TextureViewDesc(texture.Format, 0, texture.MipLevels, TextureViewDimension.Texture2D, _faker.Random.Int(0, texture.ArrayLayers - 1));

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateUnorderedAccess_WhenATexture2DViewSelectsOneLayerOfACube_ShouldThrowArgumentException()
    {
        var texture = CreateCube();
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Texture2D, _faker.Random.Int(0, CubeFaces - 1));

        var validate = () => TextureViewDescValidator.ValidateUnorderedAccess(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateShaderResource_WhenATexture2DViewCoversASingleLayerTexture_ShouldNotThrow()
    {
        var texture = CreateArray(1);
        var firstMip = _faker.Random.Int(0, texture.MipLevels - 1);
        var view = new TextureViewDesc(texture.Format, firstMip, texture.MipLevels - firstMip);

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().NotThrow();
    }

    [Fact]
    public void ValidateShaderResource_WhenACubeViewCoversTheWholeCube_ShouldNotThrow()
    {
        var texture = CreateCube();
        var firstMip = _faker.Random.Int(0, texture.MipLevels - 1);
        var view = new TextureViewDesc(texture.Format, firstMip, texture.MipLevels - firstMip, TextureViewDimension.Cube, 0, CubeFaces);

        var validate = () => TextureViewDescValidator.ValidateShaderResource(texture, view);

        validate.Should().NotThrow();
    }

    [Fact]
    public void ValidateUnorderedAccess_WhenTheViewIsACube_ShouldThrowArgumentException()
    {
        var texture = CreateCube();
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Cube, 0, CubeFaces);

        var validate = () => TextureViewDescValidator.ValidateUnorderedAccess(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateUnorderedAccess_WhenTheViewSpansSeveralMips_ShouldThrowArgumentException()
    {
        var texture = CreateArray(_faker.Random.Int(1, 4)) with { MipLevels = _faker.Random.Int(2, 6) };
        var view = new TextureViewDesc(texture.Format, 0, _faker.Random.Int(2, texture.MipLevels), TextureViewDimension.Texture2DArray, 0, texture.ArrayLayers);

        var validate = () => TextureViewDescValidator.ValidateUnorderedAccess(texture, view);

        validate.Should().ThrowExactly<ArgumentException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateUnorderedAccess_WhenTheLayerRangeRunsPastTheTexture_ShouldThrowArgumentOutOfRangeException()
    {
        var texture = CreateArray(_faker.Random.Int(2, 8));
        var view = new TextureViewDesc(texture.Format, 0, 1, TextureViewDimension.Texture2DArray, 0, texture.ArrayLayers + _faker.Random.Int(1, 3));

        var validate = () => TextureViewDescValidator.ValidateUnorderedAccess(texture, view);

        validate.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("view");
    }

    [Fact]
    public void ValidateUnorderedAccess_WhenAnArrayViewCoversOneMipOfACube_ShouldNotThrow()
    {
        var texture = CreateCube();
        var view = new TextureViewDesc(texture.Format, _faker.Random.Int(0, texture.MipLevels - 1), 1, TextureViewDimension.Texture2DArray, 0, CubeFaces);

        var validate = () => TextureViewDescValidator.ValidateUnorderedAccess(texture, view);

        validate.Should().NotThrow();
    }

    private TextureDesc CreateArray(int layers) =>
        new(_faker.Random.Int(1, 64), _faker.Random.Int(1, 64), _faker.Random.Int(1, 6), Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.UnorderedAccess, TextureDimension.Texture2D, layers);

    private TextureDesc CreateCube()
    {
        var size = _faker.Random.Int(1, 64);
        return new TextureDesc(size, size, _faker.Random.Int(1, 6), Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.UnorderedAccess, TextureDimension.Cube, CubeFaces);
    }
}
