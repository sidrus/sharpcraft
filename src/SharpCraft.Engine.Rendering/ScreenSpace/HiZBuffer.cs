using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.ScreenSpace;

/// <summary>
/// The persistent <see cref="Format.R32Float"/> Hi-Z depth pyramid, with an unordered-access view of each mip.
/// </summary>
/// <param name="device">The device that owns the texture and its views.</param>
public sealed class HiZBuffer(IGpuDevice device) : IDisposable
{
    private const string Name = "Hi-Z";

    private TextureDesc? _desc;
    private TextureHandle _texture;
    private BindlessIndex[] _mipViews = [];

    /// <summary>
    /// The pyramid texture.
    /// </summary>
    public TextureHandle Texture => _desc is null ? throw NotPrepared() : _texture;

    /// <summary>
    /// The description <see cref="Texture"/> was created from.
    /// </summary>
    public TextureDesc Desc => _desc ?? throw NotPrepared();

    /// <summary>
    /// The number of mips in the pyramid.
    /// </summary>
    public int MipCount => Desc.MipLevels;

    /// <summary>
    /// The unordered-access view of each mip, starting at mip 0.
    /// </summary>
    public IReadOnlyList<BindlessIndex> MipViews => _desc is null ? throw NotPrepared() : _mipViews;

    /// <summary>
    /// Creates the texture and its views at the size on the first call. A later call at another size releases them through the
    /// device's release queue and creates new ones.
    /// </summary>
    /// <param name="size">The size of the depth the pyramid is built from.</param>
    public void Prepare(Extent2D size)
    {
        if (_desc is { } current && current.Width == size.Width && current.Height == size.Height)
        {
            return;
        }

        Release();
        var desc = new TextureDesc(
            size.Width,
            size.Height,
            HiZPyramid.CalculateMipCount(size),
            Format.R32Float,
            TextureUsage.ShaderResource | TextureUsage.UnorderedAccess);
        var texture = device.CreateTexture(desc, Name);
        _mipViews = Enumerable.Range(0, desc.MipLevels)
            .Select(mip => device.CreateUnorderedAccessView(texture, new TextureViewDesc(Format.R32Float, mip, 1)))
            .ToArray();
        _texture = texture;
        _desc = desc;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Release();
        _mipViews = [];
        _desc = null;
    }

    private static InvalidOperationException NotPrepared() => new("The Hi-Z buffer has not been prepared at a size.");

    private void Release()
    {
        if (_desc is null)
        {
            return;
        }

        foreach (var view in _mipViews)
        {
            device.Release(view);
        }

        device.Release(_texture);
    }
}
