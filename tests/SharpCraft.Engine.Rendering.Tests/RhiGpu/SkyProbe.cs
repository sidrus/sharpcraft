using System.Numerics;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Evaluates <c>SkyRadiance</c> from <c>Common/Atmosphere.hlsli</c> on the device through the <c>SkyRadiance.hlsl</c> compute probes, with a Mie asymmetry of 0.8.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class SkyProbe(IGpuDevice device)
{
    private const float MieG = 0.8f;

    private static readonly ShaderManifestEntry _radiance = new("sky_radiance_cs", "SkyRadiance.hlsl", "CSRadiance", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _illuminance = new("sky_illuminance_cs", "SkyRadiance.hlsl", "CSIlluminance", ShaderStage.Compute, []);

    /// <summary>
    /// Returns the sky radiance along one view direction with 16 view samples.
    /// </summary>
    /// <param name="sun">The sun.</param>
    /// <param name="viewDirection">The view direction.</param>
    /// <returns>The radiance in red, green, and blue.</returns>
    public Vector4 MeasureRadiance(SkySun sun, Vector3 viewDirection) =>
        Run(_radiance, new SkyProbeConstants(sun.ToSun, 0, new Vector3(sun.Illuminance), MieG, viewDirection));

    /// <summary>
    /// Returns the horizontal illuminance of the sky alone, integrated over the upper hemisphere with 4096 cosine-weighted Hammersley directions and 8 view samples each.
    /// </summary>
    /// <param name="sun">The sun.</param>
    /// <returns>The illuminance in red, green, and blue.</returns>
    public Vector4 MeasureIlluminance(SkySun sun) =>
        Run(_illuminance, new SkyProbeConstants(sun.ToSun, 0, new Vector3(sun.Illuminance), MieG, Vector3.Zero));

    private Vector4 Run(ShaderManifestEntry entry, SkyProbeConstants constants)
    {
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(entry)), entry.Name);

        var result = new StorageReadback(device).Read((commands, output) =>
        {
            commands.SetPipeline(pipeline);
            commands.PushConstants(constants with { OutputIndex = output });
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return result;
    }
}
