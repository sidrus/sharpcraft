namespace SharpCraft.Sdk.UI;

[Flags]
public enum GuiFrameOptions
{
    None = 0,
    Border = 1 << 0,
    AlwaysUseWindowPadding = 1 << 1,
    AlwaysAutoResize = 1 << 2,
    FrameStyle = 1 << 3,
}
