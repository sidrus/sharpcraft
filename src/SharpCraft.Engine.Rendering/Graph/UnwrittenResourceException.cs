namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Thrown when a pass reads a transient resource that no earlier pass writes.
/// </summary>
public sealed class UnwrittenResourceException(string pass, string resource)
    : Exception($"Pass '{pass}' reads '{resource}', which no earlier pass writes and which is not imported.")
{
    /// <summary>
    /// The pass that reads the resource.
    /// </summary>
    public string Pass { get; } = pass;

    /// <summary>
    /// The resource that is read.
    /// </summary>
    public string Resource { get; } = resource;
}
