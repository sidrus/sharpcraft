using SharpCraft.Sdk;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.UI;

/// <summary>
/// Registers one mod's HUDs together with that mod's SDK view, so each HUD draws with its own mod's view.
/// </summary>
public sealed class ModHudRegistry(HudRegistry huds, ISharpCraftSdk owner) : IHudRegistry
{
    /// <inheritdoc />
    public void RegisterHud(string name, Action<double> drawAction)
    {
        huds.RegisterHud(name, drawAction);
    }

    /// <inheritdoc />
    public void RegisterHud(IHud hud)
    {
        huds.RegisterHud(hud, owner);
    }
}