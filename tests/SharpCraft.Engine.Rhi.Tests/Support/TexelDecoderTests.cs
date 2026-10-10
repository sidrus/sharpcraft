using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Support;

public class TexelDecoderTests
{
    private readonly Faker _faker = new();

    [Theory]
    [InlineData(Format.Rgba8Unorm)]
    [InlineData(Format.Rgba8UnormSrgb)]
    public void Decode_WhenTheFormatIsRgba8_ShouldNormalizeEachByteInChannelOrder(Format format)
    {
        var texel = _faker.Random.Bytes(4);

        var decoded = TexelDecoder.Decode(texel, format);

        decoded.Should().Be(new Vector4(texel[0], texel[1], texel[2], texel[3]) / 255f);
    }

    [Fact]
    public void Decode_WhenTheFormatIsBgra8_ShouldReturnRedGreenBlueAlphaOrder()
    {
        var texel = _faker.Random.Bytes(4);

        var decoded = TexelDecoder.Decode(texel, Format.Bgra8Unorm);

        decoded.Should().Be(new Vector4(texel[2], texel[1], texel[0], texel[3]) / 255f);
    }

    [Fact]
    public void Decode_WhenTheFormatIsRgba16Float_ShouldReturnTheHalfValues()
    {
        var channels = Enumerable.Range(0, 4)
            .Select(_ => (Half)_faker.Random.Float(-100f, 100f))
            .ToArray();

        var decoded = TexelDecoder.Decode(MemoryMarshal.AsBytes(channels.AsSpan()), Format.Rgba16Float);

        decoded.Should().Be(new Vector4((float)channels[0], (float)channels[1], (float)channels[2], (float)channels[3]));
    }

    [Fact]
    public void Decode_WhenTheFormatIsR16Float_ShouldReturnTheHalfValueInRedWithOpaqueAlpha()
    {
        var value = (Half)_faker.Random.Float(-100f, 100f);

        var decoded = TexelDecoder.Decode(BitConverter.GetBytes(value), Format.R16Float);

        decoded.Should().Be(new Vector4((float)value, 0f, 0f, 1f));
    }

    [Fact]
    public void Decode_WhenTheFormatIsRg16Float_ShouldReturnTheHalfValuesInRedAndGreenWithOpaqueAlpha()
    {
        var channels = Enumerable.Range(0, 2)
            .Select(_ => (Half)_faker.Random.Float(-100f, 100f))
            .ToArray();

        var decoded = TexelDecoder.Decode(MemoryMarshal.AsBytes(channels.AsSpan()), Format.Rg16Float);

        decoded.Should().Be(new Vector4((float)channels[0], (float)channels[1], 0f, 1f));
    }

    [Fact]
    public void Decode_WhenTheFormatIsR32Float_ShouldReturnTheFloatValueInRedWithOpaqueAlpha()
    {
        var value = _faker.Random.Float(-1000f, 1000f);

        var decoded = TexelDecoder.Decode(BitConverter.GetBytes(value), Format.R32Float);

        decoded.Should().Be(new Vector4(value, 0f, 0f, 1f));
    }

    [Fact]
    public void Decode_WhenTheFormatIsRgba32Float_ShouldReturnTheFloatValues()
    {
        var channels = Enumerable.Range(0, 4)
            .Select(_ => _faker.Random.Float(-1000f, 1000f))
            .ToArray();

        var decoded = TexelDecoder.Decode(MemoryMarshal.AsBytes(channels.AsSpan()), Format.Rgba32Float);

        decoded.Should().Be(new Vector4(channels[0], channels[1], channels[2], channels[3]));
    }

    [Fact]
    public void Decode_WhenTheFormatIsD32Float_ShouldReturnTheDepthInRedWithOpaqueAlpha()
    {
        var depth = _faker.Random.Float();

        var decoded = TexelDecoder.Decode(BitConverter.GetBytes(depth), Format.D32Float);

        decoded.Should().Be(new Vector4(depth, 0f, 0f, 1f));
    }

    [Fact]
    public void Decode_WhenTheFormatHasNoTexelLayout_ShouldThrowArgumentOutOfRangeException()
    {
        var decode = () => TexelDecoder.Decode(_faker.Random.Bytes(16), Format.Unknown);

        decode.Should().Throw<ArgumentOutOfRangeException>();
    }
}
