using SharpCraft.Engine.Rendering.Meshes;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Everything the scene renderer draws in one frame.
/// </summary>
/// <param name="Context">The frame's render context from <see cref="RenderContextBuilder"/>, with the sun and fog already pre-exposed.</param>
/// <param name="Materials">The block atlas views terrain shading reads.</param>
/// <param name="LoadedChunks">The world's loaded chunks.</param>
/// <param name="StaticMeshes">The static meshes drawn at their placements inside the terrain pass.</param>
public sealed record SceneFrame(
    RenderContext Context,
    TerrainMaterials Materials,
    IReadOnlyCollection<IChunk> LoadedChunks,
    IReadOnlyList<GpuStaticMesh> StaticMeshes);
