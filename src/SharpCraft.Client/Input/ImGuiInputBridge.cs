using ImGuiNET;
using Silk.NET.Input;
using Silk.NET.Windowing;
using System.Numerics;

namespace SharpCraft.Client.Input;

/// <summary>
/// Feeds Silk.NET keyboard, mouse, scroll and text events, the window size, and the frame time into the current ImGui context.
/// </summary>
public sealed class ImGuiInputBridge : IDisposable
{
    private const float MinimumDeltaTime = 1e-5f;

    private readonly IInputContext _input;

    /// <summary>
    /// Subscribes to every keyboard and mouse of the input context.
    /// </summary>
    /// <param name="input">The window's input context.</param>
    public ImGuiInputBridge(IInputContext input)
    {
        _input = input;
        foreach (var keyboard in input.Keyboards)
        {
            keyboard.KeyDown += OnKeyDown;
            keyboard.KeyUp += OnKeyUp;
            keyboard.KeyChar += OnKeyChar;
        }

        foreach (var mouse in input.Mice)
        {
            mouse.MouseMove += OnMouseMove;
            mouse.MouseDown += OnMouseDown;
            mouse.MouseUp += OnMouseUp;
            mouse.Scroll += OnScroll;
        }
    }

    /// <summary>
    /// Sets the display size, framebuffer scale, and delta time for the next ImGui frame.
    /// </summary>
    /// <param name="window">The window ImGui draws into.</param>
    /// <param name="deltaTime">Seconds since the previous frame.</param>
    public static void PrepareFrame(IWindow window, float deltaTime)
    {
        var io = ImGui.GetIO();
        var size = window.Size;
        var framebuffer = window.FramebufferSize;

        io.DisplaySize = new Vector2(size.X, size.Y);
        if (size.X > 0 && size.Y > 0)
        {
            io.DisplayFramebufferScale = new Vector2((float)framebuffer.X / size.X, (float)framebuffer.Y / size.Y);
        }

        io.DeltaTime = Math.Max(deltaTime, MinimumDeltaTime);
    }

    /// <summary>
    /// Unsubscribes from every keyboard and mouse.
    /// </summary>
    public void Dispose()
    {
        foreach (var keyboard in _input.Keyboards)
        {
            keyboard.KeyDown -= OnKeyDown;
            keyboard.KeyUp -= OnKeyUp;
            keyboard.KeyChar -= OnKeyChar;
        }

        foreach (var mouse in _input.Mice)
        {
            mouse.MouseMove -= OnMouseMove;
            mouse.MouseDown -= OnMouseDown;
            mouse.MouseUp -= OnMouseUp;
            mouse.Scroll -= OnScroll;
        }
    }

    private static void OnKeyDown(IKeyboard keyboard, Key key, int scancode)
    {
        AddKeyEvent(keyboard, key, true);
    }

    private static void OnKeyUp(IKeyboard keyboard, Key key, int scancode)
    {
        AddKeyEvent(keyboard, key, false);
    }

    private static void AddKeyEvent(IKeyboard keyboard, Key key, bool down)
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.ModCtrl, keyboard.IsKeyPressed(Key.ControlLeft) || keyboard.IsKeyPressed(Key.ControlRight));
        io.AddKeyEvent(ImGuiKey.ModShift, keyboard.IsKeyPressed(Key.ShiftLeft) || keyboard.IsKeyPressed(Key.ShiftRight));
        io.AddKeyEvent(ImGuiKey.ModAlt, keyboard.IsKeyPressed(Key.AltLeft) || keyboard.IsKeyPressed(Key.AltRight));
        io.AddKeyEvent(ImGuiKey.ModSuper, keyboard.IsKeyPressed(Key.SuperLeft) || keyboard.IsKeyPressed(Key.SuperRight));

        if (ImGuiKeyMap.TryMap(key, out var imGuiKey))
        {
            io.AddKeyEvent(imGuiKey, down);
        }
    }

    private static void OnKeyChar(IKeyboard keyboard, char character)
    {
        ImGui.GetIO().AddInputCharacter(character);
    }

    private static void OnMouseMove(IMouse mouse, Vector2 position)
    {
        ImGui.GetIO().AddMousePosEvent(position.X, position.Y);
    }

    private static void OnMouseDown(IMouse mouse, MouseButton button)
    {
        AddMouseButtonEvent(button, true);
    }

    private static void OnMouseUp(IMouse mouse, MouseButton button)
    {
        AddMouseButtonEvent(button, false);
    }

    private static void AddMouseButtonEvent(MouseButton button, bool down)
    {
        if (button is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
        {
            ImGui.GetIO().AddMouseButtonEvent(ToImGuiMouseButton(button), down);
        }
    }

    private static int ToImGuiMouseButton(MouseButton button) => button switch
    {
        MouseButton.Left => 0,
        MouseButton.Right => 1,
        _ => 2
    };

    private static void OnScroll(IMouse mouse, ScrollWheel wheel)
    {
        ImGui.GetIO().AddMouseWheelEvent(wheel.X, wheel.Y);
    }
}
