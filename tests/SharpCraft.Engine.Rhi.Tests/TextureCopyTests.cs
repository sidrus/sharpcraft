using AwesomeAssertions;
using Bogus;

namespace SharpCraft.Engine.Rhi.Tests;

public class TextureCopyTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void RowPitch_WhenRowBytesAreNotAligned_ShouldRoundUpToTheNextMultipleOf256()
    {
        var alignedWidth = _faker.Random.Int(0, 64) * 64;
        var width = alignedWidth + _faker.Random.Int(1, 63);

        var pitch = TextureCopy.RowPitch(Format.Rgba8Unorm, width);

        pitch.Should().Be((alignedWidth + 64) * 4);
    }

    [Fact]
    public void RowPitch_WhenRowBytesAreAligned_ShouldKeepTheRowBytes()
    {
        var width = _faker.Random.Int(1, 64) * 16;

        var pitch = TextureCopy.RowPitch(Format.Rgba32Float, width);

        pitch.Should().Be(width * 16);
    }

    [Fact]
    public void RowPitch_WhenTheFormatIsR16Float_ShouldCountTwoBytesPerTexel()
    {
        var width = _faker.Random.Int(1, 64) * 128;

        var pitch = TextureCopy.RowPitch(Format.R16Float, width);

        pitch.Should().Be(width * 2);
    }
}
