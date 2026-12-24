namespace SharpCraft.Sdk.Universe;

/// <summary>
/// A change a mod made, with the player who asked for it when there was one.
/// </summary>
public sealed record ModSource(string ModId, IPlayer? RequestedBy = null) : ChangeSource;