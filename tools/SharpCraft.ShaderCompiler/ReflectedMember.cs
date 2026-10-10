namespace SharpCraft.ShaderCompiler;

/// <summary>
/// One member of a reflected constant buffer struct.
/// </summary>
/// <param name="Name">The member name.</param>
/// <param name="Offset">The byte offset from the start of the struct.</param>
/// <param name="Size">The size in bytes, without trailing padding.</param>
public sealed record ReflectedMember(string Name, int Offset, int Size);
