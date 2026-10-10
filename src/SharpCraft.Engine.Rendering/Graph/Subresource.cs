namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// One mip of one layer of a graph texture.
/// </summary>
/// <param name="Mip">The mip level.</param>
/// <param name="Layer">The layer.</param>
internal readonly record struct Subresource(int Mip, int Layer);
