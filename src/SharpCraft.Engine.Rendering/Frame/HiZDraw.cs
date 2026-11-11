using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.ScreenSpace;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// The inputs of the Hi-Z build.
/// </summary>
/// <param name="Depth">The reversed-Z depth the pyramid is built from, at the camera's screen size with <c>ShaderResource</c> usage.</param>
/// <param name="Buffer">The persistent pyramid the build writes.</param>
public sealed record HiZDraw(TextureRef Depth, HiZBuffer Buffer);
