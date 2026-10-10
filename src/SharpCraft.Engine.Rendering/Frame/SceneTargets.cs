using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The HDR scene color and the reversed-Z depth the scene passes draw into.
/// </summary>
/// <param name="Color">The <c>Rgba16Float</c> scene color.</param>
/// <param name="Depth">The <c>D32Float</c> depth, cleared to 0.</param>
public sealed record SceneTargets(TextureRef Color, TextureRef Depth);
