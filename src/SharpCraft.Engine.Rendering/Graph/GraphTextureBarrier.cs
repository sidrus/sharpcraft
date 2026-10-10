using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A barrier over a run of a graph texture's mips across a run of its layers.
/// </summary>
/// <param name="Texture">The texture's index in the graph.</param>
/// <param name="SyncBefore">The stages that must finish first.</param>
/// <param name="SyncAfter">The stages that wait.</param>
/// <param name="AccessBefore">The accesses before the barrier.</param>
/// <param name="AccessAfter">The accesses after the barrier.</param>
/// <param name="LayoutBefore">The current layout.</param>
/// <param name="LayoutAfter">The layout after the barrier.</param>
/// <param name="Range">The mips and layers the barrier covers.</param>
/// <param name="Discard">Whether the previous contents are discarded.</param>
public readonly record struct GraphTextureBarrier(
    int Texture,
    BarrierSync SyncBefore,
    BarrierSync SyncAfter,
    BarrierAccess AccessBefore,
    BarrierAccess AccessAfter,
    TextureLayout LayoutBefore,
    TextureLayout LayoutAfter,
    SubresourceRange Range,
    bool Discard);
