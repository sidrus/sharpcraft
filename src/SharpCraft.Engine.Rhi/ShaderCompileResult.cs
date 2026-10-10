namespace SharpCraft.Engine.Rhi;

/// <summary>
/// The outcome of compiling one manifest entry for one target.
/// </summary>
/// <param name="Bytecode">The compiled shader, or <see langword="null"/> when the compile failed.</param>
/// <param name="Diagnostics">Every error and warning the compile produced.</param>
/// <param name="IncludedFiles">The full path of every file the entry included.</param>
public sealed record ShaderCompileResult(ShaderBytecode? Bytecode, IReadOnlyList<ShaderDiagnostic> Diagnostics, IReadOnlyList<string> IncludedFiles);
