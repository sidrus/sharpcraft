namespace SharpCraft.Sdk.UI;

[Flags]
public enum GuiWindowSettings
{
    None = 0,
    NoTitleBar = 1 << 0,
    NoResize = 1 << 1,
    NoMove = 1 << 2,
    NoScrollbar = 1 << 3,
    NoCollapse = 1 << 5,
    AlwaysAutoResize = 1 << 6,
    NoSavedSettings = 1 << 8,
    NoInputs = 1 << 9,
    NoDecoration = NoTitleBar | NoResize | NoScrollbar | NoCollapse
}
