using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The depth attachment of a graphics pass, always mip 0 of one layer.
/// </summary>
/// <param name="Texture">The texture's index in the graph.</param>
/// <param name="Layer">The attached layer.</param>
/// <param name="Load">The load operation.</param>
/// <param name="ClearDepth">The clear depth used with <see cref="LoadOp.Clear"/>.</param>
/// <param name="ReadOnly">Whether the pass only tests against the depth.</param>
public readonly record struct GraphDepthAttachment(int Texture, int Layer, LoadOp Load, float ClearDepth, bool ReadOnly);
