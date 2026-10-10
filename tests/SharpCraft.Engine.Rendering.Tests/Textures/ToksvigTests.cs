using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Textures;

namespace SharpCraft.Engine.Rendering.Tests.Textures;

public class ToksvigTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void AdjustAlphaSquared_WhenTheAverageNormalHasUnitLength_ShouldReturnTheInput()
    {
        var alphaSquared = _faker.Random.Float();

        var adjusted = Toksvig.AdjustAlphaSquared(alphaSquared, 1.0f);

        adjusted.Should().Be(alphaSquared);
    }
}
