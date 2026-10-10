using SharpCraft.Client.UI;
using SharpCraft.Engine.Rendering.Cameras;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// The per-frame state the game hands its renderer.
/// </summary>
/// <param name="Camera">The player camera.</param>
/// <param name="InterpolationAlpha">How far the frame lies between the last two fixed steps, from 0 to 1.</param>
/// <param name="DeltaTime">Seconds since the previous frame.</param>
/// <param name="Hud">The game-owned part of the HUD context; the renderer adds what it owns.</param>
public readonly record struct GameFrame(ICamera Camera, float InterpolationAlpha, double DeltaTime, HudContext Hud);
