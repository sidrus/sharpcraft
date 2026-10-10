using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class AutoExposureConvergenceTests(GpuDeviceFixture fixture)
{
    private const float MiddleGray = 0.1041667f;
    private const float BinTolerance = 0.06f;
    private const float Converged = 1.0f;

    private readonly Faker _faker = new();

    public static TheoryData<GpuBackend, float> Illuminances { get; } = BackendTheoryData.CrossWith([100.0f, 1000.0f, 10000.0f, 100000.0f]);

    public static TheoryData<GpuBackend, float> PreExposureErrors { get; } = BackendTheoryData.CrossWith([8.0f, 0.125f]);

    [Theory]
    [MemberData(nameof(Illuminances))]
    public void Adapt_WhenSceneIsUniformlyLit_ShouldDisplayMiddleGrayAtEveryLightLevel(GpuBackend backend, float illuminanceLux)
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var frame = luminance * preExposure;

        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(new ExposureScene(frame, frame, preExposure), Converged);

        (frame * reading.StoredGain).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(PreExposureErrors))]
    public void Adapt_WhenPreExposureDoesNotMatchTheScene_ShouldStillDisplayMiddleGray(GpuBackend backend, float preExposureError)
    {
        var luminance = Photometry.LambertianLuminance(50000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * preExposureError;
        var frame = luminance * preExposure;

        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(new ExposureScene(frame, frame, preExposure), Converged);

        (frame * reading.StoredGain).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenTheFrameMixesBrightAndDarkRegions_ShouldExposeForTheSceneAverage(GpuBackend backend)
    {
        var luminance = Photometry.LambertianLuminance(50000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var frame = luminance * preExposure;

        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(new ExposureScene(frame / 8.0f, frame * 8.0f, preExposure), Converged);

        (frame * reading.StoredGain).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenSceneIsBrighterThanTheExposureCeiling_ShouldClampAtMaximumEv100(GpuBackend backend)
    {
        var preExposure = 1e-5f;

        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(new ExposureScene(1e4f, 1e4f, preExposure), Converged);

        reading.StoredGain.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MaxEv100) / preExposure, 1e-6f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenSceneIsDarkerThanTheExposureFloor_ShouldClampAtMinimumEv100(GpuBackend backend)
    {
        var preExposure = 100.0f;

        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(new ExposureScene(0.1f, 0.1f, preExposure), Converged);

        reading.StoredGain.Should().BeApproximately(PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100) / preExposure, 1e-3f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenTheTimeCoefficientIsHalf_ShouldLandHalfwayFromTheSeedGainInLog2(GpuBackend backend)
    {
        var meter = new ExposureMeter(fixture.GetDevice(backend));
        var scene = CreateUniformScene();
        var target = meter.Adapt(scene, Converged).StoredGain;

        var reading = meter.Adapt(scene, 0.5f);

        MathF.Log2(reading.StoredGain).Should().BeApproximately(0.5f * MathF.Log2(target), 1e-3f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void LoadExposure_AfterAdaptation_ShouldReadTheStoredGain(GpuBackend backend)
    {
        var reading = new ExposureMeter(fixture.GetDevice(backend)).Adapt(CreateUniformScene(), Converged);

        reading.LoadedGain.Should().Be(reading.StoredGain);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private ExposureScene CreateUniformScene()
    {
        var luminance = Photometry.LambertianLuminance(_faker.Random.Float(1.0f, 100000.0f), cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposureErrorStops = _faker.Random.Float(1.0f, 3.0f) * _faker.PickRandom(-1.0f, 1.0f);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * MathF.Pow(2.0f, preExposureErrorStops);
        return new ExposureScene(luminance * preExposure, luminance * preExposure, preExposure);
    }
}
