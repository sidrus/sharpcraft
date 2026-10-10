using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Graph;

namespace SharpCraft.Engine.Rendering.SkyVisibility;

/// <summary>
/// One frame's sky visibility inputs.
/// </summary>
/// <param name="Lighting">The clipmap view and level bounds the frame constants carry.</param>
/// <param name="Upload">The clipmap buffer this frame's occupancy upload writes, or null in a frame without an upload.</param>
public sealed record SkyVisibilityFrame(OccupancyLighting Lighting, BufferRef? Upload);
