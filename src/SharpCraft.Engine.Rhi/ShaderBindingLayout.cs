namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The descriptor bindings and push-constant block a SPIR-V module declares.
/// </summary>
/// <param name="Bindings">Every descriptor binding.</param>
/// <param name="PushConstantBytes">The size of the push-constant block, or 0 when there is none.</param>
/// <param name="PushConstantName">The name of the push-constant block, or empty when there is none.</param>
public sealed record ShaderBindingLayout(IReadOnlyList<ReflectedBinding> Bindings, int PushConstantBytes, string PushConstantName);
