using Microsoft.Extensions.Logging;
using SharpCraft.Client.Controllers;
using SharpCraft.Client.Gameplay;
using SharpCraft.Client.Input;
using SharpCraft.Client.Rendering;
using SharpCraft.Client.UI;
using SharpCraft.Client.Universe;
using SharpCraft.Engine.Diagnostics;
using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Physics;
using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.UI;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using Steamworks;
using System.Numerics;

namespace SharpCraft.Client;

public sealed partial class Game : IDisposable
{
    private readonly World _world;
    private readonly WorldCommandQueue _worldCommands;
    private readonly IWindow _window;
    private readonly RhiGameRenderer _renderer;

    private readonly ILogger<Game> _logger;
    private readonly ISharpCraftSdk _sdk;
    private readonly ModLoader _modLoader;
    private InputManager? _input;
    private KeyboardMouseInputProvider? _inputProvider;
    private HudManager? _hudManager;
    private DiagnosticsManager? _diagnosticsManager;
    private readonly LightingSystem _lightSystem;
    private readonly LifecycleManager _lifecycleManager;
    private WorldTime? _worldTime;
    private Sun? _sun;
    private ICamera? _camera;
    private LocalPlayerController? _playerController;
    private int _torchCount;

    private const double FixedDeltaTime = 1.0 / 60.0;
    private static readonly Vector3 _defaultSpawn = new(1, 65, -6);
    private double _accumulator;
    private WorldStreamer? _worldStreamer;
    private readonly ScenePreset? _scene;
    private readonly int? _smokeFrames;

    /// <summary>
    /// Creates the game over a session and its renderer, fixed to <paramref name="scene"/> when one is given.
    /// </summary>
    /// <param name="session">The window, world, SDK and mods.</param>
    /// <param name="renderer">The renderer that draws every frame.</param>
    /// <param name="scene">The debug scene preset, or null for free play.</param>
    /// <param name="smokeFrames">The number of frames to render before closing, or null to run until the player quits.</param>
    public Game(GameSession session, RhiGameRenderer renderer, ScenePreset? scene, int? smokeFrames)
    {
        _scene = scene;
        _smokeFrames = smokeFrames;
        _world = session.World;
        _worldCommands = session.WorldCommands;
        _sdk = session.Sdk;
        _modLoader = session.ModLoader;
        _renderer = renderer;
        _logger = _sdk.LoggerFactory.CreateLogger<Game>();
        _lightSystem = (LightingSystem)_sdk.Lighting;
        _lifecycleManager = new LifecycleManager();

        _window = session.Window;
        _window.Load += OnLoad;
        _window.Update += OnUpdate;
        _window.Render += OnRender;
        _window.FramebufferResize += OnFramebufferResize;
        _window.Closing += Dispose;
    }

    private void OnFramebufferResize(Vector2D<int> size)
    {
        _renderer.Resize(size);
    }

    private void OnLoad()
    {
        try
        {
            if (SteamClient.IsValid)
            {
                SteamFriends.SetRichPresence("status", "Exploring SharpCraft");
            }

            InitializeSystems();
            RegisterInputHandlers();
        }
        catch (Exception e)
        {
            LogGameLoadFailed(e);
            Exit();
        }
    }

    private void OnUpdate(double deltaTime)
    {
        SteamClient.RunCallbacks();

        _lifecycleManager.Update(deltaTime);

        var player = _scene is null ? _playerController : null;
        if (_input?.Mouse.Cursor.CursorMode == CursorMode.Raw)
        {
            player?.OnUpdate(deltaTime);
        }

        _accumulator += deltaTime;

        while (_accumulator >= FixedDeltaTime)
        {
            _worldCommands.ApplyPending(_world);
            _lifecycleManager.FixedUpdate(FixedDeltaTime);
            player?.OnFixedUpdate(FixedDeltaTime);

            _accumulator -= FixedDeltaTime;
        }

        UpdateWorldChunks();

        if (_diagnosticsManager is not null)
        {
            var loadedChunks = _world.GetLoadedChunks().Count();
            var activeLights = _lightSystem.GetActivePointLights().Count() + 1;
            var velocity = _playerController?.Entity.Velocity.Length() ?? 0f;

            _diagnosticsManager.Update(deltaTime, loadedChunks, _renderer.PendingChunkMeshes, activeLights, velocity, _worldTime?.FormattedTime ?? string.Empty);
        }

        _hudManager?.OnUpdate(deltaTime);
        _input?.PostUpdate();
    }

    private void UpdateWorldChunks()
    {
        if (_playerController is null || _worldStreamer is null)
        {
            return;
        }

        _worldStreamer.Update(_playerController.Entity.Position, _sdk.GraphicsSettings.RenderDistance);
    }

    private void OnRender(double deltaTime)
    {
        if (_camera is null || _hudManager is null)
        {
            return;
        }

        _lifecycleManager.Render(deltaTime);

        var alpha = (float)(_accumulator / FixedDeltaTime);
        var hud = new HudContext(_playerController, _lightSystem, _sdk, _modLoader.LoadedMods, _diagnosticsManager);

        _renderer.Render(new GameFrame(_camera, alpha, deltaTime, hud));
        RenderedFrames++;

        if (RenderedFrames == _smokeFrames)
        {
            Exit();
        }
    }

    /// <summary>
    /// Gets the number of frames rendered since the game started.
    /// </summary>
    public int RenderedFrames
    {
        get; private set;
    }

    private void InitializeSystems()
    {
        var inputContext = _window.CreateInput();
        _input = new InputManager(inputContext);
        _inputProvider = new KeyboardMouseInputProvider(inputContext);

        if (_sdk.Huds is not HudRegistry hudRegistry)
        {
            throw new InvalidOperationException("Huds registry must be a HudRegistry.");
        }

        _hudManager = new HudManager(inputContext, hudRegistry);
        _hudManager.Initialize();

        _diagnosticsManager = new DiagnosticsManager();

        var settingsPanel = hudRegistry.RegisteredHuds
            .OfType<IInteractiveHud>()
            .FirstOrDefault(h => h.Name == "GraphicsSettingsHud");
        _worldStreamer = new WorldStreamer((renderDistance, position) => Task.Run(async () =>
        {
            try
            {
                await _world.GenerateAsync(renderDistance, position);
                _world.UnloadChunks(position, renderDistance + 1); // +1 to give some buffer
            }
            catch (Exception ex)
            {
                LogWorldUpdateTaskFailed(ex);
                // Don't rethrow - allow game to continue with current chunks
            }
        }));

        if (settingsPanel != null)
        {
            settingsPanel.OnVisibilityChanged += () =>
            {
                // Force a world update when settings are closed, in case RenderDistance changed
                if (!settingsPanel.IsVisible)
                {
                    _worldStreamer.ForceRefresh();
                }
            };
        }

        var physics = new PhysicsSystem(_world);
        var spawn = new Transform
        {
            Position = _scene?.Position ?? _defaultSpawn,
            Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -(_scene?.Yaw ?? 0f) * MathF.PI / 180f)
        };
        var entity = new PhysicsEntity(spawn, physics);
        var hotbar = new Hotbar([.. _sdk.Blocks.All.Select(entry => entry.Key)]);

        _renderer.Load(new GameRendererSetup(inputContext, _hudManager, hotbar));

        _camera = new FirstPersonCamera(entity, Vector3.UnitY * 1.6f) { Pitch = _scene?.Pitch ?? 0f };
        _playerController = new LocalPlayerController(entity, _camera, _world, _inputProvider, _sdk.Blocks, hotbar);

        _worldTime = new WorldTime { DayDurationInMinutes = 5f };
        if (_scene is not null)
        {
            ApplyScene(_scene, _worldTime);
        }

        _lightSystem.WorldTime = _worldTime;
        _sun = new Sun(_worldTime, _lightSystem);

        _lifecycleManager.Register(_input);
        _lifecycleManager.Register(_hudManager);
        _lifecycleManager.Register(_worldTime);
        _lifecycleManager.Register(_sun);

        _lifecycleManager.Start();
    }

    private void ApplyScene(ScenePreset scene, WorldTime worldTime)
    {
        worldTime.SetHour(scene.Hour);
        worldTime.IsPaused = true;

        if (scene.ClearedRegion is { } region)
        {
            for (var x = (int)region.Min.X; x < (int)region.Max.X; x++)
            {
                for (var y = (int)region.Min.Y; y < (int)region.Max.Y; y++)
                {
                    for (var z = (int)region.Min.Z; z < (int)region.Max.Z; z++)
                    {
                        _world.RemoveBlock(x, y, z);
                    }
                }
            }
        }

        LogSceneApplied(scene.Name);
    }

    private void RegisterInputHandlers()
    {
        if (_input == null || _smokeFrames is not null)
        {
            return;
        }

        _input.Mouse.Cursor.CursorMode = CursorMode.Raw;
        _input.Keyboard.KeyUp += (_, key, _) => HandleGlobalKeys(key);
        _input.Mouse.MouseDown += (_, button) => HandleMouseDown(button);
        _input.Mouse.Scroll += (_, wheel) => HandleScroll(wheel);
    }

    private bool IsPlayingWithPointerLocked => _playerController != null && _input?.Mouse.Cursor.CursorMode == CursorMode.Raw;

    private void HandleGlobalKeys(Key key)
    {
        if (_input == null)
        {
            return;
        }

        if (key == Key.Escape)
        {
            _window.Close();
        }

        if (key == Key.T)
        {
            PlaceTorch();
        }

        if (key >= Key.Number1 && key <= Key.Number9)
        {
            _playerController?.Hotbar.Select(key - Key.Number1);
        }

        if (key == Key.F6)
        {
            ReloadContent();
        }
    }

    private void ReloadContent()
    {
        try
        {
            _modLoader.EnableMods();
            _renderer.ReloadContent();

            var chunkCount = 0;
            foreach (var chunk in _world.GetLoadedChunks())
            {
                chunk.MarkDirty();
                chunkCount++;
            }

            LogContentReloaded(_sdk.Blocks.Count, chunkCount);
        }
        catch (Exception ex)
        {
            LogContentReloadFailed(ex);
        }
    }

    private void HandleMouseDown(MouseButton button)
    {
        if (!IsPlayingWithPointerLocked || _playerController is null)
        {
            return;
        }

        switch (button)
        {
            case MouseButton.Left:
                _playerController.BreakBlock();
                break;
            case MouseButton.Right:
                _playerController.PlaceBlock();
                break;
        }
    }

    private void HandleScroll(ScrollWheel wheel)
    {
        if (!IsPlayingWithPointerLocked || _playerController is null || wheel.Y == 0f)
        {
            return;
        }

        _playerController.Hotbar.Cycle(wheel.Y > 0f ? 1 : -1);
    }

    /// <summary>
    /// Places a torch on the block the player is currently standing on: a 3D torch model rises from
    /// the block's top face, and a warm point light is registered so it illuminates the surroundings.
    /// </summary>
    private void PlaceTorch()
    {
        if (_playerController == null)
        {
            return;
        }

        // Only place on a real surface — not mid-jump, and not over air/water/lava.
        if (!TorchPlacement.CanPlace(_playerController.BlockBelow.IsSolid, _playerController.IsSwimming, _playerController.IsUnderwater))
        {
            return;
        }

        var basePos = TorchPlacement.BasePosition(_playerController.Entity.Position);

        _renderer.PlaceTorch(basePos);
        _torchCount++;

        _lightSystem.AddPointLight(new PointLightData(
            Position: basePos + new Vector3(0f, 0.55f, 0f), // at the flame
            Color: new Vector3(1.0f, 0.55f, 0.2f),
            LuminousFlux: 100.0f,
            Range: 12.0f));

        LogTorchPlaced(basePos.X, basePos.Y, basePos.Z, _torchCount);
    }

    public void Run()
    {
        if (_window.IsInitialized)
        {
            OnLoad();
        }

        _window.Run();
    }

    private void Exit() => _window.Close();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _renderer.Dispose();
        _hudManager?.Dispose();
        _input?.Dispose();

        _disposed = true;
    }

    private bool _disposed;
}
