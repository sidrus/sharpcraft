using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// What a pass's execute lambda records with: the command list and the graph's physical resources.
/// </summary>
public sealed class PassContext(ICommandList commands, GraphResourceTable resources)
{
    /// <summary>
    /// The command list the pass records into.
    /// </summary>
    public ICommandList Commands { get; } = commands;

    /// <summary>
    /// The physical resources behind the graph's references.
    /// </summary>
    public GraphResourceTable Resources { get; } = resources;

    /// <summary>
    /// Returns the physical texture behind a reference.
    /// </summary>
    public TextureHandle Texture(TextureRef texture) => Resources.Texture(texture);

    /// <summary>
    /// Returns the physical buffer behind a reference.
    /// </summary>
    public BufferHandle Buffer(BufferRef buffer) => Resources.Buffer(buffer);

    /// <summary>
    /// Returns the whole-texture shader resource view behind a reference.
    /// </summary>
    public BindlessIndex Bindless(TextureRef texture) => Resources.Bindless(texture);
}
