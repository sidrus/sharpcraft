using SharpCraft.Engine.Rendering.Gpu;

namespace SharpCraft.Engine.Rendering.Meshes;

/// <summary>
/// A textured pos(3)/uv(2)/normal(3) mesh on the CPU.
/// </summary>
/// <param name="Name">The name of the vertex buffer shown by GPU debuggers.</param>
/// <param name="Vertices">The triangle list, eight floats per vertex.</param>
/// <param name="Texture">The base color texture, whose first row is sampled at v = 0.</param>
public sealed record StaticMeshData(string Name, float[] Vertices, RgbaImage Texture);
