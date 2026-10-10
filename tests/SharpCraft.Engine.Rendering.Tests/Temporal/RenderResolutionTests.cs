using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Tests.Temporal;

public class RenderResolutionTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Calculate_AtScaleOne_ShouldReturnTheOutputSize()
    {
        var output = CreateOutputSize();

        var resolution = RenderResolution.Calculate(output.Width, output.Height, 1f);

        resolution.Should().Be(output);
    }

    [Fact]
    public void Calculate_WithAScaleInRange_ShouldReturnTheRoundedProducts()
    {
        var output = CreateOutputSize();
        var scale = _faker.Random.Float(RenderResolution.MinScale, 1f);

        var resolution = RenderResolution.Calculate(output.Width, output.Height, scale);

        resolution.Should().Be(new Extent2D((int)MathF.Round(output.Width * scale), (int)MathF.Round(output.Height * scale)));
    }

    [Fact]
    public void Calculate_WithAScaleBelowTheMinimum_ShouldReturnTheHalfScaleResult()
    {
        var output = CreateOutputSize();
        var scale = _faker.Random.Float(0f, 0.49f);

        var resolution = RenderResolution.Calculate(output.Width, output.Height, scale);

        resolution.Should().Be(new Extent2D((int)MathF.Round(output.Width * 0.5f), (int)MathF.Round(output.Height * 0.5f)));
    }

    [Fact]
    public void Calculate_WithAScaleAboveOne_ShouldReturnTheOutputSize()
    {
        var output = CreateOutputSize();
        var scale = _faker.Random.Float(1.01f, 4f);

        var resolution = RenderResolution.Calculate(output.Width, output.Height, scale);

        resolution.Should().Be(output);
    }

    [Fact]
    public void Calculate_WithANaNScale_ShouldReturnTheOutputSize()
    {
        var output = CreateOutputSize();

        var resolution = RenderResolution.Calculate(output.Width, output.Height, float.NaN);

        resolution.Should().Be(output);
    }

    [Fact]
    public void Calculate_WithAOneByOneOutputAtHalfScale_ShouldReturnOneByOne()
    {
        var resolution = RenderResolution.Calculate(1, 1, 0.5f);

        resolution.Should().Be(new Extent2D(1, 1));
    }

    private Extent2D CreateOutputSize() => new(_faker.Random.Int(2, 7680), _faker.Random.Int(2, 4320));
}
