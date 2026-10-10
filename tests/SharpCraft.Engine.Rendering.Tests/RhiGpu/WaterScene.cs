using System.Numerics;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// One frame of the water pass tests.
/// </summary>
/// <param name="Eye">The camera position.</param>
/// <param name="Target">The point the camera looks at.</param>
/// <param name="Up">The camera's up direction.</param>
/// <param name="ClearColor">The scene color before any geometry.</param>
/// <param name="Opaque">The opaque quad drawn before the water, or null for none.</param>
/// <param name="WaterOrigins">The chunk origin of each flat water quad.</param>
/// <param name="UseSsr">Whether screen-space reflections are enabled.</param>
/// <param name="AerialPerspective">The atmosphere the frame's aerial perspective atlas is built from, or null for no aerial perspective.</param>
/// <param name="SunIlluminance">The pre-exposed sun illuminance, or null for the test class's own.</param>
/// <param name="NormalStrength">The wave normal strength, or null for the test class's own.</param>
/// <param name="ClearDepth">The reversed-Z depth the scene depth is cleared to, 0 for sky.</param>
/// <param name="IsUnderwater">Whether the frame's camera is in water.</param>
public sealed record WaterScene(
    Vector3 Eye,
    Vector3 Target,
    Vector3 Up,
    Vector4 ClearColor,
    OpaqueQuad? Opaque,
    IReadOnlyList<Vector3> WaterOrigins,
    bool UseSsr,
    AtmosphereSettings? AerialPerspective = null,
    float? SunIlluminance = null,
    float? NormalStrength = null,
    float ClearDepth = 0.0f,
    bool IsUnderwater = false);
