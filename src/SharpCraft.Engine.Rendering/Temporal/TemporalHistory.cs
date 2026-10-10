using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Temporal;

/// <summary>
/// The two persistent <see cref="Format.Rgba16Float"/> textures temporal antialiasing resolves into alternately, with the state that
/// says which one the next resolve reads and whether it holds a resolved frame.
/// </summary>
/// <param name="device">The device that owns the textures.</param>
public sealed class TemporalHistory(IGpuDevice device) : IDisposable
{
    private const int ConstantBufferAlignment = 256;

    private static readonly string[] _names = ["TAA history 0", "TAA history 1"];

    private TextureDesc? _desc;
    private TextureHandle[] _textures = [];
    private int _writeIndex;
    private float _previousPreExposure;

    /// <summary>
    /// The description both textures were created from.
    /// </summary>
    public TextureDesc Desc => _desc ?? throw NotPrepared();

    /// <summary>
    /// The texture the next resolve reads.
    /// </summary>
    public TextureHandle ReadTexture => FindTexture(1 - _writeIndex);

    /// <summary>
    /// The texture the next resolve writes.
    /// </summary>
    public TextureHandle WriteTexture => FindTexture(_writeIndex);

    /// <summary>
    /// The unjittered view-projection of the frame that wrote <see cref="ReadTexture"/>.
    /// </summary>
    public Matrix4x4 PreviousViewProjection { get; private set; }

    /// <summary>
    /// What <see cref="ReadTexture"/> holds.
    /// </summary>
    public TemporalHistoryState State { get; private set; }

    /// <summary>
    /// Creates both textures at the size on the first call. A later call at another size releases them through the device's release
    /// queue, creates new ones, and invalidates the history.
    /// </summary>
    /// <param name="size">The screen size the resolve runs at.</param>
    public void Prepare(Extent2D size)
    {
        if (_desc is { } current && current.Width == size.Width && current.Height == size.Height)
        {
            return;
        }

        ReleaseTextures();
        var desc = new TextureDesc(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource);
        _textures = [device.CreateTexture(desc, _names[0]), device.CreateTexture(desc, _names[1])];
        _desc = desc;
        _writeIndex = 0;
        State = TemporalHistoryState.Empty;
    }

    /// <summary>
    /// Makes the texture the resolve just wrote the next one read, records the resolve's view-projection and pre-exposure, and marks
    /// the history valid.
    /// </summary>
    /// <param name="viewProjection">The camera's unjittered view-projection in the resolved frame.</param>
    /// <param name="preExposure">The pre-exposure the resolved frame was shaded with.</param>
    public void Advance(Matrix4x4 viewProjection, float preExposure)
    {
        _writeIndex = 1 - _writeIndex;
        PreviousViewProjection = viewProjection;
        _previousPreExposure = preExposure;
        State = TemporalHistoryState.Resolved;
    }

    /// <summary>
    /// Returns the factor that rescales <see cref="ReadTexture"/> from the pre-exposure it was shaded with to the given one, or 1 when
    /// the history holds no resolved frame.
    /// </summary>
    /// <param name="preExposure">The pre-exposure of the frame being resolved.</param>
    public float CalculateHistoryScale(float preExposure) =>
        State == TemporalHistoryState.Resolved ? preExposure / _previousPreExposure : 1.0f;

    /// <summary>
    /// Empties the history, so the next resolve passes its frame through instead of blending a frame that is no longer the previous one.
    /// </summary>
    public void Invalidate() => State = TemporalHistoryState.Empty;

    /// <summary>
    /// Writes the resolve's constants into a constant-buffer-aligned upload allocation of the current frame.
    /// </summary>
    /// <param name="constants">The constants of one resolve.</param>
    /// <returns>The allocation to bind with <see cref="ICommandList.SetConstantBuffer"/>.</returns>
    public UploadAllocation WriteConstants(in TaaConstants constants)
    {
        var allocation = device.AllocateUpload(Marshal.SizeOf<TaaConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(allocation.Span, in constants);
        return allocation;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ReleaseTextures();
        _textures = [];
        _desc = null;
    }

    private static InvalidOperationException NotPrepared() => new("The TAA history has not been prepared at a size.");

    private TextureHandle FindTexture(int index) => _desc is null ? throw NotPrepared() : _textures[index];

    private void ReleaseTextures()
    {
        foreach (var texture in _textures)
        {
            device.Release(texture);
        }
    }
}
