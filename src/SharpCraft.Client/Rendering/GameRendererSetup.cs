using SharpCraft.Client.Gameplay;
using SharpCraft.Client.UI;
using Silk.NET.Input;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The game objects a renderer needs when it loads.
/// </summary>
/// <param name="Input">The window's input context, which the ImGui backend reads.</param>
/// <param name="Huds">The HUD manager whose HUDs the renderer draws each frame.</param>
/// <param name="Hotbar">The player's hotbar, drawn by the hotbar HUD the renderer registers.</param>
public sealed record GameRendererSetup(IInputContext Input, HudManager Huds, Hotbar Hotbar);
