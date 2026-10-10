using System.Numerics;

namespace SharpCraft.Engine.Rendering.Lighting;

/// <summary>
/// Assigns lights to one cluster on the CPU, the reference for the GPU cluster cull.
/// </summary>
public static class ClusterLightAssignment
{
    /// <summary>
    /// Returns, in ascending order, the indices of the lights whose sphere intersects the bounds, at most <see cref="ClusterGrid.MaxLightsPerCluster"/>.
    /// </summary>
    public static IReadOnlyList<int> Assign(ClusterBounds bounds, IReadOnlyList<ViewSpaceSphere> lights)
    {
        var assigned = new List<int>();
        for (var index = 0; index < lights.Count && assigned.Count < ClusterGrid.MaxLightsPerCluster; index++)
        {
            if (Intersects(bounds, lights[index]))
            {
                assigned.Add(index);
            }
        }

        return assigned;
    }

    private static bool Intersects(ClusterBounds bounds, ViewSpaceSphere sphere)
    {
        var closest = Vector3.Clamp(sphere.Center, bounds.Min, bounds.Max);
        return Vector3.DistanceSquared(closest, sphere.Center) <= sphere.Radius * sphere.Radius;
    }
}
