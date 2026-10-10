using SharpCraft.Sdk.UI;
using System.Numerics;

namespace SharpCraft.Engine.Rendering.Pipeline;

/// <summary>
/// Assembles a <see cref="RenderContext"/> for a frame from the per-frame camera/scene inputs and
/// the shared <see cref="IGraphicsSettings"/>, keeping the settings-to-context mapping and fog math
/// in one testable place.
/// </summary>
public static class RenderContextBuilder
{
    /// <summary>
    /// Builds the render context for a single frame, pre-exposed by <paramref name="adaptedExposure"/>
    /// when the latest completed frame has one.
    /// </summary>
    public static RenderContext Build(
        Matrix4x4 view,
        Matrix4x4 projection,
        Vector3 cameraPosition,
        Vector3 fogColor,
        float viewDistance,
        int screenWidth,
        int screenHeight,
        DirectionalLightData sun,
        PointLightData[] pointLights,
        bool isUnderwater,
        float time,
        IGraphicsSettings settings,
        float atmosphereRayleigh,
        float atmosphereMie,
        float atmosphereOzone,
        float atmosphereMieG,
        float? adaptedExposure)
    {
        var fogNear = isUnderwater ? 0.0f : viewDistance * settings.FogNearFactor;
        var fogFar = isUnderwater ? 20.0f : viewDistance * settings.FogFarFactor;

        var cappedLights = pointLights.Length > settings.MaxPointLights
            ? pointLights[..settings.MaxPointLights]
            : pointLights;

        var preExposure = PreExposureSelection.Choose(adaptedExposure, Sun.ElevationOf(sun.Direction));
        var preExposedSun = sun with { IlluminanceLux = sun.IlluminanceLux * preExposure };
        var preExposedLights = Array.ConvertAll(
            cappedLights,
            light => light with { LuminousFlux = light.LuminousFlux * preExposure });

        return new RenderContext(
            Camera: new CameraData(view, projection, cameraPosition, screenWidth, screenHeight),
            Fog: new FogData(fogColor * preExposure, fogNear, fogFar),
            Lighting: new SceneLighting(preExposedSun, preExposedLights, preExposure),
            Pbr: new PbrSettings(
                settings.UseNormalMap, settings.NormalStrength,
                settings.UseAoMap, settings.AoMapStrength,
                settings.UseSpecularMap, settings.UseParallax),
            Exposure: new ExposureSettings(
                settings.Exposure, PhysicalCamera.MinEv100, PhysicalCamera.MaxEv100,
                settings.AutoExposureSpeed, settings.Gamma, settings.LocalExposureStrength),
            Atmosphere: new AtmosphereSettings(atmosphereRayleigh, atmosphereMie, atmosphereOzone, atmosphereMieG),
            Effects: new EffectSettings(
                settings.UseIbl, settings.UseSsao, settings.SsaoRadius, settings.SsaoIntensity,
                settings.UseSsr, settings.UseContactShadows,
                UseSkyVisibility: settings.UseSkyVisibility,
                RenderScale: settings.RenderScale),
            IsUnderwater: isUnderwater,
            Time: time);
    }
}