using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class AtmosphereLutTests(GpuDeviceFixture fixture)
{
    private const float PlanetRadius = 6371000.0f;
    private const float AtmosphereHeight = 100000.0f;
    private const float RayleighScaleHeight = 8500.0f;
    private const float MieScaleHeight = 1200.0f;
    private const float MieAbsorptionRatio = 1.11f;
    private const float OzoneLayerThickness = 15000.0f;
    private const int DirectionCount = 8;

    private static readonly Vector3 _betaRayleigh = new(5.802e-6f, 13.558e-6f, 33.1e-6f);
    private static readonly Vector3 _betaAerosol = new(4.996e-5f);
    private static readonly Vector3 _betaOzone = new(0.650e-6f, 1.881e-6f, 0.085e-6f);
    private static readonly AtmosphereSettings _earth = new(1.0f, 1.0f, 1.0f, 0.8f);
    private static readonly AtmosphereSettings _vacuum = new(0.0f, 0.0f, 0.0f, 0.8f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TransmittanceLut_FromTheGroundTowardTheZenith_ShouldMatchTheClosedFormOpticalDepth(GpuBackend backend)
    {
        var opticalDepth = _betaRayleigh * RayleighScaleHeight * (1.0f - MathF.Exp(-AtmosphereHeight / RayleighScaleHeight))
            + _betaAerosol * MieAbsorptionRatio * MieScaleHeight * (1.0f - MathF.Exp(-AtmosphereHeight / MieScaleHeight))
            + _betaOzone * OzoneLayerThickness;
        var expected = new Vector3(MathF.Exp(-opticalDepth.X), MathF.Exp(-opticalDepth.Y), MathF.Exp(-opticalDepth.Z));

        var transmittance = Read(backend, _earth, [AtmosphereLutQuery.ReadTransmittance(PlanetRadius, 1.0f)])[0];

        transmittance.X.Should().BeApproximately(expected.X, expected.X * 0.01f);
        transmittance.Y.Should().BeApproximately(expected.Y, expected.Y * 0.01f);
        transmittance.Z.Should().BeApproximately(expected.Z, expected.Z * 0.01f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TransmittanceLut_TowardTheHorizon_ShouldBeLowerThanTowardTheZenithAndRedder(GpuBackend backend)
    {
        var values = Read(backend, _earth, [AtmosphereLutQuery.ReadTransmittance(PlanetRadius, 1.0f), AtmosphereLutQuery.ReadTransmittance(PlanetRadius, 0.0f)]);
        var zenith = values[0];
        var horizon = values[1];

        horizon.X.Should().BeLessThan(zenith.X);
        horizon.Y.Should().BeLessThan(zenith.Y);
        horizon.Z.Should().BeLessThan(zenith.Z);
        horizon.Z.Should().BeLessThan(horizon.X);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void TransmittanceLut_WithoutAnAtmosphere_ShouldBeOne(GpuBackend backend)
    {
        var queries = Enumerable.Range(0, DirectionCount)
            .Select(_ => AtmosphereLutQuery.ReadTransmittance(PlanetRadius + _faker.Random.Float(0.0f, AtmosphereHeight), _faker.Random.Float(0.0f, 1.0f)))
            .ToList();

        var values = Read(backend, _vacuum, queries);

        values.ShouldBeApproximately(Enumerable.Repeat(Vector4.One, queries.Count).ToList(), 1e-3f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_WithoutAnAtmosphere_ShouldBeBlack(GpuBackend backend)
    {
        var queries = Enumerable.Range(0, DirectionCount)
            .Select(_ => AtmosphereLutQuery.ReadSkyView(CreateDirection(_faker.Random.Float(-90.0f, 90.0f))))
            .ToList();

        var values = Read(backend, _vacuum, queries);

        values.ShouldBeApproximately(Enumerable.Repeat(Vector4.UnitW, queries.Count).ToList(), 1e-6f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SkyViewLut_AboveTheHorizon_ShouldMatchTheDirectIntegration(GpuBackend backend)
    {
        var directions = Enumerable.Range(0, DirectionCount)
            .Select(_ => CreateDirection(_faker.Random.Float(5.0f, 85.0f)))
            .ToList();
        var context = AtmosphereLutRig.CreateContext(_faker.Random.Float(5.0f, 80.0f), _earth);

        using var rig = new AtmosphereLutRig(fixture.GetDevice(backend));
        var values = rig.Read(context, [.. directions.Select(AtmosphereLutQuery.ReadSkyView), .. directions.Select(AtmosphereLutQuery.Integrate)]);

        var ratios = directions
            .Select((_, index) => values[index] / values[index + DirectionCount])
            .SelectMany(ratio => new[] { ratio.X, ratio.Y, ratio.Z })
            .ToList();
        ratios.Should().AllSatisfy(ratio => ratio.Should().BeApproximately(1.0f, 0.03f));
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private Vector3 CreateDirection(float elevationDegrees)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        var azimuth = float.DegreesToRadians(_faker.Random.Float(0.0f, 360.0f));
        return new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
    }

    private Vector4[] Read(GpuBackend backend, AtmosphereSettings atmosphere, IReadOnlyList<AtmosphereLutQuery> queries)
    {
        using var rig = new AtmosphereLutRig(fixture.GetDevice(backend));
        return rig.Read(AtmosphereLutRig.CreateContext(_faker.Random.Float(5.0f, 80.0f), atmosphere), queries);
    }
}
