using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// One atmosphere LUT pass, which draws one full-screen triangle into a transient of its own.
/// </summary>
/// <param name="Name">The pass name.</param>
/// <param name="TextureName">The LUT texture's name.</param>
/// <param name="Desc">The LUT texture's description.</param>
/// <param name="Pipeline">The pipeline the pass draws with.</param>
internal sealed record AtmosphereLutPass(string Name, string TextureName, TextureDesc Desc, GraphicsPipelineKey Pipeline);
