namespace SharpCraft.Engine.Rendering.Pipeline;

/// <summary>
/// The HUD-editable atmosphere, volumetric, and bloom values the renderer reads each frame.
/// </summary>
public sealed class PostProcessSettings
{
    /// <summary>The Mie phase asymmetry of the sky and the volumetrics.</summary>
    public float MieG { get; set; } = 0.8f;

    /// <summary>The scale on Rayleigh scattering in the atmosphere LUTs.</summary>
    public float RayleighScale { get; set; } = 1.0f;

    /// <summary>The scale on aerosol scattering and extinction in the atmosphere LUTs.</summary>
    public float MieScale { get; set; } = 1.0f;

    /// <summary>The scale on ozone absorption in the atmosphere LUTs.</summary>
    public float OzoneScale { get; set; } = 1.0f;

    /// <summary>Whether the volumetric fog and light shafts draw.</summary>
    public bool VolumetricEnabled { get; set; } = true;

    /// <summary>The scattering and extinction coefficient at the fog floor.</summary>
    public float VolumetricDensity { get; set; } = 0.012f;

    /// <summary>The extra haze extinction.</summary>
    public float VolumetricExtinction { get; set; } = 0.005f;

    /// <summary>The ray-march step count of the volumetrics.</summary>
    public int VolumetricSamples { get; set; } = 48;

    /// <summary>The scale on the volumetric in-scatter.</summary>
    public float VolumetricIntensity { get; set; } = 0.5f;

    /// <summary>The strength of the bloom composite.</summary>
    public float BloomIntensity { get; set; } = 0.05f;

    /// <summary>The luminance above which a source contributes to bloom.</summary>
    public float BloomThreshold { get; set; } = 1.0f;

    /// <summary>The ceiling on the luminance a source contributes to bloom.</summary>
    public float BloomMaxLuminance { get; set; } = 4.0f;

    /// <summary>The render context's atmosphere from the current scattering values.</summary>
    public AtmosphereSettings Atmosphere => new(RayleighScale, MieScale, OzoneScale, MieG);
}
