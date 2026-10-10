namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A compiled shader for the device's backend: DXIL on Direct3D 12, SPIR-V on Vulkan.
/// </summary>
/// <param name="Code">The compiled module.</param>
/// <param name="EntryPoint">The entry point name.</param>
public sealed record ShaderBytecode(byte[] Code, string EntryPoint);
