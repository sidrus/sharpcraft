namespace SharpCraft.Engine.Rhi;

/// <summary>
/// How serious a shader compiler message is.
/// </summary>
public enum ShaderDiagnosticSeverity
{
    /// <summary>
    /// The compile failed.
    /// </summary>
    Error,

    /// <summary>
    /// The compile succeeded with a message.
    /// </summary>
    Warning
}
