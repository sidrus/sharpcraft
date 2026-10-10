using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Textures;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class BlockMipChainTests
{
    private readonly Faker _faker = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(16, 5)]
    [InlineData(1024, 11)]
    public void CalculateMipCount_WhenSizeIsAPowerOfTwo_ShouldCountMipsDownToOneTexel(int size, int expected)
    {
        var count = BlockMipChain.CalculateMipCount(size);

        count.Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    [InlineData(12)]
    public void CalculateMipCount_WhenSizeIsNotAPowerOfTwo_ShouldThrow(int size)
    {
        var calculate = () => BlockMipChain.CalculateMipCount(size);

        calculate.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BuildAlbedo_WhenEachLayerIsUniform_ShouldKeepEveryMipOfEachLayerAtItsColor()
    {
        var size = GenerateSize();
        var colors = new[] { _faker.Random.Bytes(4), _faker.Random.Bytes(4) };

        var albedo = BlockMipChain.BuildAlbedo(size, FillLayers(size, colors));

        albedo.Mips.Should().BeEquivalentTo(ExpectUniformMips(size, colors), options => options.WithStrictOrdering());
    }

    [Fact]
    public void BuildAlbedo_WhenTheFootprintIsHalfBlackHalfWhite_ShouldAverageInLinearSpace()
    {
        var alpha = _faker.Random.Byte();
        byte[] layer =
        [
            0, 0, 0, alpha, 255, 255, 255, alpha,
            255, 255, 255, alpha, 0, 0, 0, alpha
        ];

        var albedo = BlockMipChain.BuildAlbedo(2, [layer]);

        albedo.Mips[1].Should().Equal(188, 188, 188, alpha);
    }

    [Fact]
    public void BuildAlbedo_WhenAlphaVaries_ShouldAverageAlphaLinearly()
    {
        var alphas = _faker.Random.Bytes(4);
        var layer = alphas
            .SelectMany(alpha => new byte[] { 0, 0, 0, alpha })
            .ToArray();

        var albedo = BlockMipChain.BuildAlbedo(2, [layer]);

        albedo.Mips[1][3].Should().Be((byte)Math.Round(alphas.Average(alpha => alpha), MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void BuildAlbedo_WhenALayerHasTheWrongLength_ShouldThrow()
    {
        var size = GenerateSize();
        var layers = new[] { _faker.Random.Bytes(size * size * 4), _faker.Random.Bytes((size * size * 4) + 4) };

        var build = () => BlockMipChain.BuildAlbedo(size, layers);

        build.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BuildMaterial_WhenEachLayerIsUniform_ShouldKeepEveryMipOfEachLayerAtItsValue()
    {
        var size = GenerateSize();
        var normals = new[] { GenerateNormalTexel(), GenerateNormalTexel() };
        var speculars = new[] { GenerateSpecularTexel(), GenerateSpecularTexel() };

        var (normal, specular) = BlockMipChain.BuildMaterial(size, FillLayers(size, normals), FillLayers(size, speculars));

        normal.Mips.Should().BeEquivalentTo(ExpectUniformMips(size, normals), options => options.WithStrictOrdering());
        specular.Mips.Should().BeEquivalentTo(ExpectUniformMips(size, speculars), options => options.WithStrictOrdering());
    }

    [Fact]
    public void BuildMaterial_WhenNormalsAreFlat_ShouldConvertTheAverageAlphaSquaredBackUnchanged()
    {
        var smoothness = _faker.Random.Bytes(4);
        var specular = smoothness
            .SelectMany(value => new byte[] { value, 0, 0, 255 })
            .ToArray();
        var normal = FillLayers(2, [[128, 128, 255, 255]]);
        var expected = ConvertToSmoothness(smoothness.Average(value => CalculateAlphaSquared(value)));

        var (_, result) = BlockMipChain.BuildMaterial(2, normal, [specular]);

        result.Mips[1][0].Should().Be(expected);
    }

    [Fact]
    public void BuildMaterial_WhenNormalsTilt_ShouldLowerSmoothnessByTheToksvigVariance()
    {
        var tilt = _faker.Random.Int(20, 50);
        var smoothness = _faker.Random.Byte(100, 255);
        byte[][] tilted = [[(byte)(128 + tilt), 128], [(byte)(128 - tilt), 128], [128, (byte)(128 + tilt)], [128, (byte)(128 - tilt)]];
        var normal = tilted
            .SelectMany(texel => new byte[] { texel[0], texel[1], 255, 255 })
            .ToArray();
        var specular = FillLayers(2, [[smoothness, 0, 0, 255]]);
        var averageLength = CalculateAverageNormalLength(tilted);
        var variance = (1.0f - averageLength) / averageLength;
        var expected = ConvertToSmoothness(Math.Min(CalculateAlphaSquared(smoothness) + variance, 1.0f));

        var (_, result) = BlockMipChain.BuildMaterial(2, [normal], specular);

        result.Mips[1][0].Should().Be(expected);
    }

    [Fact]
    public void BuildMaterial_WhenEveryF0IsBelowTheMetalRange_ShouldAverageIt()
    {
        var f0 = _faker.Random.Bytes(4)
            .Select(value => (byte)(value % 230))
            .ToArray();

        var result = BuildSpecularMip(f0, 1);

        result.Should().Be((byte)Math.Round(f0.Average(value => value), MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void BuildMaterial_WhenTheFootprintHoldsAMetalCode_ShouldKeepTheMostFrequentValue()
    {
        var result = BuildSpecularMip([230, 230, 230, 10], 1);

        result.Should().Be(230);
    }

    [Fact]
    public void BuildMaterial_WhenMostFrequentF0ValuesTie_ShouldKeepTheLowerValue()
    {
        var result = BuildSpecularMip([240, 231, 240, 231], 1);

        result.Should().Be(231);
    }

    [Fact]
    public void BuildMaterial_WhenSomeTexelsHaveNoEmission_ShouldCountThemAsZero()
    {
        var result = BuildSpecularMip([255, 255, 255, 127], 3);

        result.Should().Be(32);
    }

    [Fact]
    public void BuildMaterial_WhenNoTexelEmits_ShouldWriteNoEmission()
    {
        var result = BuildSpecularMip([255, 255, 255, 255], 3);

        result.Should().Be(255);
    }

    [Fact]
    public void BuildMaterial_WhenLayerCountsDiffer_ShouldThrow()
    {
        var size = GenerateSize();
        var normals = FillLayers(size, [GenerateNormalTexel(), GenerateNormalTexel()]);
        var speculars = FillLayers(size, [GenerateSpecularTexel()]);

        var build = () => BlockMipChain.BuildMaterial(size, normals, speculars);

        build.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BuildMaterial_WhenALayerHasTheWrongLength_ShouldThrow()
    {
        var size = GenerateSize();
        var normals = FillLayers(size, [GenerateNormalTexel()]);
        var speculars = new[] { _faker.Random.Bytes((size * size * 4) - 4) };

        var build = () => BlockMipChain.BuildMaterial(size, normals, speculars);

        build.Should().Throw<ArgumentException>();
    }

    private static byte BuildSpecularMip(byte[] channelValues, int channel)
    {
        var specular = channelValues
            .SelectMany(value =>
            {
                byte[] texel = [255, 0, 0, 255];
                texel[channel] = value;
                return texel;
            })
            .ToArray();
        var normal = FillLayers(2, [[128, 128, 255, 255]]);

        var (_, result) = BlockMipChain.BuildMaterial(2, normal, [specular]);

        return result.Mips[1][channel];
    }

    private static float CalculateAlphaSquared(byte smoothness)
    {
        var roughness = 1.0f - (smoothness / 255.0f);
        var alpha = roughness * roughness;
        return alpha * alpha;
    }

    private static byte ConvertToSmoothness(float alphaSquared)
    {
        var roughness = MathF.Sqrt(MathF.Sqrt(alphaSquared));
        return (byte)MathF.Round((1.0f - roughness) * 255.0f, MidpointRounding.AwayFromZero);
    }

    private static float CalculateAverageNormalLength(byte[][] texels)
    {
        var sum = (X: 0.0f, Y: 0.0f, Z: 0.0f);
        foreach (var texel in texels)
        {
            var x = (texel[0] / 255.0f * 2.0f) - 1.0f;
            var y = (texel[1] / 255.0f * 2.0f) - 1.0f;
            var z = MathF.Sqrt(1.0f - (x * x) - (y * y));
            sum = (sum.X + x, sum.Y + y, sum.Z + z);
        }

        var average = (X: sum.X / texels.Length, Y: sum.Y / texels.Length, Z: sum.Z / texels.Length);
        return MathF.Sqrt((average.X * average.X) + (average.Y * average.Y) + (average.Z * average.Z));
    }

    private static List<byte[]> FillLayers(int size, IEnumerable<byte[]> texels) =>
        texels
            .Select(texel => Enumerable.Repeat(texel, size * size).SelectMany(channels => channels).ToArray())
            .ToList();

    private static List<byte[]> ExpectUniformMips(int size, byte[][] texels) =>
        Enumerable.Range(0, BitOperations.Log2((uint)size) + 1)
            .Select(mip => FillLayers(size >> mip, texels).SelectMany(layer => layer).ToArray())
            .ToList();

    private int GenerateSize() => 1 << _faker.Random.Int(0, 4);

    private byte[] GenerateNormalTexel() =>
        [_faker.Random.Byte(64, 191), _faker.Random.Byte(64, 191), _faker.Random.Byte(), _faker.Random.Byte()];

    private byte[] GenerateSpecularTexel() =>
        [_faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte(), _faker.Random.Byte(1, 255)];
}
