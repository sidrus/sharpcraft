namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// A capability the Direct3D 12 backend requires of an adapter.
/// </summary>
internal enum D3D12Requirement
{
    /// <summary>
    /// Feature level 12_0.
    /// </summary>
    FeatureLevel12_0,

    /// <summary>
    /// Shader Model 6.6.
    /// </summary>
    ShaderModel6_6,

    /// <summary>
    /// Resource binding tier 3.
    /// </summary>
    ResourceBindingTier3,

    /// <summary>
    /// Enhanced barriers.
    /// </summary>
    EnhancedBarriers
}
