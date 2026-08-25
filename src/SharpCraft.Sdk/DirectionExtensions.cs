using System.Numerics;

namespace SharpCraft.Sdk;

/// <summary>
/// Axis helpers for <see cref="Direction"/>.
/// </summary>
public static class DirectionExtensions
{
    private static readonly Vector3[] _normals =
    [
        Vector3.UnitY,
        -Vector3.UnitY,
        -Vector3.UnitZ,
        Vector3.UnitZ,
        Vector3.UnitX,
        -Vector3.UnitX
    ];

    /// <summary>
    /// Gets the outward unit vector for the direction.
    /// </summary>
    public static Vector3 Normal(this Direction direction) => _normals[(int)direction];
}
