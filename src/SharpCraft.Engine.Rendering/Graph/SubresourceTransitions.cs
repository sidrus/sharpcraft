using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// The barrier rules for moving one subresource from use to use.
/// </summary>
internal static class SubresourceTransitions
{
    /// <summary>
    /// The state of a transient before its first use.
    /// </summary>
    public static SubresourceState Transient { get; } = new(CreateEmptyAccess(TextureLayout.Undefined), CreateEmptyAccess(TextureLayout.Undefined));

    /// <summary>
    /// The state of an import before its first use.
    /// </summary>
    public static SubresourceState CreateImportedState(TextureAccess initial) =>
        new(initial, GraphAccess.IsWrite(initial.Access) ? CreateEmptyAccess(initial.Layout) : initial);

    /// <summary>
    /// The state a subresource is in: its readers when there are any, otherwise its producer.
    /// </summary>
    public static TextureAccess ResolveCurrentAccess(SubresourceState state) =>
        IsEmpty(state.Readers) ? state.Producer : state.Readers;

    /// <summary>
    /// Whether a state has neither stages nor accesses.
    /// </summary>
    public static bool IsEmpty(TextureAccess access) =>
        access.Sync == BarrierSync.None && access.Access == BarrierAccess.NoAccess;

    /// <summary>
    /// Moves a subresource to a pass's use.
    /// </summary>
    public static StateChange Apply(SubresourceState state, TextureAccess use)
    {
        if (GraphAccess.IsWrite(use.Access))
        {
            return new StateChange(new SubresourceState(use, CreateEmptyAccess(use.Layout)), ResolveCurrentAccess(state));
        }

        if (use.Layout != state.Producer.Layout)
        {
            return new StateChange(new SubresourceState(use, use), ResolveCurrentAccess(state));
        }

        if (Covers(state.Readers, use))
        {
            return new StateChange(state, null);
        }

        var readers = new TextureAccess(state.Readers.Sync | use.Sync, state.Readers.Access | use.Access, use.Layout);
        return new StateChange(state with { Readers = readers }, state.Producer);
    }

    /// <summary>
    /// Moves a subresource into a required end state, emitting nothing when it is already there.
    /// </summary>
    public static StateChange ApplyFinal(SubresourceState state, TextureAccess final) =>
        ResolveCurrentAccess(state) == final ? new StateChange(state, null) : Apply(state, final);

    private static bool Covers(TextureAccess readers, TextureAccess use) =>
        (readers.Sync & use.Sync) == use.Sync && (readers.Access & use.Access) == use.Access;

    private static TextureAccess CreateEmptyAccess(TextureLayout layout) => new(BarrierSync.None, BarrierAccess.NoAccess, layout);
}
