using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The synchronization, access, and layout of a texture use.
/// </summary>
/// <param name="Sync">The stages that use the texture.</param>
/// <param name="Access">The memory access.</param>
/// <param name="Layout">The layout the texture is in.</param>
public readonly record struct TextureAccess(BarrierSync Sync, BarrierAccess Access, TextureLayout Layout);
