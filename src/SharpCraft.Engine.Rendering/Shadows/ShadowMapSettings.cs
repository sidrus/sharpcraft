namespace SharpCraft.Engine.Rendering.Shadows;

/// <summary>
/// The cascaded shadow map parameters of the RHI renderer.
/// </summary>
public static class ShadowMapSettings
{
    /// <summary>
    /// The number of cascades, one texture array layer each.
    /// </summary>
    public const int CascadeCount = 4;

    /// <summary>
    /// The width and height of each cascade in texels.
    /// </summary>
    public const uint MapSize = 2048;

    /// <summary>
    /// The view distance in meters that the last cascade ends at.
    /// </summary>
    public const float ShadowDistance = 300f;
}
