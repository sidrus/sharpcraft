namespace SharpCraft.Sdk.UI;

/// <summary>
/// Mutable render/graphics state, shared between the settings panel that edits it and the render
/// pipeline that reads it. Pure state: it is not a HUD and owns no drawing or visibility concerns.
/// </summary>
public interface IGraphicsSettings
{
    bool VSync
    {
        get; set;
    }
    float Gamma
    {
        get; set;
    }
    float Exposure
    {
        get; set;
    }

    // Auto-exposure / eye adaptation (research §5.2).
    float AutoExposureSpeed
    {
        get; set;
    }    // adaptation rate (higher = snappier)
    float LocalExposureStrength
    {
        get; set;
    }  // local tone mapping amount (0 = single global exposure)

    bool UseNormalMap
    {
        get; set;
    }
    float NormalStrength
    {
        get; set;
    }

    bool UseAoMap
    {
        get; set;
    }
    float AoMapStrength
    {
        get; set;
    }

    /// <summary>Whether terrain reads roughness, F0, metalness, and emission from the LabPBR specular map.</summary>
    bool UseSpecularMap
    {
        get; set;
    }

    /// <summary>Whether terrain traces parallax occlusion from the LabPBR height in the normal map.</summary>
    bool UseParallax
    {
        get; set;
    }

    bool UseIbl
    {
        get; set;
    }

    bool UseSsao
    {
        get; set;
    }
    float SsaoRadius
    {
        get; set;
    }      // view-space sampling radius (world units)
    float SsaoIntensity
    {
        get; set;
    }   // AO strength multiplier

    /// <summary>Whether terrain and water darken ambient light by the sky visibility traced through the occupancy clipmap.</summary>
    bool UseSkyVisibility
    {
        get; set;
    }

    bool UseSsr
    {
        get; set;
    }           // screen-space reflections (water)
    bool UseContactShadows
    {
        get; set;
    }// screen-space contact shadows

    /// <summary>The fraction of the output resolution the scene renders at before it is upscaled to the output.</summary>
    float RenderScale
    {
        get; set;
    }

    float FogNearFactor
    {
        get; set;
    }
    float FogFarFactor
    {
        get; set;
    }
    int RenderDistance
    {
        get; set;
    }

    /// <summary>Maximum number of point lights considered by the clustered lighting pass.</summary>
    int MaxPointLights
    {
        get; set;
    }
}