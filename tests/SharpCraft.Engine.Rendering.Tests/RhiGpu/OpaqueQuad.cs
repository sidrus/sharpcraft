using System.Numerics;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// An opaque quad drawn through <c>static_mesh_vs</c> and <c>static_mesh_ps</c> into the scene color and depth before the water pass.
/// </summary>
/// <param name="Vertices">The two triangles, eight floats per vertex.</param>
/// <param name="Position">The world position added to every vertex.</param>
/// <param name="Color">The RGB of the quad's 1 by 1 texture.</param>
public sealed record OpaqueQuad(float[] Vertices, Vector3 Position, byte[] Color);
