using Bogus;
using System.Globalization;
using Xunit.Abstractions;

namespace SharpCraft.TestSupport;

/// <summary>
/// Seeds one test's generated data and writes the seed to the test output, so setting BOGUS_SEED replays a failure.
/// </summary>
public sealed class TestSeed
{
    private const string SeedVariable = "BOGUS_SEED";

    private readonly int _seed;

    public TestSeed(ITestOutputHelper output)
    {
        _seed = Environment.GetEnvironmentVariable(SeedVariable) is { } supplied
            ? int.Parse(supplied, CultureInfo.InvariantCulture)
            : Random.Shared.Next();
        output.WriteLine($"{SeedVariable}={_seed}");
    }

    public Faker CreateFaker() => new("en") { Random = new Randomizer(_seed) };
}