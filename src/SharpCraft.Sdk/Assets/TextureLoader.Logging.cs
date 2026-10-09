using Microsoft.Extensions.Logging;

namespace SharpCraft.Sdk.Assets;

public static partial class TextureLoader
{
    [LoggerMessage(LogLevel.Warning, "Required texture {path} was not found")]
    private static partial void RequiredTextureMissing(ILogger logger, string path);
}
