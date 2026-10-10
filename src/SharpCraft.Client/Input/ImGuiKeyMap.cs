using ImGuiNET;
using Silk.NET.Input;

namespace SharpCraft.Client.Input;

/// <summary>
/// Maps Silk.NET keys onto ImGui keys.
/// </summary>
public static class ImGuiKeyMap
{
    private static readonly Dictionary<Key, ImGuiKey> _keys = BuildKeys();

    /// <summary>
    /// Looks up the ImGui key for a Silk.NET key.
    /// </summary>
    /// <param name="key">The Silk.NET key.</param>
    /// <param name="imGuiKey">The ImGui key, or <see cref="ImGuiKey.None"/> when ImGui has no such key.</param>
    /// <returns>Whether ImGui has the key.</returns>
    public static bool TryMap(Key key, out ImGuiKey imGuiKey) => _keys.TryGetValue(key, out imGuiKey);

    private static Dictionary<Key, ImGuiKey> BuildKeys()
    {
        var keys = new Dictionary<Key, ImGuiKey>
        {
            [Key.Tab] = ImGuiKey.Tab,
            [Key.Left] = ImGuiKey.LeftArrow,
            [Key.Right] = ImGuiKey.RightArrow,
            [Key.Up] = ImGuiKey.UpArrow,
            [Key.Down] = ImGuiKey.DownArrow,
            [Key.PageUp] = ImGuiKey.PageUp,
            [Key.PageDown] = ImGuiKey.PageDown,
            [Key.Home] = ImGuiKey.Home,
            [Key.End] = ImGuiKey.End,
            [Key.Insert] = ImGuiKey.Insert,
            [Key.Delete] = ImGuiKey.Delete,
            [Key.Backspace] = ImGuiKey.Backspace,
            [Key.Space] = ImGuiKey.Space,
            [Key.Enter] = ImGuiKey.Enter,
            [Key.Escape] = ImGuiKey.Escape,
            [Key.Apostrophe] = ImGuiKey.Apostrophe,
            [Key.Comma] = ImGuiKey.Comma,
            [Key.Minus] = ImGuiKey.Minus,
            [Key.Period] = ImGuiKey.Period,
            [Key.Slash] = ImGuiKey.Slash,
            [Key.Semicolon] = ImGuiKey.Semicolon,
            [Key.Equal] = ImGuiKey.Equal,
            [Key.LeftBracket] = ImGuiKey.LeftBracket,
            [Key.BackSlash] = ImGuiKey.Backslash,
            [Key.RightBracket] = ImGuiKey.RightBracket,
            [Key.GraveAccent] = ImGuiKey.GraveAccent,
            [Key.CapsLock] = ImGuiKey.CapsLock,
            [Key.ScrollLock] = ImGuiKey.ScrollLock,
            [Key.NumLock] = ImGuiKey.NumLock,
            [Key.PrintScreen] = ImGuiKey.PrintScreen,
            [Key.Pause] = ImGuiKey.Pause,
            [Key.KeypadDecimal] = ImGuiKey.KeypadDecimal,
            [Key.KeypadDivide] = ImGuiKey.KeypadDivide,
            [Key.KeypadMultiply] = ImGuiKey.KeypadMultiply,
            [Key.KeypadSubtract] = ImGuiKey.KeypadSubtract,
            [Key.KeypadAdd] = ImGuiKey.KeypadAdd,
            [Key.KeypadEnter] = ImGuiKey.KeypadEnter,
            [Key.KeypadEqual] = ImGuiKey.KeypadEqual,
            [Key.ShiftLeft] = ImGuiKey.LeftShift,
            [Key.ControlLeft] = ImGuiKey.LeftCtrl,
            [Key.AltLeft] = ImGuiKey.LeftAlt,
            [Key.SuperLeft] = ImGuiKey.LeftSuper,
            [Key.ShiftRight] = ImGuiKey.RightShift,
            [Key.ControlRight] = ImGuiKey.RightCtrl,
            [Key.AltRight] = ImGuiKey.RightAlt,
            [Key.SuperRight] = ImGuiKey.RightSuper,
            [Key.Menu] = ImGuiKey.Menu
        };

        for (var i = 0; i < 26; i++)
        {
            keys[Key.A + i] = ImGuiKey.A + i;
        }

        for (var i = 0; i < 10; i++)
        {
            keys[Key.Number0 + i] = ImGuiKey._0 + i;
            keys[Key.Keypad0 + i] = ImGuiKey.Keypad0 + i;
        }

        for (var i = 0; i < 12; i++)
        {
            keys[Key.F1 + i] = ImGuiKey.F1 + i;
        }

        return keys;
    }
}
