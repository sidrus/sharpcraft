using Silk.NET.Maths;
using System.Numerics;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Draws the game into its window: the world, placed models, and every HUD through ImGui.
/// </summary>
public interface IGameRenderer : IDisposable
{
    /// <summary>
    /// Gets the number of chunks waiting for a mesh build or upload.
    /// </summary>
    int PendingChunkMeshes
    {
        get;
    }

    /// <summary>
    /// Creates the graphics device and every GPU resource, and registers the renderer-owned HUDs.
    /// </summary>
    void Load(GameRendererSetup setup);

    /// <summary>
    /// Draws one frame, HUDs last.
    /// </summary>
    void Render(GameFrame frame);

    /// <summary>
    /// Adapts to a new framebuffer size in pixels.
    /// </summary>
    void Resize(Vector2D<int> size);

    /// <summary>
    /// Adds a torch model whose base sits at <paramref name="basePosition"/>.
    /// </summary>
    void PlaceTorch(Vector3 basePosition);

    /// <summary>
    /// Rebuilds the GPU resources derived from mod content after the mods re-register.
    /// </summary>
    void ReloadContent();
}
