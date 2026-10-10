using System.Numerics;

namespace SharpCraft.Engine.Rendering.Pipeline;

/// <summary>Camera transforms and the render target size for a frame.</summary>
public readonly record struct CameraData(
    Matrix4x4 View,
    Matrix4x4 Projection,
    Vector3 CameraPosition,
    int ScreenWidth,
    int ScreenHeight)
{
    public Matrix4x4 ViewProjection => View * Projection;
}

/// <summary>Distance fog color and range for a frame.</summary>
public readonly record struct FogData(
    Vector3 FogColor,
    float FogNear,
    float FogFar);

/// <summary>PBR material map toggles and strengths.</summary>
public readonly record struct PbrSettings(
    bool UseNormalMap,
    float NormalStrength,
    bool UseAoMap,
    float AoMapStrength,
    bool UseSpecularMap,
    bool UseParallax);

/// <summary>Exposure bounds in EV100, adaptation rate, local tone mapping, and display gamma.</summary>
public readonly record struct ExposureSettings(
    float Exposure,
    float MinEv100,
    float MaxEv100,
    float AutoExposureSpeed,
    float Gamma,
    float LocalExposureStrength = 0f);

/// <summary>The Rayleigh, Mie, and ozone scales the atmosphere LUTs read, and the Mie phase asymmetry.</summary>
public readonly record struct AtmosphereSettings(
    float RayleighScale,
    float MieScale,
    float OzoneScale,
    float MieG);

/// <summary>
/// The scene's directional sun and point lights for a frame, already scaled by
/// <paramref name="PreExposure"/> so physical luminance fits a half-precision target. The output
/// pass divides <paramref name="PreExposure"/> back out.
/// </summary>
public readonly record struct SceneLighting(
    DirectionalLightData? Sun,
    PointLightData[]? PointLights,
    float PreExposure = 1f)
{
    private static readonly Vector3 _fallbackSunDirection = -Vector3.UnitY;

    /// <summary>The direction sunlight travels, straight down when the frame has no sun.</summary>
    public Vector3 SunDirection => Sun?.Direction ?? _fallbackSunDirection;
}

/// <summary>Screen-space and image-based effect toggles/parameters.</summary>
public readonly record struct EffectSettings(
    bool UseIbl,
    bool UseSsao,
    float SsaoRadius,
    float SsaoIntensity,
    bool UseSsr,
    bool UseContactShadows,
    bool UseTaa = true,
    bool UseBloom = true,
    bool UseSkyVisibility = true,
    float RenderScale = 1f);

/// <summary>
/// Everything a frame's render pipeline needs, grouped by concern. Built by
/// <see cref="RenderContextBuilder"/> from the per-frame scene state and the shared graphics settings.
/// </summary>
public readonly record struct RenderContext(
    CameraData Camera,
    FogData Fog,
    SceneLighting Lighting,
    PbrSettings Pbr,
    ExposureSettings Exposure,
    AtmosphereSettings Atmosphere,
    EffectSettings Effects,
    bool IsUnderwater,
    float Time);