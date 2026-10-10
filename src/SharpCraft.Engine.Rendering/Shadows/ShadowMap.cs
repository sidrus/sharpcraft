using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Shadows;

/// <summary>
/// The sun's persistent cascade texture array, one <see cref="Format.D32Float"/> layer per cascade, and its sampled view.
/// </summary>
public sealed class ShadowMap : IDisposable
{
    private const int ConstantBufferAlignment = 256;

    private readonly IGpuDevice _device;

    /// <summary>
    /// Creates the texture array and its <see cref="TextureViewDimension.Texture2DArray"/> view over every cascade.
    /// </summary>
    /// <param name="device">The device that owns the texture.</param>
    public ShadowMap(IGpuDevice device)
    {
        _device = device;
        Desc = new TextureDesc(
            (int)ShadowMapSettings.MapSize,
            (int)ShadowMapSettings.MapSize,
            1,
            Format.D32Float,
            TextureUsage.DepthStencil | TextureUsage.ShaderResource,
            TextureDimension.Texture2D,
            ShadowMapSettings.CascadeCount);
        Texture = device.CreateTexture(Desc, "Shadow map");
        View = device.CreateShaderResourceView(
            Texture,
            new TextureViewDesc(Format.D32Float, 0, 1, TextureViewDimension.Texture2DArray, 0, ShadowMapSettings.CascadeCount));
    }

    /// <summary>
    /// The cascade texture array.
    /// </summary>
    public TextureHandle Texture { get; }

    /// <summary>
    /// The description <see cref="Texture"/> was created from.
    /// </summary>
    public TextureDesc Desc { get; }

    /// <summary>
    /// The sampled view over every cascade, which shaders read as <c>Texture2DArray&lt;float&gt;</c>.
    /// </summary>
    public BindlessIndex View { get; }

    /// <summary>
    /// Writes one cascade's <see cref="ShadowViewConstants"/> into a constant-buffer-aligned upload allocation of the current frame.
    /// </summary>
    /// <param name="viewProjection">The cascade's reversed-depth light-space matrix.</param>
    /// <returns>The allocation to bind with <see cref="ICommandList.SetConstantBuffer"/>.</returns>
    public UploadAllocation WriteViewConstants(Matrix4x4 viewProjection)
    {
        var constants = new ShadowViewConstants { ViewProjection = viewProjection };
        var allocation = _device.AllocateUpload(Marshal.SizeOf<ShadowViewConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(allocation.Span, in constants);
        return allocation;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.Release(View);
        _device.Release(Texture);
    }
}
