using System.Numerics;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One frame of the aerial perspective tests.
/// </summary>
/// <param name="Context">The frame's render context, whose camera also sets the scene size.</param>
/// <param name="ClearColor">The scene color before the composite.</param>
/// <param name="ClearDepth">The reversed-Z depth of every scene texel, 0 for the sky.</param>
/// <param name="Queries">The values the probe reads after the composite.</param>
public sealed record AerialPerspectiveScene(RenderContext Context, Vector4 ClearColor, float ClearDepth, IReadOnlyList<AerialPerspectiveQuery> Queries);
