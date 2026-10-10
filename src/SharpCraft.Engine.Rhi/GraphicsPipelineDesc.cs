namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Describes a graphics pipeline that vertex-pulls its geometry and draws triangle lists.
/// </summary>
/// <param name="Vertex">The vertex shader.</param>
/// <param name="Pixel">The pixel shader.</param>
/// <param name="ColorFormats">The format of each color attachment.</param>
/// <param name="Cull">The triangles the rasterizer discards.</param>
/// <param name="Blend">How output combines with every color attachment.</param>
/// <param name="Depth">The depth attachment format and depth testing, or null for a pipeline without a depth attachment.</param>
public sealed record GraphicsPipelineDesc(
    ShaderBytecode Vertex,
    ShaderBytecode Pixel,
    IReadOnlyList<Format> ColorFormats,
    CullMode Cull,
    BlendMode Blend,
    DepthTest? Depth = null);
