using Microsoft.Extensions.Logging;
using SharpCraft.Client.Rendering;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Sdk.UI;
using Steamworks;

namespace SharpCraft.Client.Integrations.Steam;

public sealed partial class AvatarLoader(RhiGuiTextureStore textures, ILogger<AvatarLoader> logger) : IDisposable, IAvatarProvider
{
    private readonly object _pendingLock = new();
    private PendingAvatar? _pending;

    public string Name => SteamClient.IsValid ? SteamClient.Name : "Unknown";

    public GuiTextureId? AvatarTextureId
    {
        get; private set;
    }

    public bool IsValid => SteamClient.IsValid;

    public void BeginLoadSteamAvatar()
    {
        if (!SteamClient.IsValid)
        {
            return;
        }

        _ = FetchAvatarAsync();
    }

    /// <summary>
    /// Uploads a fetched avatar image through the texture store. Call where the store may upload.
    /// </summary>
    public void ProcessPending()
    {
        PendingAvatar? pending;
        lock (_pendingLock)
        {
            pending = _pending;
            _pending = null;
        }

        if (pending is not PendingAvatar image)
        {
            return;
        }

        if (AvatarTextureId is { } previous)
        {
            textures.Release(previous);
        }

        AvatarTextureId = textures.Upload(new RgbaImage((int)image.Width, (int)image.Height, image.Data));
    }

    private async Task FetchAvatarAsync()
    {
        try
        {
            // Fetch the Medium avatar (64x64). Large (124x124) is also available.
            var image = await SteamFriends.GetMediumAvatarAsync(SteamClient.SteamId);

            if (image.HasValue)
            {
                lock (_pendingLock)
                {
                    _pending = new PendingAvatar(image.Value.Data, image.Value.Width, image.Value.Height);
                }
            }
        }
        catch (Exception ex)
        {
            AvatarFetchFailed(logger, ex);
        }
    }

    private readonly record struct PendingAvatar(byte[] Data, uint Width, uint Height);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (AvatarTextureId is { } texture)
        {
            textures.Release(texture);
            AvatarTextureId = null;
        }

        _disposed = true;
    }

    private bool _disposed;
}
