using SharpCraft.Client.Input;
using SharpCraft.Client.UI.Chat;
using SharpCraft.Engine.UI;
using SharpCraft.Sdk.Lifecycle;
using SharpCraft.Sdk.UI;
using Silk.NET.Input;

namespace SharpCraft.Client.UI;

public sealed class HudManager : ILifecycle, IDisposable
{
    private readonly IInputContext _input;
    private bool _disposed;
    private readonly HudRegistry _registry;
    private readonly IGui _gui;
    private readonly Keymap _keymap = new();

    private IReadOnlyList<IHud> Huds => _registry.RegisteredHuds;

    public ChatHud? Chat => GetHud<ChatHud>();

    public HudManager(IInputContext input, HudRegistry registry)
    {
        _input = input;
        _registry = registry;
        _gui = new ImGuiGui();
        input.Keyboards[0].KeyUp += OnKeyUp;
    }

    public void OnAwake()
    {
    }

    public void Initialize()
    {
        // Client-specific HUDs register into the same store the mods used.
        _registry.RegisterHud(new ChatHud());
        _registry.RegisterHud(new AtmosphereControlHud());

        _keymap.Bind(Key.F3, () => ToggleInteractiveHud("GraphicsSettingsHud"));
        _keymap.Bind(Key.F4, () => ToggleInteractiveHud("DeveloperHud"));
        _keymap.Bind(Key.F5, () => ToggleInteractiveHud("AtmosphereControl"));
        _keymap.Bind(Key.AltLeft, ToggleCursorMode);

        // Any HUD that can open a menu drives the cursor mode.
        foreach (var interactiveHud in Huds.OfType<IInteractiveHud>())
        {
            interactiveHud.OnVisibilityChanged += UpdateCursorMode;
        }

        UpdateCursorMode();
    }

    private void OnKeyUp(IKeyboard keyboard, Key key, int scancode)
    {
        _keymap.Handle(key);

        if (Chat is { IsTyping: false })
        {
            switch (key)
            {
                case Key.Enter:
                    Chat.StartTyping();
                    break;
                case Key.Slash:
                    Chat.StartTyping("/");
                    break;
            }
        }
    }

    private void UpdateCursorMode()
    {
        var mouse = _input.Mice[0];

        var isAnyMenuVisible = Huds
            .OfType<IInteractiveHud>()
            .Any(h => h.IsVisible);

        if (isAnyMenuVisible)
        {
            mouse.Cursor.CursorMode = CursorMode.Normal;
        }
        else
        {
            mouse.Cursor.CursorMode = CursorMode.Raw;
        }
        OnCursorModeChanged?.Invoke();
    }

    private void ToggleCursorMode()
    {
        var mouse = _input.Mice[0];

        var isAnyMenuVisible = Huds
            .OfType<IInteractiveHud>()
            .Any(h => h.IsVisible);

        if (isAnyMenuVisible)
        {
            mouse.Cursor.CursorMode = CursorMode.Normal;
        }
        else
        {
            mouse.Cursor.CursorMode = mouse.Cursor.CursorMode == CursorMode.Raw ? CursorMode.Normal : CursorMode.Raw;
        }
        OnCursorModeChanged?.Invoke();
    }

    public event Action? OnCursorModeChanged;

    private T? GetHud<T>() where T : class => Huds
        .OfType<T>()
        .FirstOrDefault();

    private void ToggleInteractiveHud(string name)
    {
        var hud = Huds.OfType<IInteractiveHud>().FirstOrDefault(h => h.Name == name);
        if (hud != null)
        {
            hud.IsVisible = !hud.IsVisible;
        }
    }

    public void OnUpdate(double deltaTime)
    {
        foreach (var hud in Huds)
        {
            hud.OnUpdate(deltaTime);
        }
    }

    /// <summary>
    /// Draws every registered HUD into the current ImGui frame, in registration order, giving each mod's HUD that mod's SDK view.
    /// </summary>
    public void Draw(double deltaTime, HudContext context)
    {
        foreach (var hud in Huds)
        {
            hud.Draw(deltaTime, _gui, context with { Sdk = _registry.FindOwner(hud) ?? context.Sdk });
        }
    }

    public void OnDestroy()
    {
        Dispose();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                var disposableHuds = Huds.OfType<IDisposable>();
                foreach (var disposableHud in disposableHuds)
                {
                    disposableHud.Dispose();
                }
            }

            _disposed = true;
        }
    }
}
