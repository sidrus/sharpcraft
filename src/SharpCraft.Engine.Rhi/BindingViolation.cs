namespace SharpCraft.Engine.Rhi;

/// <summary>
/// One way a SPIR-V module breaks the binding model.
/// </summary>
/// <param name="Kind">The kind of violation.</param>
/// <param name="Name">The offending binding or push-constant block.</param>
public readonly record struct BindingViolation(BindingViolationKind Kind, string Name);
