using SharpCraft.Sdk.Resources;

namespace SharpCraft.Client.Gameplay;

/// <summary>
/// The player's block palette and which slot of it is currently held.
/// </summary>
public sealed class Hotbar(IReadOnlyList<ResourceLocation> slots)
{
    /// <summary>
    /// Gets the blocks available to place.
    /// </summary>
    public IReadOnlyList<ResourceLocation> Slots => slots;

    /// <summary>
    /// Gets the index of the selected slot.
    /// </summary>
    public int SelectedIndex
    {
        get; private set;
    }

    /// <summary>
    /// Gets the block in the selected slot, or null when the palette is empty.
    /// </summary>
    public ResourceLocation? Selected => slots.Count == 0 ? null : (ResourceLocation?)slots[SelectedIndex];

    /// <summary>
    /// Selects a slot by index, ignoring indices outside the palette.
    /// </summary>
    /// <param name="index">The slot to select.</param>
    public void Select(int index)
    {
        if (index < 0 || index >= slots.Count)
        {
            return;
        }

        SelectedIndex = index;
    }

    /// <summary>
    /// Moves the selection by the given number of slots, wrapping at both ends.
    /// </summary>
    /// <param name="delta">How many slots to move; negative moves left.</param>
    public void Cycle(int delta)
    {
        if (slots.Count == 0)
        {
            return;
        }

        SelectedIndex = (int)(((SelectedIndex + (long)delta) % slots.Count + slots.Count) % slots.Count);
    }
}
