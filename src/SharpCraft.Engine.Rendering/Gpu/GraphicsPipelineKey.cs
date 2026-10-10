using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Identifies a cached graphics pipeline with at most two color attachments by its manifest shader names and fixed-function state.
/// </summary>
/// <param name="VertexShader">The manifest name of the vertex shader.</param>
/// <param name="PixelShader">The manifest name of the pixel shader.</param>
/// <param name="ColorFormat">The format of the first color attachment, or <see cref="Format.Unknown"/> for a depth-only pipeline with no color attachment.</param>
/// <param name="Cull">The triangles the rasterizer discards.</param>
/// <param name="Blend">How output combines with the color attachment.</param>
/// <param name="Depth">The depth attachment format and depth testing, or null for no depth attachment.</param>
public sealed record GraphicsPipelineKey(
    string VertexShader,
    string PixelShader,
    Format ColorFormat,
    CullMode Cull,
    BlendMode Blend,
    DepthTest? Depth)
{
    /// <summary>
    /// The format of the second color attachment, or <see cref="Format.Unknown"/> for a pipeline with at most one.
    /// </summary>
    public Format SecondColorFormat { get; init; } = Format.Unknown;
}
