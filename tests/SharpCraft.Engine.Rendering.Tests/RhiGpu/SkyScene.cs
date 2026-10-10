using System.Numerics;
using SharpCraft.Engine.Rendering.Pipeline;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// The inputs of one <see cref="SkyPassTests"/> frame.
/// </summary>
/// <param name="SunElevationDegrees">The sun's elevation above the horizon, in the XY plane.</param>
/// <param name="ViewDirection">The camera's view direction from the origin.</param>
/// <param name="Atmosphere">The atmosphere settings.</param>
/// <param name="AdaptedExposure">The adapted exposure the frame is pre-exposed by, or null for the daylight model's.</param>
public sealed record SkyScene(float SunElevationDegrees, Vector3 ViewDirection, AtmosphereSettings Atmosphere, float? AdaptedExposure);
