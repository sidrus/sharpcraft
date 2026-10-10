using SharpCraft.Engine.Rhi;

namespace SharpCraft.Rendering.TestSupport;

/// <summary>
/// A texture a probe created, with the description its readback decodes against and the state its next barrier starts from.
/// </summary>
/// <param name="handle">The texture.</param>
/// <param name="desc">The description it was created from.</param>
public sealed class ProbeTexture(TextureHandle handle, TextureDesc desc)
{
    /// <summary>
    /// The texture.
    /// </summary>
    public TextureHandle Handle { get; } = handle;

    /// <summary>
    /// The description it was created from.
    /// </summary>
    public TextureDesc Desc { get; } = desc;

    /// <summary>
    /// The state after the last barrier this texture produced.
    /// </summary>
    public TextureState State { get; private set; } = TextureState.Undefined;

    /// <summary>
    /// Returns the barrier over every mip and layer from the current state into <paramref name="after"/> and records the new state.
    /// </summary>
    /// <param name="after">The state the texture moves into.</param>
    /// <returns>The barrier, which discards the contents when the texture was undefined.</returns>
    public TextureBarrier TransitionTo(TextureState after)
    {
        var before = State;
        State = after;
        return new TextureBarrier(
            Handle,
            before.Sync,
            after.Sync,
            before.Access,
            after.Access,
            before.Layout,
            after.Layout,
            new SubresourceRange(0, Desc.MipLevels, 0, Desc.ArrayLayers),
            before.Layout == TextureLayout.Undefined);
    }
}
