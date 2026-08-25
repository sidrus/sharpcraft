using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.UI;

/// <summary>
/// The single store of registered HUD elements. Both compiled <see cref="IHud"/> instances and
/// draw-callback registrations land in one list, so consumers iterate a single collection.
/// </summary>
public sealed class HudRegistry : IHudRegistry
{
    private readonly List<IHud> _huds = [];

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
        var registered = _huds.FindIndex(existing => existing.Name == hud.Name);
        if (registered >= 0)
        {
            _huds[registered] = hud;
            return;
        }

        _huds.Add(hud);
    }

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