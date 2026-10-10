using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using RhiFormat = SharpCraft.Engine.Rhi.Format;
using RhiTextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Uploads mipmapped RGBA8 texture arrays through the frame's upload ring.
/// </summary>
/// <param name="device">The device that owns the textures and the upload ring.</param>
public sealed class TextureArrayUploader(IGpuDevice device)
{
    private const int TexelBytes = 4;

    /// <summary>
    /// Copies every layer and mip of an array into a new texture and leaves it readable by pixel shaders, in as many frames as
    /// the upload ring needs. Call outside a frame.
    /// </summary>
    /// <param name="data">The layers and mips.</param>
    /// <param name="format">The four-byte RGBA format of the texture and its view, <see cref="RhiFormat.Rgba8UnormSrgb"/> for sRGB-encoded color.</param>
    /// <param name="name">The texture's debug name.</param>
    /// <returns>The texture and its array view over every mip and layer.</returns>
    /// <exception cref="UploadRingExhaustedException">One subresource does not fit in an empty upload slice.</exception>
    public UploadedTexture Upload(TextureArrayData data, RhiFormat format, string name)
    {
        var texture = device.CreateTexture(
            new TextureDesc(
                data.Size,
                data.Size,
                data.Mips.Count,
                format,
                TextureUsage.ShaderResource | TextureUsage.CopyDest,
                TextureDimension.Texture2D,
                data.LayerCount),
            name);
        var everySubresource = new SubresourceRange(0, data.Mips.Count, 0, data.LayerCount);

        var commands = device.BeginFrame();
        try
        {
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
                        everySubresource,
                        Discard: true)
                ]);
            for (var mip = 0; mip < data.Mips.Count; mip++)
            {
                var size = Math.Max(data.Size >> mip, 1);
                var rowBytes = size * TexelBytes;
                var rowPitch = TextureCopy.RowPitch(format, size);
                for (var layer = 0; layer < data.LayerCount; layer++)
                {
                    if (device.MeasureUploadSpace(TextureCopy.PlacementAlignment) < rowPitch * size)
                    {
                        device.EndFrame(commands);
                        commands = device.BeginFrame();
                    }

                    var upload = device.AllocateUpload(rowPitch * size, TextureCopy.PlacementAlignment);
                    for (var row = 0; row < size; row++)
                    {
                        data.Mips[mip]
                            .AsSpan(((layer * size) + row) * rowBytes, rowBytes)
                            .CopyTo(upload.Span[(row * rowPitch)..]);
                    }

                    commands.CopyBufferToTexture(upload, texture, new TextureRegion(mip, 0, 0, size, size, layer));
                }
            }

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
                        everySubresource,
                        Discard: false)
                ]);
        }
        finally
        {
            device.EndFrame(commands);
        }

        var view = device.CreateShaderResourceView(
            texture,
            new TextureViewDesc(format, 0, data.Mips.Count, TextureViewDimension.Texture2DArray, 0, data.LayerCount));
        return new UploadedTexture(texture, view);
    }
}
