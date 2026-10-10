using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A persistent texture brought into a render graph.
/// </summary>
/// <param name="Texture">The texture.</param>
/// <param name="Initial">The state the texture is in when the graph starts.</param>
/// <param name="Final">The state the graph leaves the texture in, or null to keep the state of its last use.</param>
public sealed record TextureImport(TextureHandle Texture, TextureAccess Initial, TextureAccess? Final);
