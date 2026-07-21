using Microsoft.Extensions.Logging;

namespace SharpCraft.Client.Integrations.Steam;

public partial class AvatarLoader
{
    [LoggerMessage(LogLevel.Warning, "Failed to fetch Steam avatar")]
    private static partial void AvatarFetchFailed(ILogger logger, Exception ex);
}
