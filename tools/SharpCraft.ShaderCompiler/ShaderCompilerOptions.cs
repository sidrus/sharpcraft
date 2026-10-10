namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Where <see cref="DxcShaderCompiler"/> finds sources and which configuration it compiles.
/// </summary>
/// <param name="SourceRoot">The directory manifest entry sources are relative to.</param>
/// <param name="IncludeDirectories">Directories searched for includes after the including file's directory.</param>
/// <param name="Debug">Whether to embed debug information instead of optimizing.</param>
public sealed record ShaderCompilerOptions(string SourceRoot, IReadOnlyList<string> IncludeDirectories, bool Debug);
