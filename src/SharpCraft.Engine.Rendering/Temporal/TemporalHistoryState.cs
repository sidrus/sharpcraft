namespace SharpCraft.Engine.Rendering.Temporal;

/// <summary>
/// What the texture the next temporal antialiasing resolve reads holds.
/// </summary>
public enum TemporalHistoryState
{
    /// <summary>
    /// Nothing the resolve may blend, so it passes the current frame through.
    /// </summary>
    Empty,

    /// <summary>
    /// The frame the previous resolve wrote.
    /// </summary>
    Resolved
}
