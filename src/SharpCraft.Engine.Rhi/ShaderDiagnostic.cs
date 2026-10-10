namespace SharpCraft.Engine.Rhi;

/// <summary>
/// A shader compiler message tied to a source location.
/// </summary>
/// <param name="File">The source file the message points at.</param>
/// <param name="Line">The 1-based line, or 0 when the message has no location.</param>
/// <param name="Column">The 1-based column, or 0 when the message has no location.</param>
/// <param name="Severity">Whether the message is an error or a warning.</param>
/// <param name="Message">The message text.</param>
public sealed record ShaderDiagnostic(string File, int Line, int Column, ShaderDiagnosticSeverity Severity, string Message);
