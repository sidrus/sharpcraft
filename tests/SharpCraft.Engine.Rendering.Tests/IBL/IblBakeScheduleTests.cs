using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.IBL;

namespace SharpCraft.Engine.Rendering.Tests.IBL;

public class IblBakeScheduleTests
{
    private const float BelowThresholdDegrees = 0.6f;
    private const float AboveThresholdDegrees = 1.1f;

    private readonly Faker _faker = new();

    [Fact]
    public void FindBakeDirection_WhenCalledForTheFirstTime_ShouldReturnTheNormalizedSunDirection()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection() * _faker.Random.Float(0.5f, 4.0f);

        var direction = schedule.FindBakeDirection(toSun);

        direction.Should().Be(Vector3.Normalize(toSun));
    }

    [Fact]
    public void FindBakeDirection_WhenTheSunHasNotMoved_ShouldReturnNull()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.FindBakeDirection(toSun);

        var direction = schedule.FindBakeDirection(toSun * _faker.Random.Float(0.5f, 4.0f));

        direction.Should().BeNull();
    }

    [Fact]
    public void FindBakeDirection_WhenTheSunMovedLessThanOneDegree_ShouldReturnNull()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.FindBakeDirection(toSun);

        var direction = schedule.FindBakeDirection(Rotate(toSun, _faker.Random.Float(0.0f, BelowThresholdDegrees)));

        direction.Should().BeNull();
    }

    [Fact]
    public void FindBakeDirection_WhenTheSunMovedMoreThanOneDegree_ShouldReturnTheNewDirection()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.FindBakeDirection(toSun);
        var moved = Rotate(toSun, _faker.Random.Float(AboveThresholdDegrees, 180.0f));

        var direction = schedule.FindBakeDirection(moved);

        direction.Should().Be(Vector3.Normalize(moved));
    }

    [Fact]
    public void FindBakeDirection_WhenSmallMovesAddUpToMoreThanOneDegree_ShouldReturnTheNewDirection()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        var axis = CreatePerpendicular(toSun);
        schedule.FindBakeDirection(toSun);
        schedule.FindBakeDirection(Rotate(toSun, axis, BelowThresholdDegrees));
        var moved = Rotate(toSun, axis, 2.0f * BelowThresholdDegrees);

        var direction = schedule.FindBakeDirection(moved);

        direction.Should().Be(Vector3.Normalize(moved));
    }

    [Fact]
    public void FindBakeDirection_AfterABake_ShouldMeasureFromTheBakedDirection()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        var axis = CreatePerpendicular(toSun);
        schedule.FindBakeDirection(toSun);
        var baked = Rotate(toSun, axis, AboveThresholdDegrees);
        schedule.FindBakeDirection(baked);

        var direction = schedule.FindBakeDirection(Rotate(baked, axis, BelowThresholdDegrees));

        direction.Should().BeNull();
    }

    private Vector3 CreateDirection() =>
        Vector3.Normalize(new Vector3(_faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(0.1f, 1.0f), _faker.Random.Float(-1.0f, 1.0f)));

    private Vector3 Rotate(Vector3 direction, float degrees) => Rotate(direction, CreatePerpendicular(direction), degrees);

    private static Vector3 Rotate(Vector3 direction, Vector3 axis, float degrees) =>
        Vector3.Transform(direction, Quaternion.CreateFromAxisAngle(axis, float.DegreesToRadians(degrees)));

    private Vector3 CreatePerpendicular(Vector3 direction)
    {
        var other = Vector3.Normalize(new Vector3(_faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(-1.0f, 1.0f), _faker.Random.Float(0.1f, 1.0f)));
        var axis = Vector3.Cross(direction, other);
        return axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.Normalize(Vector3.Cross(direction, Vector3.UnitX));
    }
}
