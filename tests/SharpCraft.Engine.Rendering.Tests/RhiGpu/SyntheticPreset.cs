namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The synthetic versions of the game's five scene presets that <see cref="SyntheticScene"/> builds.
/// </summary>
public enum SyntheticPreset
{
    /// <summary>
    /// The default view under the sun at 12:00.
    /// </summary>
    Noon,

    /// <summary>
    /// The default view under the sun at 5:30, below the horizon.
    /// </summary>
    Dawn,

    /// <summary>
    /// The default view under the sun at 22:00, far below the horizon.
    /// </summary>
    Night,

    /// <summary>
    /// Inside a stone enclosure that hides the sky, lit by a torch, under the sun at 12:00.
    /// </summary>
    Cave,

    /// <summary>
    /// Inside a pool of water below its surface, under the sun at 12:00.
    /// </summary>
    Underwater
}
