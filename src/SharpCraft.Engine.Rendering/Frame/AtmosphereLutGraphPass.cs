using System.Numerics;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Renders the Hillaire atmosphere LUTs, the transmittance, the multiple scattering, and the sky view, as pixel passes into transients.
/// </summary>
public static class AtmosphereLutGraphPass
{
    private const TextureUsage LutUsage = TextureUsage.RenderTarget | TextureUsage.ShaderResource;

    private static readonly AtmosphereLutPass _transmittance = new(
        "Atmosphere transmittance",
        "Transmittance LUT",
        new TextureDesc(256, 64, 1, Format.Rgba16Float, LutUsage),
        CreatePipeline("atmosphere_transmittance_ps"));

    private static readonly AtmosphereLutPass _multipleScattering = new(
        "Atmosphere multiple scattering",
        "Multiple scattering LUT",
        new TextureDesc(32, 32, 1, Format.Rgba16Float, LutUsage),
        CreatePipeline("atmosphere_multiple_scattering_ps"));

    private static readonly AtmosphereLutPass _skyView = new(
        "Atmosphere sky view",
        "Sky view LUT",
        new TextureDesc(192, 108, 1, Format.Rgba16Float, LutUsage),
        CreatePipeline("atmosphere_sky_view_ps"));

    /// <summary>
    /// Adds the transmittance, multiple-scattering, and sky-view passes in that order. The LUTs are transients, so the passes are culled unless a later pass reads them.
    /// </summary>
    /// <returns>The three LUTs.</returns>
    public static AtmosphereLuts Add(ScenePass scene)
    {
        var recorder = new AtmosphereLutRecorder(scene);
        var transmittance = recorder.Add(_transmittance, []);
        var multipleScattering = recorder.Add(_multipleScattering, [transmittance]);
        var skyView = recorder.Add(_skyView, [transmittance, multipleScattering]);
        return new AtmosphereLuts(transmittance, multipleScattering, skyView);
    }

    /// <summary>
    /// Returns the atmosphere constants of a frame, with both LUT indices at 0.
    /// </summary>
    public static AtmosphereConstants CreateConstants(RenderContext context)
    {
        var sun = context.Lighting.Sun;
        var atmosphere = context.Atmosphere;
        var illuminance = DaylightModel.ExtraterrestrialIlluminanceLux * context.Lighting.PreExposure;
        return new AtmosphereConstants
        {
            ToSun = -Vector3.Normalize(FrameConstantsUpload.ResolveSunDirection(context)),
            MieG = atmosphere.MieG,
            SunIlluminance = sun is { } light ? light.Color * illuminance : Vector3.Zero,
            RayleighScale = atmosphere.RayleighScale,
            MieScale = atmosphere.MieScale,
            OzoneScale = atmosphere.OzoneScale
        };
    }

    private static GraphicsPipelineKey CreatePipeline(string pixelShader) =>
        new("fullscreen_vs", pixelShader, Format.Rgba16Float, CullMode.None, BlendMode.Opaque, null);
}
