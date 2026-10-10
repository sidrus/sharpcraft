namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The descriptor type of a binding reflected from a SPIR-V module.
/// </summary>
public enum DescriptorKind
{
    /// <summary>
    /// A sampled image.
    /// </summary>
    SampledImage,

    /// <summary>
    /// A storage image.
    /// </summary>
    StorageImage,

    /// <summary>
    /// A storage buffer.
    /// </summary>
    StorageBuffer,

    /// <summary>
    /// A sampler.
    /// </summary>
    Sampler,

    /// <summary>
    /// A uniform buffer.
    /// </summary>
    UniformBuffer,

    /// <summary>
    /// Any descriptor type the binding model does not use.
    /// </summary>
    Other
}
