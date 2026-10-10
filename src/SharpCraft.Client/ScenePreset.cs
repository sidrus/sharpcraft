using SharpCraft.Sdk.Physics.Collision;
using System.Numerics;

namespace SharpCraft.Client;

/// <summary>
/// A fixed world seed, time of day, and camera pose for comparing renderers frame for frame.
/// </summary>
/// <param name="Name">The value of <c>--scene</c> that selects the preset.</param>
/// <param name="Seed">The world seed.</param>
/// <param name="Hour">The hour of the day, from 0 to 24.</param>
/// <param name="Position">The player entity's position. The camera sits 1.6 meters above it.</param>
/// <param name="Yaw">The heading in degrees, where 0 faces north (-Z) and 90 faces east (+X).</param>
/// <param name="Pitch">The camera pitch in degrees, positive upward.</param>
public sealed record ScenePreset(string Name, int Seed, float Hour, Vector3 Position, float Yaw, float Pitch)
{
    /// <summary>
    /// The block region cleared to air when the preset is applied, with integer corners and an exclusive maximum.
    /// </summary>
    public Aabb? ClearedRegion { get; init; }
}
