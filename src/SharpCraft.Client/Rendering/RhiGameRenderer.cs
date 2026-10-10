using ImGuiNET;
using Microsoft.Extensions.Logging;
using SharpCraft.Client.Gameplay;
using SharpCraft.Client.Input;
using SharpCraft.Client.Integrations.Steam;
using SharpCraft.Client.UI;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.UI;
using Silk.NET.Maths;
using System.Numerics;
using Rectangle = SharpCraft.Engine.Rhi.Rectangle;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The game renderer on the RHI. It clears the swapchain image to the sky color and draws every HUD through ImGui.
/// </summary>
/// <param name="session">The window, world, SDK and mods.</param>
/// <param name="device">The device created on the session's window, owned and disposed by the renderer.</param>
public sealed class RhiGameRenderer(GameSession session, IGpuDevice device) : IGameRenderer
{
    private static readonly Vector4 _skyColor = new(0.53f, 0.81f, 0.92f, 1.0f);

    private readonly RhiGuiTextureStore _textures = new(device);
    private readonly BackBufferTransitions _transitions = new();
    private ISwapchain? _swapchain;
    private ImGuiRenderer? _imGui;
    private nint _imGuiContext;
    private ImGuiInputBridge? _input;
    private HudManager? _huds;
    private Hotbar? _hotbar;
    private AvatarLoader? _avatarLoader;
    private GuiTextureId? _atlasTexture;
    private bool _disposed;

    /// <inheritdoc />
    public int PendingChunkMeshes => 0;

    /// <inheritdoc />
    public void Load(GameRendererSetup setup)
    {
        var window = session.Window;
        var sdk = session.Sdk;

        var swapchain = device.CreateSwapchain(new SwapchainDesc(ToExtent(window.FramebufferSize), sdk.GraphicsSettings.VSync));
        _swapchain = swapchain;

        _imGuiContext = ImGui.CreateContext();
        ImGui.SetCurrentContext(_imGuiContext);
        ImGui.GetIO().Fonts.AddFontDefault();
        _imGui = new ImGuiRenderer(
            device,
            new ImGuiRendererSetup(new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend), swapchain.Format));
        _input = new ImGuiInputBridge(setup.Input);

        _huds = setup.Huds;
        _hotbar = setup.Hotbar;

        _avatarLoader = new AvatarLoader(_textures, sdk.LoggerFactory.CreateLogger<AvatarLoader>());
        _avatarLoader.BeginLoadSteamAvatar();

        UploadAtlas();
    }

    /// <inheritdoc />
    public void Render(GameFrame frame)
    {
        var window = session.Window;
        var framebuffer = window.FramebufferSize;
        if (_swapchain is null || _imGui is null || _huds is null || _avatarLoader is null || framebuffer.X <= 0 || framebuffer.Y <= 0)
        {
            return;
        }

        _swapchain.VSync = session.Sdk.GraphicsSettings.VSync;

        var commands = device.BeginFrame();
        _textures.Commands = commands;
        _avatarLoader.ProcessPending();
        _imGui.PrepareFrame(commands);

        var image = _swapchain.AcquireNextImage();
        commands.Barrier([], [], [_transitions.ToRenderTarget(image)]);

        var size = _swapchain.Size;
        commands.BeginRendering(new RenderingDesc(
            [new ColorAttachment(image, LoadOp.Clear, StoreOp.Store, _skyColor)],
            new Rectangle(0, 0, size.Width, size.Height)));

        ImGuiInputBridge.PrepareFrame(window, (float)frame.DeltaTime);
        ImGui.NewFrame();
        _huds.Draw(frame.DeltaTime, frame.Hud with
        {
            Avatar = _avatarLoader
        });
        ImGui.Render();
        _imGui.Render(commands, ImGui.GetDrawData());

        commands.EndRendering();
        commands.Barrier([], [], [BackBufferTransitions.ToPresent(image)]);

        _textures.Commands = null;
        device.EndFrame(commands);
        _swapchain.Present();
    }

    /// <inheritdoc />
    public void Resize(Vector2D<int> size)
    {
        _swapchain?.Resize(ToExtent(session.Window.FramebufferSize));
    }

    /// <inheritdoc />
    public void PlaceTorch(Vector3 basePosition)
    {
    }

    /// <inheritdoc />
    public void ReloadContent()
    {
        UploadAtlas();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        device.WaitIdle();

        if (_atlasTexture is { } atlasTexture)
        {
            _textures.Release(atlasTexture);
            _atlasTexture = null;
        }

        _avatarLoader?.Dispose();
        _imGui?.Dispose();
        _input?.Dispose();
        if (_imGuiContext != nint.Zero)
        {
            ImGui.DestroyContext(_imGuiContext);
            _imGuiContext = nint.Zero;
        }

        _swapchain?.Dispose();
        device.Dispose();

        _disposed = true;
    }

    private void UploadAtlas()
    {
        var sdk = session.Sdk;
        var textures = sdk.Assets.All.ToList();
        if (_hotbar is null || textures.Count == 0)
        {
            return;
        }

        var atlas = AtlasPacker.Pack(textures);

        var commands = device.BeginFrame();
        _textures.Commands = commands;
        var atlasTexture = _textures.Upload(new RgbaImage(atlas.Width, atlas.Height, atlas.Diffuse));
        _textures.Commands = null;
        device.EndFrame(commands);

        if (_atlasTexture is { } previous)
        {
            _textures.Release(previous);
        }

        _atlasTexture = atlasTexture;
        sdk.Huds.RegisterHud(new HotbarHud(_hotbar, atlas, atlasTexture, sdk.Blocks));
    }

    private static Extent2D ToExtent(Vector2D<int> size) => new(size.X, size.Y);
}
