using SharpCraft.Engine.Rendering.Lighting;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The frame-wide lighting resources that <see cref="Gpu.FrameConstants"/> carries to the shading passes.
/// </summary>
/// <param name="Shadows">The sun's cascaded shadow map, or null when receivers are fully lit.</param>
/// <param name="Ibl">The image-based lighting maps, or null when there are none.</param>
/// <param name="Clusters">The frame's clustered light lists, or null when the frame culls no lights.</param>
/// <param name="Occupancy">The occupancy clipmap, or null when the frame has none.</param>
/// <param name="FrameIndex">The scene frame counter, which rotates the sky visibility rays when temporal antialiasing is on.</param>
public sealed record FrameLighting(ShadowLighting? Shadows, IblMaps? Ibl, ClusterLightViews? Clusters, OccupancyLighting? Occupancy, int FrameIndex);
