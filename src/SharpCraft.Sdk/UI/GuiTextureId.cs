namespace SharpCraft.Sdk.UI;

/// <summary>
/// Identifies a texture the active renderer can draw in the GUI. Mods treat the value as opaque.
/// </summary>
public readonly record struct GuiTextureId(nint Value);
