using System.Numerics;

namespace SharpCraft.Engine.Rendering.IBL;

/// <summary>
/// Decides when the sun has moved far enough since the last image-based lighting bake to bake again.
/// </summary>
public sealed class IblBakeSchedule
{
    private const float SameDirectionCosine = 0.99985f;

    private Vector3? _baked;

    /// <summary>
    /// Returns whether to bake for the sun direction, and records the direction when it does.
    /// </summary>
    /// <param name="toSun">The direction toward the sun, of any length.</param>
    /// <returns>True on the first call and whenever the sun has moved about 1 degree or more since the last bake.</returns>
    public bool ShouldBake(Vector3 toSun)
    {
        var direction = Vector3.Normalize(toSun);
        if (_baked is { } baked && Vector3.Dot(direction, baked) > SameDirectionCosine)
        {
            return false;
        }

        _baked = direction;
        return true;
    }
}
