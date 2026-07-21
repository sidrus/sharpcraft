using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.UI;
using Silk.NET.OpenGL;
using Steamworks;

namespace SharpCraft.Client.Integrations.Steam;

public sealed partial class AvatarLoader(GL gl, ILogger<AvatarLoader> logger) : IDisposable, IAvatarProvider
{
    private readonly object _pendingLock = new();
    private PendingAvatar? _pending;

    public uint? AvatarTexture
    {
        get; private set;
    }

    public string Name => SteamClient.IsValid ? SteamClient.Name : "Unknown";
    public IntPtr? AvatarTextureId => AvatarTexture.HasValue ? (IntPtr)AvatarTexture.Value : null;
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
    /// Uploads a fetched avatar image to a GL texture. Must be called on the GL thread.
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

        if (AvatarTexture.HasValue)
        {
            gl.DeleteTexture(AvatarTexture.Value);
        }

        AvatarTexture = CreateTextureFromRgba(image.Data, image.Width, image.Height);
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

    private uint CreateTextureFromRgba(byte[] data, uint width, uint height)
    {
        var handle = gl.GenTexture();
        gl.BindTexture(TextureTarget.Texture2D, handle);

        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.ClampToEdge);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.Linear);
        gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);

        unsafe
        {
            fixed (byte* ptr = data)
            {
                gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, ptr);
            }
        }

        return handle;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool _)
    {
        if (_disposed)
        {
            return;
        }

        if (AvatarTexture.HasValue)
        {
            gl.DeleteTexture(AvatarTexture.Value);
            AvatarTexture = null;
        }

        _disposed = true;
    }

    ~AvatarLoader()
    {
        Dispose(false);
    }

    private bool _disposed;
}