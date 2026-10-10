using System.Runtime.InteropServices;
using System.Text;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Converts between managed strings and the null-terminated UTF-8 strings Vulkan uses.
/// </summary>
internal static unsafe class NullTerminatedUtf8
{
    /// <summary>
    /// Returns the UTF-8 bytes of a string followed by a null terminator.
    /// </summary>
    public static byte[] Encode(string text) => Encoding.UTF8.GetBytes(text + '\0');

    /// <summary>
    /// Returns the string a null-terminated UTF-8 pointer holds.
    /// </summary>
    public static string Decode(byte* text) =>
        Encoding.UTF8.GetString(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));
}
