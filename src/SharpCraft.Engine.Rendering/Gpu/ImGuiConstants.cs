using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of <c>Passes/ImGui.hlsl</c>, mirroring <c>Shared/ImGuiConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ImGuiConstants
{
    /// <summary>
    /// Multiplies a display position into clip space.
    /// </summary>
    public Vector2 Scale;

    /// <summary>
    /// Added to the scaled position.
    /// </summary>
    public Vector2 Translate;

    /// <summary>
    /// The heap index of the raw view over the vertex upload.
    /// </summary>
    public uint VertexBufferIndex;

    /// <summary>
    /// The byte offset of the draw's first vertex in that view.
    /// </summary>
    public uint VertexByteOffset;

    /// <summary>
    /// The heap index of the sampled texture.
    /// </summary>
    public uint TextureIndex;
}
