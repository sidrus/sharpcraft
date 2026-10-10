using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Universe;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Finds where the game's sun stands at an hour of the day, through the game's <see cref="WorldTime"/> and <see cref="Sun"/>.
/// </summary>
public static class GameSun
{
    /// <summary>
    /// Returns the sun's elevation above the horizon in degrees at <paramref name="hour"/>, from 0 to 24.
    /// </summary>
    public static float CalculateElevationDegrees(float hour)
    {
        var worldTime = new WorldTime();
        worldTime.SetHour(hour);
        var lighting = new LightingSystem();
        new Sun(worldTime, lighting).OnUpdate(0.0);
        return float.RadiansToDegrees(Sun.ElevationOf(lighting.Sun.Direction));
    }
}
