using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

public class ManualExposureTests
{
    private readonly Faker _faker = new();

    [Theory]
    [InlineData(90.0f)]
    [InlineData(45.0f)]
    [InlineData(0.0f)]
    [InlineData(-30.0f)]
    public void Compute_WhenAppliedToPreExposedMiddleGrayGround_ShouldRenderOneOverNinePointSix(float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var preExposure = _faker.Random.Float(1e-5f, 50.0f);
        var preExposedLuminance = preExposure * Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(elevation),
            cosIncidence: 1.0f,
            albedo: Photometry.MiddleGrayReflectance);

        var displayed = preExposedLuminance * ManualExposure.Compute(elevation, preExposure, compensation: 1.0f);

        displayed.Should().BeApproximately(1.0f / 9.6f, 1e-4f);
    }

    [Fact]
    public void Compute_WhenCompensationDoubles_ShouldDoubleTheExposure()
    {
        var elevation = float.DegreesToRadians(_faker.Random.Float(-30.0f, 90.0f));
        var preExposure = _faker.Random.Float(1e-5f, 50.0f);
        var compensation = _faker.Random.Float(0.25f, 4.0f);
        var single = ManualExposure.Compute(elevation, preExposure, compensation);

        var doubled = ManualExposure.Compute(elevation, preExposure, compensation * 2.0f);

        doubled.Should().BeApproximately(single * 2.0f, single * 1e-5f);
    }
}
