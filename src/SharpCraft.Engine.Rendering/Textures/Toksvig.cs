namespace SharpCraft.Engine.Rendering.Textures;

/// <summary>
/// Widens GGX roughness by the normal variance a mip footprint averages away.
/// </summary>
public static class Toksvig
{
    /// <summary>
    /// Adds the Toksvig variance <c>(1 - L) / L</c> to a GGX alpha squared and clamps the sum to [0, 1].
    /// </summary>
    /// <param name="alphaSquared">The footprint's average GGX alpha squared.</param>
    /// <param name="averageNormalLength">The length <c>L</c> of the footprint's average unit normal.</param>
    public static float AdjustAlphaSquared(float alphaSquared, float averageNormalLength) =>
        Math.Clamp(alphaSquared + ((1.0f - averageNormalLength) / averageNormalLength), 0.0f, 1.0f);
}
