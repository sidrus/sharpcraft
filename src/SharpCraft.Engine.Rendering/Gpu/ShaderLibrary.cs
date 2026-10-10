using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Loads the build's compiled shaders by manifest name for one backend.
/// </summary>
/// <param name="shaderRoot">The output <c>Shaders</c> directory holding <c>shaders.json</c>, <c>Dxil</c>, and <c>Spirv</c>.</param>
/// <param name="backend">The backend whose bytecode to load.</param>
public sealed class ShaderLibrary(string shaderRoot, GpuBackend backend)
{
    private readonly ShaderManifest _manifest = ShaderManifest.Load(Path.Combine(shaderRoot, "shaders.json"));

    /// <summary>
    /// Reads one compiled shader.
    /// </summary>
    /// <param name="name">The manifest name, such as <c>imgui_vs</c>.</param>
    /// <returns>The backend's bytecode and the entry point.</returns>
    public ShaderBytecode Load(string name)
    {
        var entry = _manifest.Shaders.FirstOrDefault(shader => shader.Name == name)
            ?? throw new KeyNotFoundException($"Shader '{name}' is not in the manifest.");

        var path = backend switch
        {
            GpuBackend.D3D12 => Path.Combine(shaderRoot, "Dxil", $"{name}.dxil"),
            GpuBackend.Vulkan => Path.Combine(shaderRoot, "Spirv", $"{name}.spv"),
            _ => throw new ArgumentOutOfRangeException(nameof(backend), backend, null)
        };

        return new ShaderBytecode(File.ReadAllBytes(path), entry.EntryPoint);
    }
}
