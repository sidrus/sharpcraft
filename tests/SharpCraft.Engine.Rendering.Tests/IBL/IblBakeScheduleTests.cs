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
    public void ShouldBake_WhenCalledForTheFirstTime_ShouldReturnTrue()
    {
        var schedule = new IblBakeSchedule();

        var bake = schedule.ShouldBake(CreateDirection());

        bake.Should().BeTrue();
    }

    [Fact]
    public void ShouldBake_WhenTheSunHasNotMoved_ShouldReturnFalse()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.ShouldBake(toSun);

        var bake = schedule.ShouldBake(toSun * _faker.Random.Float(0.5f, 4.0f));

        bake.Should().BeFalse();
    }

    [Fact]
    public void ShouldBake_WhenTheSunMovedLessThanOneDegree_ShouldReturnFalse()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.ShouldBake(toSun);

        var bake = schedule.ShouldBake(Rotate(toSun, _faker.Random.Float(0.0f, BelowThresholdDegrees)));

        bake.Should().BeFalse();
    }

    [Fact]
    public void ShouldBake_WhenTheSunMovedMoreThanOneDegree_ShouldReturnTrue()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        schedule.ShouldBake(toSun);

        var bake = schedule.ShouldBake(Rotate(toSun, _faker.Random.Float(AboveThresholdDegrees, 180.0f)));

        bake.Should().BeTrue();
    }

    [Fact]
    public void ShouldBake_WhenSmallMovesAddUpToMoreThanOneDegree_ShouldReturnTrue()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        var axis = CreatePerpendicular(toSun);
        schedule.ShouldBake(toSun);
        schedule.ShouldBake(Rotate(toSun, axis, BelowThresholdDegrees));

        var bake = schedule.ShouldBake(Rotate(toSun, axis, 2.0f * BelowThresholdDegrees));

        bake.Should().BeTrue();
    }

    [Fact]
    public void ShouldBake_AfterABake_ShouldMeasureFromTheBakedDirection()
    {
        var schedule = new IblBakeSchedule();
        var toSun = CreateDirection();
        var axis = CreatePerpendicular(toSun);
        schedule.ShouldBake(toSun);
        var baked = Rotate(toSun, axis, AboveThresholdDegrees);
        schedule.ShouldBake(baked);

        var bake = schedule.ShouldBake(Rotate(baked, axis, BelowThresholdDegrees));

        bake.Should().BeFalse();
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
