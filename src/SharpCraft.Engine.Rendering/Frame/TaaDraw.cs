using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Temporal;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the TAA resolve reads and where it writes.
/// </summary>
/// <param name="SceneColor">The current frame's jittered scene color.</param>
/// <param name="SceneDepth">The current frame's reversed-Z depth, which needs <c>ShaderResource</c> usage.</param>
/// <param name="History">The persistent history the resolve reads and writes.</param>
public sealed record TaaDraw(TextureRef SceneColor, TextureRef SceneDepth, TemporalHistory History);
