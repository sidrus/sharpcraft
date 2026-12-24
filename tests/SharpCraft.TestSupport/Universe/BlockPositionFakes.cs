using Bogus;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.TestSupport.Universe;

/// <summary>
/// Generates block positions inside the chunks that a world generated with a bound of 1 has loaded.
/// </summary>
public static class BlockPositionFakes
{
    private const int LowestHorizontal = -16;
    private const int HighestHorizontal = 31;
    private const int HighestVertical = 255;

    public static BlockPosition GenerateLoadedPosition(Faker faker) => new(
        faker.Random.Int(LowestHorizontal, HighestHorizontal),
        faker.Random.Int(0, HighestVertical),
        faker.Random.Int(LowestHorizontal, HighestHorizontal));
}