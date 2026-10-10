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
    private const float BinAlignedPreExposureRatio = 64.0f;
    private const float OutlierRatio = 64.0f;
    private const int OutlierRows = 6;

    private readonly Faker _faker = new();

    public static TheoryData<GpuBackend, float> Illuminances { get; } = BackendTheoryData.CrossWith([100.0f, 1000.0f, 10000.0f, 100000.0f]);

    public static TheoryData<GpuBackend, float> PreExposureErrors { get; } = BackendTheoryData.CrossWith([8.0f, 0.125f]);

    [Theory]
    [MemberData(nameof(Illuminances))]
    public void Adapt_WhenSceneIsUniformlyLit_ShouldDisplayMiddleGrayAtEveryLightLevel(GpuBackend backend, float illuminanceLux)
    {
        var luminance = Photometry.LambertianLuminance(illuminanceLux, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var scene = CreateUniformScene(luminance * preExposure, preExposure);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, Converged);

        Display(scene.BottomLuminance, scene, reading).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(PreExposureErrors))]
    public void Adapt_WhenPreExposureDoesNotMatchTheScene_ShouldStillDisplayMiddleGray(GpuBackend backend, float preExposureError)
    {
        var luminance = Photometry.LambertianLuminance(50000.0f, cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * preExposureError;
        var scene = CreateUniformScene(luminance * preExposure, preExposure);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, Converged);

        Display(scene.BottomLuminance, scene, reading).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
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
        var scene = new ExposureScene(frame / 8.0f, ExposureMeter.SceneSize / 2, frame * 8.0f, preExposure);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, Converged);

        Display(frame, scene, reading).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenASmallBandIsSixStopsBrighter_ShouldDisplayTheRestAtMiddleGray(GpuBackend backend)
    {
        var luminance = Photometry.LambertianLuminance(_faker.Random.Float(100.0f, 100000.0f), cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance);
        var frame = luminance * preExposure;
        var scene = new ExposureScene(frame * OutlierRatio, OutlierRows, frame, preExposure);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, Converged);

        Display(frame, scene, reading).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenASmallBandIsSixStopsDarker_ShouldDisplayTheRestAtMiddleGray(GpuBackend backend)
    {
        var luminance = Photometry.LambertianLuminance(_faker.Random.Float(100.0f, 100000.0f), cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * 8.0f;
        var frame = luminance * preExposure;
        var scene = new ExposureScene(frame / OutlierRatio, OutlierRows, frame, preExposure);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, Converged);

        Display(frame, scene, reading).Should().BeApproximately(MiddleGray, MiddleGray * BinTolerance);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenSceneIsBrighterThanTheExposureCeiling_ShouldClampAtMaximumEv100(GpuBackend backend)
    {
        var expected = PhysicalCamera.ExposureFromEv100(PhysicalCamera.MaxEv100);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(CreateUniformScene(1e4f, 1e-5f), Converged);

        reading.StoredExposure.Should().BeApproximately(expected, expected * 1e-5f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenSceneIsDarkerThanTheExposureFloor_ShouldClampAtMinimumEv100(GpuBackend backend)
    {
        var expected = PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100);
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(CreateUniformScene(0.1f, 100.0f), Converged);

        reading.StoredExposure.Should().BeApproximately(expected, expected * 1e-5f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenTheFirstFrameAdaptsPartway_ShouldStoreTheFullTargetExposure(GpuBackend backend)
    {
        var scene = CreateMisexposedScene();
        using var reference = new ExposureMeter(fixture.GetDevice(backend));
        var target = reference.Adapt(scene, Converged).StoredExposure;
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(scene, _faker.Random.Float(0.05f, 0.95f));

        reading.StoredExposure.Should().BeApproximately(target, target * 1e-6f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Adapt_WhenTheTimeCoefficientIsHalfAndThePreExposureChanges_ShouldLandHalfwayBetweenTheTargetsInLog2(GpuBackend backend)
    {
        var firstPreExposure = MathF.Pow(2.0f, _faker.Random.Float(-2.0f, 2.0f));
        var secondPreExposure = firstPreExposure * BinAlignedPreExposureRatio;
        var first = CreateUniformScene(MathF.Pow(2.0f, _faker.Random.Float(-6.0f, 2.0f)), firstPreExposure);
        var secondAtFirstPreExposure = CreateUniformScene(MathF.Pow(2.0f, _faker.Random.Float(-6.5f, -3.0f)), firstPreExposure);
        var second = CreateUniformScene(secondAtFirstPreExposure.BottomLuminance * BinAlignedPreExposureRatio, secondPreExposure);
        using var firstReference = new ExposureMeter(fixture.GetDevice(backend));
        var firstTarget = firstReference.Adapt(first, Converged).StoredExposure;
        using var secondReference = new ExposureMeter(fixture.GetDevice(backend));
        var secondTarget = secondReference.Adapt(secondAtFirstPreExposure, Converged).StoredExposure;
        using var meter = new ExposureMeter(fixture.GetDevice(backend));
        meter.Adapt(first, Converged);

        var reading = meter.Adapt(second, 0.5f);

        MathF.Log2(reading.StoredExposure).Should().BeApproximately(0.5f * (MathF.Log2(firstTarget) + MathF.Log2(secondTarget)), 1e-3f);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void LoadExposure_AfterAdaptation_ShouldReadTheStoredExposure(GpuBackend backend)
    {
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var reading = meter.Adapt(CreateMisexposedScene(), Converged);

        reading.LoadedExposure.Should().Be(reading.StoredExposure);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ReadCompletedExposure_OverThreeFrames_ShouldReturnTheExposureStoredTwoFramesEarlier(GpuBackend backend)
    {
        using var meter = new ExposureMeter(fixture.GetDevice(backend));

        var readings = Enumerable.Range(0, 3)
            .Select(_ => meter.Adapt(CreateMisexposedScene(), Converged))
            .ToList();

        readings.Select(reading => reading.CompletedExposure).Should().Equal(null, null, readings[0].StoredExposure);
        fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static ExposureScene CreateUniformScene(float frame, float preExposure) => new(frame, 0, frame, preExposure);

    private static float Display(float frame, ExposureScene scene, ExposureReading reading) => frame * reading.StoredExposure / scene.PreExposure;

    private ExposureScene CreateMisexposedScene()
    {
        var luminance = Photometry.LambertianLuminance(_faker.Random.Float(1.0f, 100000.0f), cosIncidence: 1.0f, albedo: Photometry.MiddleGrayReflectance);
        var preExposureErrorStops = _faker.Random.Float(1.0f, 3.0f) * _faker.PickRandom(-1.0f, 1.0f);
        var preExposure = PhysicalCamera.ExposureFromAverageLuminance(luminance) * MathF.Pow(2.0f, preExposureErrorStops);
        return CreateUniformScene(luminance * preExposure, preExposure);
    }
}
