namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A descriptor binding reflected from a SPIR-V module.
/// </summary>
/// <param name="Set">The descriptor set.</param>
/// <param name="Binding">The binding within the set.</param>
/// <param name="Kind">The descriptor type.</param>
/// <param name="Name">The variable name DXC gave the binding.</param>
public readonly record struct ReflectedBinding(uint Set, uint Binding, DescriptorKind Kind, string Name);
