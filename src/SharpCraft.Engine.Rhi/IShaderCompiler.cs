namespace SharpCraft.Engine.Rhi;

/// <summary>
/// Compiles HLSL manifest entries to backend bytecode.
/// </summary>
public interface IShaderCompiler
{
    /// <summary>
    /// Compiles one manifest entry.
    /// </summary>
    /// <param name="entry">The entry to compile.</param>
    /// <param name="target">The bytecode format to produce.</param>
    /// <returns>The bytecode, diagnostics, and included files.</returns>
    ShaderCompileResult Compile(ShaderManifestEntry entry, ShaderTarget target);
}
