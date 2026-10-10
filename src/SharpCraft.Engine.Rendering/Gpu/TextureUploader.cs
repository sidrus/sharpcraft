using SharpCraft.Engine.Rhi;
using RhiFormat = SharpCraft.Engine.Rhi.Format;
using RhiTextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Uploads CPU images into sampled RGBA8 textures through the frame's upload ring.
/// </summary>
/// <param name="device">The device that owns the textures and the upload ring.</param>
public sealed class TextureUploader(IGpuDevice device)
{
    private const int PlacementAlignment = 512;

    private static readonly SubresourceRange _firstMip = new(0, 1);
    private static readonly TextureViewDesc _view = new(RhiFormat.Rgba8Unorm, 0, 1);

    /// <summary>
    /// Records the copy of an image into a new texture and leaves it readable by pixel shaders.
    /// Call outside a rendering scope.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    /// <param name="image">The image.</param>
    /// <returns>The texture and its sampled view.</returns>
    public UploadedTexture Upload(ICommandList commands, RgbaImage image)
    {
        var texture = device.CreateTexture(
            new TextureDesc(image.Width, image.Height, 1, RhiFormat.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest),
            nameof(UploadedTexture));

        var rowBytes = image.Width * 4;
        var rowPitch = TextureCopy.RowPitch(RhiFormat.Rgba8Unorm, image.Width);
        var upload = device.AllocateUpload(rowPitch * image.Height, PlacementAlignment);
        for (var row = 0; row < image.Height; row++)
        {
            image.Pixels
                .AsSpan(row * rowBytes, rowBytes)
                .CopyTo(upload.Span[(row * rowPitch)..]);
        }

        commands.Barrier(
            [],
            [],
            [
                new TextureBarrier(
                    texture,
                    BarrierSync.None,
                    BarrierSync.Copy,
                    BarrierAccess.NoAccess,
                    BarrierAccess.CopyDest,
                    RhiTextureLayout.Undefined,
                    RhiTextureLayout.CopyDest,
                    _firstMip,
                    Discard: true)
            ]);
        commands.CopyBufferToTexture(upload, texture, new TextureRegion(0, 0, 0, image.Width, image.Height));
        commands.Barrier(
            [],
            [],
            [
                new TextureBarrier(
                    texture,
                    BarrierSync.Copy,
                    BarrierSync.PixelShading,
                    BarrierAccess.CopyDest,
                    BarrierAccess.ShaderResource,
                    RhiTextureLayout.CopyDest,
                    RhiTextureLayout.ShaderResource,
                    _firstMip,
                    Discard: false)
            ]);

        return new UploadedTexture(texture, device.CreateShaderResourceView(texture, _view));
    }
}
