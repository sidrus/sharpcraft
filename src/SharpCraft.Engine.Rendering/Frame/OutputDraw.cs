using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The scene color the output transform reads and the display target it writes.
/// </summary>
/// <param name="SceneColor">The HDR scene color.</param>
/// <param name="Target">The imported display target.</param>
/// <param name="TargetFormat">The display target's format.</param>
public sealed record OutputDraw(TextureRef SceneColor, TextureRef Target, Format TargetFormat);
