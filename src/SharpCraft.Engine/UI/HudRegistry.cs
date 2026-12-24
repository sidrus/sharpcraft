using SharpCraft.Sdk;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.UI;

/// <summary>
/// The single store of registered HUD elements. Both compiled <see cref="IHud"/> instances and
/// draw-callback registrations land in one list, so consumers iterate a single collection.
/// </summary>
public sealed class HudRegistry : IHudRegistry
{
    private readonly List<IHud> _huds = [];
    private readonly Dictionary<string, ISharpCraftSdk> _owners = [];

    /// <summary>
    /// Gets every registered HUD, in registration order.
    /// </summary>
    public IReadOnlyList<IHud> RegisteredHuds => _huds;

    /// <inheritdoc />
    public void RegisterHud(string name, Action<double> drawAction)
    {
        RegisterHud(new CallbackHud(name, drawAction));
    }

    /// <inheritdoc />
    public void RegisterHud(IHud hud)
    {
        _owners.Remove(hud.Name);
        var registered = _huds.FindIndex(existing => existing.Name == hud.Name);
        if (registered >= 0)
        {
            _huds[registered] = hud;
            return;
        }

        _huds.Add(hud);
    }

    /// <summary>
    /// Registers a HUD element that draws with the SDK view of the mod that owns it.
    /// </summary>
    public void RegisterHud(IHud hud, ISharpCraftSdk owner)
    {
        RegisterHud(hud);
        _owners[hud.Name] = owner;
    }

    /// <summary>
    /// Gets the SDK view of the mod that registered a HUD, or null when the game registered it.
    /// </summary>
    public ISharpCraftSdk? FindOwner(IHud hud) => _owners.GetValueOrDefault(hud.Name);

    private sealed class CallbackHud(string name, Action<double> drawAction) : IHud
    {
        public string Name { get; } = name;

        public void Draw(double deltaTime, IGui gui, IHudContext context)
        {
            drawAction(deltaTime);
        }

        public void OnAwake()
        {
        }

        public void OnUpdate(double deltaTime)
        {
        }
    }
}