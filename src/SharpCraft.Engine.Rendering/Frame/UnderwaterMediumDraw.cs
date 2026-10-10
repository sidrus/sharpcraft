using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// What the underwater medium pass reads and writes.
/// </summary>
/// <param name="Targets">The scene color it rewrites and the opaque depth it measures distances from, which needs <c>ShaderResource</c> usage.</param>
/// <param name="WaterDistance">The camera-to-surface distance of every water texel, or null when the frame drew no water.</param>
public sealed record UnderwaterMediumDraw(SceneTargets Targets, TextureRef? WaterDistance);
