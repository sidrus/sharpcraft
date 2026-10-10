using Microsoft.Extensions.Logging;
using Vortice.Direct3D12.Debug;

namespace SharpCraft.Engine.Rhi.D3D12;

public sealed partial class D3D12Device
{
    [LoggerMessage(LogLevel.Warning, "Agility SDK device factory unavailable (HRESULT 0x{result:X8}); using the inbox Direct3D 12 runtime")]
    private static partial void LogAgilityUnavailable(ILogger logger, int result);

    [LoggerMessage(LogLevel.Warning, "Direct3D 12 debug layer unavailable (HRESULT 0x{result:X8}); continuing without validation")]
    private static partial void LogDebugLayerUnavailable(ILogger logger, int result);

    [LoggerMessage(LogLevel.Warning, "ID3D12InfoQueue1 unavailable; validation messages are not routed to the log")]
    private static partial void LogInfoQueueUnavailable(ILogger logger);

    [LoggerMessage(LogLevel.Error, "Direct3D 12 device creation failed")]
    private static partial void LogCreationFailed(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Information, "Direct3D 12 device created on {adapter} (Agility SDK: {agility})")]
    private static partial void LogDeviceCreated(ILogger logger, string adapter, bool agility);

    [LoggerMessage(LogLevel.Error, "Direct3D 12 validation {id}: {description}")]
    private partial void LogValidationError(MessageId id, string description);

    [LoggerMessage(LogLevel.Warning, "Direct3D 12 validation {id}: {description}")]
    private partial void LogValidationWarning(MessageId id, string description);

    [LoggerMessage(LogLevel.Debug, "Direct3D 12 validation {id}: {description}")]
    private partial void LogValidationInfo(MessageId id, string description);

    [LoggerMessage(LogLevel.Critical, "Direct3D 12 device removed (HRESULT 0x{reason:X8})")]
    private partial void LogDeviceRemoved(int reason);
}
