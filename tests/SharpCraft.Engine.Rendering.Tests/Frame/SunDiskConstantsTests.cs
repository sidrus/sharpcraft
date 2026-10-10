using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Tests.Frame;

public class SunDiskConstantsTests
{
    private const float HorizonBand = 0.03f;
    private const float Precision = 1e-5f;

    private readonly Faker _faker = new();

    [Fact]
    public void Compute_WhenThereIsNoSun_ShouldReturnNull()
    {
        var constants = SunDiskConstants.Compute(null);

        constants.Should().BeNull();
    }

    [Fact]
    public void Compute_WhenTheSunHasNoIlluminance_ShouldReturnNull()
    {
        var sun = CreateSun(_faker.Random.Float(0.1f, 1.0f), _faker.Random.Float(-1000.0f, 0.0f));

        var constants = SunDiskConstants.Compute(sun);

        constants.Should().BeNull();
    }

    [Fact]
    public void Compute_WhenTheDiskIsBelowTheHorizonBand_ShouldReturnNull()
    {
        var sun = CreateSun(_faker.Random.Float(-1.0f, -HorizonBand - Precision), CreateRandomIlluminance());

        var constants = SunDiskConstants.Compute(sun);

        constants.Should().BeNull();
    }

    [Fact]
    public void Compute_WhenTheDiskCrossesTheHorizon_ShouldFadeWithItsElevation()
    {
        var elevation = _faker.Random.Float(-HorizonBand, 0.0f);
        var sun = CreateSun(elevation, CreateRandomIlluminance());
        var scale = _faker.Random.Float(0.5f, 4.0f);

        var constants = SunDiskConstants.Compute(sun with { Direction = sun.Direction * scale }).GetValueOrDefault();

        constants.ElevationFade.Should().BeApproximately((elevation + HorizonBand) / HorizonBand, Precision);
        constants.Elevation.Should().BeApproximately(elevation, Precision);
        constants.ToSun.Length().Should().BeApproximately(1.0f, Precision);
    }

    [Fact]
    public void Compute_WhenTheSunHasRisen_ShouldDrawTheDiskOpaque()
    {
        var sun = CreateSun(_faker.Random.Float(0.0f, 1.0f), CreateRandomIlluminance());

        var constants = SunDiskConstants.Compute(sun).GetValueOrDefault();

        constants.ElevationFade.Should().Be(1.0f);
    }

    [Fact]
    public void Compute_WhenTheDiskLuminanceFitsTheSceneCeiling_ShouldUseTheDiskLuminance()
    {
        var ceilingIlluminance = Photometry.HalfPrecisionSceneCeiling / Photometry.SunDiskLuminance(1.0f);
        var illuminance = _faker.Random.Float(0.01f, 0.99f) * ceilingIlluminance;
        var sun = CreateSun(_faker.Random.Float(0.1f, 1.0f), illuminance);

        var constants = SunDiskConstants.Compute(sun).GetValueOrDefault();

        constants.Luminance.Should().BeApproximately(Photometry.SunDiskLuminance(illuminance), Photometry.SunDiskLuminance(illuminance) * Precision);
    }

    [Fact]
    public void Compute_WhenTheDiskLuminanceExceedsTheSceneCeiling_ShouldClampItToTheCeiling()
    {
        var ceilingIlluminance = Photometry.HalfPrecisionSceneCeiling / Photometry.SunDiskLuminance(1.0f);
        var sun = CreateSun(_faker.Random.Float(0.1f, 1.0f), ceilingIlluminance * _faker.Random.Float(1.01f, 1000.0f));

        var constants = SunDiskConstants.Compute(sun).GetValueOrDefault();

        constants.Luminance.Should().Be(Photometry.HalfPrecisionSceneCeiling);
    }

    private DirectionalLightData CreateSun(float sineOfElevation, float illuminance)
    {
        var azimuth = _faker.Random.Float(0.0f, MathF.Tau);
        var horizontal = MathF.Sqrt(1.0f - (sineOfElevation * sineOfElevation));
        var toSun = new Vector3(horizontal * MathF.Cos(azimuth), sineOfElevation, horizontal * MathF.Sin(azimuth));
        var color = new Vector3(_faker.Random.Float(), _faker.Random.Float(), _faker.Random.Float());
        return new DirectionalLightData(-toSun, color, illuminance);
    }

    private float CreateRandomIlluminance() => _faker.Random.Float(1.0f, 100.0f);
}
