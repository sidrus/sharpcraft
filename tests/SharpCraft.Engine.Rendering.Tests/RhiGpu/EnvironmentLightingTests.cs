using System.Numerics;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class EnvironmentLightingTests(GpuDeviceFixture fixture)
{
    private const int IrradianceSize = 32;
    private const int UpFace = 2;
    private const int DownFace = 3;
    private const float RepeatTolerance = 1e-6f;
    private const float SunElevationDegrees = 45.0f;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly Vector3 _luminanceWeights = new(0.2126f, 0.7152f, 0.0722f);
    private static readonly AtmosphereSettings _earth = new(1.0f, 1.0f, 1.0f, 0.8f);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenTheSunStandsAt45Degrees_ShouldBakeAFiniteIrradianceBrighterFromAbove(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);

        Bake(device, lighting, CreateInputs(SunElevationDegrees, DaylightModel.PreExposure(float.DegreesToRadians(SunElevationDegrees))));
        var irradiance = new CubeTexelReader(device).Read(lighting.Irradiance, IrradianceSize);

        irradiance.SelectMany(face => face).Should().AllSatisfy(ShouldBeFiniteAndNonNegative);
        CalculateLuminance(irradiance[UpFace][CenterTexel]).Should().BeGreaterThan(CalculateLuminance(irradiance[DownFace][CenterTexel]));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenTheSunHasNotMoved_ShouldKeepTheBakedIrradiance(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);
        var reader = new CubeTexelReader(device);
        var inputs = CreateInputs(SunElevationDegrees, CreatePreExposure());
        Bake(device, lighting, inputs);
        var baked = reader.Read(lighting.Irradiance, IrradianceSize);

        Bake(device, lighting, inputs);
        var repeated = reader.Read(lighting.Irradiance, IrradianceSize);

        repeated.SelectMany(face => face).ToList().ShouldBeApproximately(baked.SelectMany(face => face).ToList(), RepeatTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ScheduleBake_WhenTheFirstBakeIsScheduled_ShouldHoldItsPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);
        var preExposure = CreatePreExposure();

        Bake(device, lighting, CreateInputs(SunElevationDegrees, preExposure));

        lighting.BakedPreExposure.Should().Be(preExposure);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ScheduleBake_WhenOnlyThePreExposureChanged_ShouldKeepTheBakedIrradianceAndPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);
        var reader = new CubeTexelReader(device);
        var bakedPreExposure = CreatePreExposure();
        Bake(device, lighting, CreateInputs(SunElevationDegrees, bakedPreExposure));
        var baked = reader.Read(lighting.Irradiance, IrradianceSize);

        Bake(device, lighting, CreateInputs(SunElevationDegrees, CreatePreExposure()));
        var repeated = reader.Read(lighting.Irradiance, IrradianceSize);

        repeated.SelectMany(face => face).ToList().ShouldBeApproximately(baked.SelectMany(face => face).ToList(), RepeatTolerance);
        lighting.BakedPreExposure.Should().Be(bakedPreExposure);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void ScheduleBake_WhenTheSunHasMovedMoreThanADegree_ShouldHoldTheNewPreExposure(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);
        var movedPreExposure = CreatePreExposure();
        Bake(device, lighting, CreateInputs(SunElevationDegrees, CreatePreExposure()));

        Bake(device, lighting, CreateInputs(SunElevationDegrees + _faker.Random.Float(2.0f, 30.0f), movedPreExposure));

        lighting.BakedPreExposure.Should().Be(movedPreExposure);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static int CenterTexel => ((IrradianceSize / 2) * IrradianceSize) + (IrradianceSize / 2);

    private static IblBakeInputs CreateInputs(float elevationDegrees, float preExposure)
    {
        var elevation = float.DegreesToRadians(elevationDegrees);
        return new IblBakeInputs(
            new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f),
            Photometry.NightSkyLuminance * preExposure,
            preExposure);
    }

    private static void Bake(IGpuDevice device, EnvironmentLighting lighting, IblBakeInputs inputs)
    {
        var context = AtmosphereLutRig.CreateContext(float.RadiansToDegrees(MathF.Asin(inputs.ToSun.Y)), _earth);
        lighting.ScheduleBake(inputs);
        using var rig = new AtmosphereLutRig(device);
        rig.RecordWithSkyView(context, lighting.Record);
    }

    private static float CalculateLuminance(Vector4 texel) => Vector3.Dot(new Vector3(texel.X, texel.Y, texel.Z), _luminanceWeights);

    private static void ShouldBeFiniteAndNonNegative(Vector4 texel)
    {
        texel.X.Should().BeInRange(0.0f, float.MaxValue);
        texel.Y.Should().BeInRange(0.0f, float.MaxValue);
        texel.Z.Should().BeInRange(0.0f, float.MaxValue);
    }

    private float CreatePreExposure() => _faker.Random.Float(1e-5f, 1e-3f);
}
