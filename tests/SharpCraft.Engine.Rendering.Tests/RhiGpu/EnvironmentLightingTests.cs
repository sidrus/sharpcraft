using System.Numerics;
using AwesomeAssertions;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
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

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly Vector3 _luminanceWeights = new(0.2126f, 0.7152f, 0.0722f);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenTheSunStandsAt45Degrees_ShouldBakeAFiniteIrradianceBrighterFromAbove(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, backend));
        using var lighting = new EnvironmentLighting(device, pipelines);

        Record(device, lighting, CreateInputs());
        var irradiance = new CubeTexelReader(device).Read(lighting.Irradiance, IrradianceSize);

        irradiance.SelectMany(face => face).Should().AllSatisfy(ShouldBeFiniteAndNonNegative);
        Luminance(irradiance[UpFace][CenterTexel]).Should().BeGreaterThan(Luminance(irradiance[DownFace][CenterTexel]));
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
        var inputs = CreateInputs();
        Record(device, lighting, inputs);
        var baked = reader.Read(lighting.Irradiance, IrradianceSize);

        Record(device, lighting, inputs);
        var repeated = reader.Read(lighting.Irradiance, IrradianceSize);

        lighting.IsReady.Should().BeTrue();
        repeated.SelectMany(face => face).ToList().ShouldBeApproximately(baked.SelectMany(face => face).ToList(), RepeatTolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static int CenterTexel => ((IrradianceSize / 2) * IrradianceSize) + (IrradianceSize / 2);

    private static IblBakeInputs CreateInputs()
    {
        var elevation = float.DegreesToRadians(45.0f);
        var preExposure = DaylightModel.PreExposure(elevation);
        return new IblBakeInputs(
            new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f),
            Vector3.One,
            0.8f,
            DaylightModel.ExtraterrestrialIlluminanceLux * preExposure,
            Photometry.NightSkyLuminance * preExposure);
    }

    private static void Record(IGpuDevice device, EnvironmentLighting lighting, IblBakeInputs inputs)
    {
        var commands = device.BeginFrame();
        lighting.Record(commands, inputs);
        device.EndFrame(commands);
    }

    private static float Luminance(Vector4 texel) => Vector3.Dot(new Vector3(texel.X, texel.Y, texel.Z), _luminanceWeights);

    private static void ShouldBeFiniteAndNonNegative(Vector4 texel)
    {
        texel.X.Should().BeInRange(0.0f, float.MaxValue);
        texel.Y.Should().BeInRange(0.0f, float.MaxValue);
        texel.Z.Should().BeInRange(0.0f, float.MaxValue);
    }
}
