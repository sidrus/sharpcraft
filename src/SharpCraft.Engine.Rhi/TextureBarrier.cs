namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A memory barrier and layout transition over a range of a texture's mips.
/// </summary>
/// <param name="Texture">The texture.</param>
/// <param name="SyncBefore">The stages that must finish first.</param>
/// <param name="SyncAfter">The stages that wait.</param>
/// <param name="AccessBefore">The writes made available.</param>
/// <param name="AccessAfter">The accesses the writes become visible to.</param>
/// <param name="LayoutBefore">The current layout.</param>
/// <param name="LayoutAfter">The layout after the barrier.</param>
/// <param name="Range">The mips transitioned.</param>
/// <param name="Discard">Whether the previous contents are discarded.</param>
public readonly record struct TextureBarrier(
    TextureHandle Texture,
    BarrierSync SyncBefore,
    BarrierSync SyncAfter,
    BarrierAccess AccessBefore,
    BarrierAccess AccessAfter,
    TextureLayout LayoutBefore,
    TextureLayout LayoutAfter,
    SubresourceRange Range,
    bool Discard);
