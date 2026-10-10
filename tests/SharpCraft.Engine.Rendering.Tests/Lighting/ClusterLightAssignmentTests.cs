using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class ClusterLightAssignmentTests
{
    private readonly Faker _faker = new();

    [Fact]
    public void Assign_WhenSpheresTouchOrMissTheBox_ShouldKeepOnlyTheTouchingOnes()
    {
        var bounds = CreateBounds();
        var radius = _faker.Random.Float(0.5f, 5f);
        var corner = (radius * 1.1f) / MathF.Sqrt(3f);
        ViewSpaceSphere[] lights =
        [
            new(Vector3.Lerp(bounds.Min, bounds.Max, _faker.Random.Float()), radius),
            new(bounds.Max + new Vector3(radius * 0.9f, 0f, 0f), radius),
            new(bounds.Min - new Vector3(0f, radius * 1.1f, 0f), radius),
            new(bounds.Max + new Vector3(corner), radius),
            new(bounds.Min - new Vector3(0f, 0f, radius * 0.5f), radius)
        ];

        var assigned = ClusterLightAssignment.Assign(bounds, lights);

        assigned.Should().Equal(0, 1, 4);
    }

    [Fact]
    public void Assign_WhenMoreLightsThanTheCapTouch_ShouldKeepTheLowestIndices()
    {
        var bounds = CreateBounds();
        var outside = _faker.Random.Shuffle(Enumerable.Range(0, 130)).Take(10).ToHashSet();
        var lights = Enumerable.Range(0, 130)
            .Select(index => outside.Contains(index)
                ? new ViewSpaceSphere(bounds.Max + new Vector3(10f), 1f)
                : new ViewSpaceSphere(Vector3.Lerp(bounds.Min, bounds.Max, _faker.Random.Float()), 1f))
            .ToList();
        var expected = Enumerable.Range(0, 130)
            .Where(index => !outside.Contains(index))
            .Take(ClusterGrid.MaxLightsPerCluster);

        var assigned = ClusterLightAssignment.Assign(bounds, lights);

        assigned.Should().Equal(expected);
    }

    private ClusterBounds CreateBounds()
    {
        var min = new Vector3(_faker.Random.Float(-50f, 50f), _faker.Random.Float(-50f, 50f), _faker.Random.Float(-400f, -1f));
        return new ClusterBounds(min, min + new Vector3(_faker.Random.Float(0.1f, 5f), _faker.Random.Float(0.1f, 5f), _faker.Random.Float(0.1f, 5f)));
    }
}
