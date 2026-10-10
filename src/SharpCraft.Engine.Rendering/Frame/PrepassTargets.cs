using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The screen-space inputs the depth prepass writes for the chunks and the static meshes.
/// </summary>
/// <param name="Depth">The <c>D32Float</c> reversed-Z depth, cleared to 0.</param>
/// <param name="NormalRoughness">The <c>Rgba16Float</c> world-space normal in RGB and perceptual roughness in A, cleared to (0, 0, 0, 1).</param>
/// <param name="Velocity">The <c>Rg16Float</c> unjittered top-left screen uv minus the previous frame's, cleared to 0.</param>
public sealed record PrepassTargets(TextureRef Depth, TextureRef NormalRoughness, TextureRef Velocity);
