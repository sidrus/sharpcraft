namespace SharpCraft.Sdk.Universe;

/// <summary>
/// The channels the engine publishes world events on.
/// </summary>
public static class WorldChannels
{
    /// <summary>
    /// The channel for <see cref="BlockPlaced"/> and <see cref="BlockRemoved"/>, whose handlers run on the simulation thread.
    /// </summary>
    public const string Blocks = "engine://world/blocks";
}