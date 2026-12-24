namespace SharpCraft.Sdk.Universe;

/// <summary>
/// A change a player made by hand.
/// </summary>
public sealed record PlayerSource(IPlayer Player) : ChangeSource;