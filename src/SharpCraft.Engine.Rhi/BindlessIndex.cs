namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A slot in the shader-visible resource heap, read in HLSL through <c>ResourceDescriptorHeap[i]</c>.
/// </summary>
/// <param name="Value">The heap index, identical on both backends.</param>
public readonly record struct BindlessIndex(uint Value);
