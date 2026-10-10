namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Identifies a pooled transient by its debug name and descriptor.
/// </summary>
/// <param name="Name">The debug name the resource is created with.</param>
/// <param name="Desc">The resource's descriptor.</param>
public sealed record TransientKey<TDesc>(string Name, TDesc Desc);
