using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Drives the sun's direction and illuminance from the world clock. The angle runs 6 AM at PI,
/// noon at 1.5 PI, and 6 PM at 2 PI, with the sun rising in the east and setting in the west.
/// </summary>
public sealed class Sun(IWorldTime worldTime, ILightingSystem lightingSystem) : ILifecycle
{
    public void OnUpdate(double deltaTime)
    {
        var angle = worldTime.SunAngle;
        var direction = Vector3.Normalize(new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0.0f));

        lightingSystem.Sun.Direction = direction;
        lightingSystem.Sun.IlluminanceLux = DaylightModel.DirectNormalIlluminance(ElevationOf(direction));
    }

    /// <summary>Solar elevation above the horizon for the direction the sunlight travels.</summary>
    public static float ElevationOf(Vector3 direction) => MathF.Asin(Math.Clamp(-direction.Y, -1.0f, 1.0f));
}
