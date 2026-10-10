namespace SharpCraft.Engine.Rhi;

/// <summary>
/// How a SPIR-V module breaks the binding model.
/// </summary>
public enum BindingViolationKind
{
    /// <summary>
    /// A descriptor binding outside the binding model's table.
    /// </summary>
    StrayBinding,

    /// <summary>
    /// A UAV counter binding, which the binding model forbids.
    /// </summary>
    CounterBinding,

    /// <summary>
    /// A push-constant block larger than 64 bytes.
    /// </summary>
    OversizedPushConstants
}
