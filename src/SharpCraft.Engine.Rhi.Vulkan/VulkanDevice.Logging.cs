using Microsoft.Extensions.Logging;
using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

public sealed partial class VulkanDevice
{
    [LoggerMessage(LogLevel.Information, "Created Vulkan device on {adapterName} (software: {isSoftware})")]
    partial void LogDeviceCreated(string adapterName, bool isSoftware);

    [LoggerMessage(LogLevel.Error, "Vulkan device creation failed with {result}")]
    private static partial void LogCreationFailed(ILogger logger, VkResult result, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Vulkan validation was requested but VK_LAYER_KHRONOS_validation is not installed; continuing without validation")]
    partial void LogValidationLayerMissing();

    [LoggerMessage(LogLevel.Error, "Vulkan validation error: {message}")]
    partial void LogValidationError(string message);

    [LoggerMessage(LogLevel.Warning, "Vulkan validation warning: {message}")]
    partial void LogValidationWarning(string message);

    [LoggerMessage(LogLevel.Critical, "Vulkan device lost")]
    partial void LogDeviceLost();

    [LoggerMessage(LogLevel.Error, "Waiting for the Vulkan device to idle before disposal failed with {result}")]
    partial void LogDisposeWaitFailed(VkResult result);
}
