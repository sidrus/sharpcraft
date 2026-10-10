using System.Numerics;
using ImGuiNET;
using SharpCraft.Engine.Rhi;
using RhiBlendMode = SharpCraft.Engine.Rhi.BlendMode;
using RhiCullMode = SharpCraft.Engine.Rhi.CullMode;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// Draws ImGui draw data through the RHI with one vertex-pulling pipeline.
/// </summary>
public sealed class ImGuiRenderer : IDisposable
{
    private const int VertexStride = 20;
    private const int IndexSize = sizeof(ushort);
    private const int UploadAlignment = 4;

    private readonly IGpuDevice _device;
    private readonly TextureUploader _uploader;
    private readonly PipelineHandle _pipeline;
    private UploadedTexture? _font;

    /// <summary>
    /// Creates the ImGui pipeline for one color target format.
    /// </summary>
    /// <param name="device">The device.</param>
    /// <param name="setup">The shaders and the target format.</param>
    public ImGuiRenderer(IGpuDevice device, ImGuiRendererSetup setup)
    {
        _device = device;
        _uploader = new TextureUploader(device);
        _pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(
                setup.Shaders.Load("imgui_vs"),
                setup.Shaders.Load("imgui_ps"),
                [setup.TargetFormat],
                RhiCullMode.None,
                RhiBlendMode.AlphaBlend),
            nameof(ImGuiRenderer));
    }

    /// <summary>
    /// Converts a sampled view into the texture id ImGui carries, for <c>ImGui.Image</c>.
    /// </summary>
    /// <param name="view">The sampled view's heap index.</param>
    /// <returns>The texture id.</returns>
    public static nint ToTextureId(BindlessIndex view) => (nint)view.Value;

    /// <summary>
    /// On its first call, uploads the font atlas of the current ImGui context and declares vertex offset support.
    /// Call every frame before <c>ImGui.NewFrame</c> and outside a rendering scope.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    public void PrepareFrame(ICommandList commands)
    {
        if (_font is not null)
        {
            return;
        }

        var io = ImGui.GetIO();
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
        io.Fonts.GetTexDataAsRGBA32(out nint pixels, out var width, out var height, out var bytesPerPixel);

        var font = new byte[width * height * bytesPerPixel];
        unsafe
        {
            new ReadOnlySpan<byte>((void*)pixels, font.Length).CopyTo(font);
        }

        var uploaded = _uploader.Upload(commands, new RgbaImage(width, height, font));
        io.Fonts.SetTexID(ToTextureId(uploaded.View));
        _font = uploaded;
    }

    /// <summary>
    /// Records the draw data. Call inside the rendering scope of the target.
    /// </summary>
    /// <param name="commands">The frame's command list.</param>
    /// <param name="drawData">The draw data from <c>ImGui.GetDrawData</c>.</param>
    public void Render(ICommandList commands, ImDrawDataPtr drawData)
    {
        var displaySize = drawData.DisplaySize;
        if (drawData.TotalIdxCount == 0 || displaySize.X <= 0 || displaySize.Y <= 0)
        {
            return;
        }

        var displayPosition = drawData.DisplayPos;
        var framebufferScale = drawData.FramebufferScale;
        var framebuffer = new Extent2D((int)(displaySize.X * framebufferScale.X), (int)(displaySize.Y * framebufferScale.Y));
        var transform = new ImGuiViewportTransform(displayPosition, framebufferScale, framebuffer);

        var (vertices, indices) = UploadGeometry(drawData);

        commands.SetPipeline(_pipeline);
        commands.SetViewport(new Viewport(0, 0, framebuffer.Width, framebuffer.Height, 0, 1));
        commands.SetIndexBuffer(indices.Buffer, IndexFormat.UInt16, indices.Offset);

        var constants = new ImGuiConstants
        {
            Scale = new Vector2(2.0f / displaySize.X, -2.0f / displaySize.Y),
            Translate = new Vector2(
                -1.0f - (2.0f * displayPosition.X / displaySize.X),
                1.0f + (2.0f * displayPosition.Y / displaySize.Y)),
            VertexBufferIndex = vertices.RawView.Value
        };

        var listVertexBase = 0;
        var listIndexBase = 0;
        for (var listIndex = 0; listIndex < drawData.CmdListsCount; listIndex++)
        {
            var list = drawData.CmdLists[listIndex];
            for (var commandIndex = 0; commandIndex < list.CmdBuffer.Size; commandIndex++)
            {
                var command = list.CmdBuffer[commandIndex];
                var scissor = ClipRectScissor.Convert(command.ClipRect, transform);
                if (scissor.Width == 0 || scissor.Height == 0)
                {
                    continue;
                }

                constants.VertexByteOffset = (uint)(vertices.Offset + ((listVertexBase + command.VtxOffset) * VertexStride));
                constants.TextureIndex = (uint)command.TextureId;

                commands.SetScissor(scissor);
                commands.PushConstants(constants);
                commands.DrawIndexed((int)command.ElemCount, 1, listIndexBase + (int)command.IdxOffset, 0, 0);
            }

            listVertexBase += list.VtxBuffer.Size;
            listIndexBase += list.IdxBuffer.Size;
        }
    }

    /// <summary>
    /// Releases the font texture and its view.
    /// </summary>
    public void Dispose()
    {
        if (_font is { } font)
        {
            _device.Release(font.View);
            _device.Release(font.Texture);
            _font = null;
        }
    }

    private unsafe (UploadAllocation Vertices, UploadAllocation Indices) UploadGeometry(ImDrawDataPtr drawData)
    {
        var vertices = _device.AllocateUpload(drawData.TotalVtxCount * VertexStride, UploadAlignment);
        var indices = _device.AllocateUpload(drawData.TotalIdxCount * IndexSize, UploadAlignment);
        var vertexTarget = vertices.Span;
        var indexTarget = indices.Span;
        for (var listIndex = 0; listIndex < drawData.CmdListsCount; listIndex++)
        {
            var list = drawData.CmdLists[listIndex];

            var vertexBytes = new ReadOnlySpan<byte>((void*)list.VtxBuffer.Data, list.VtxBuffer.Size * VertexStride);
            vertexBytes.CopyTo(vertexTarget);
            vertexTarget = vertexTarget[vertexBytes.Length..];

            var indexBytes = new ReadOnlySpan<byte>((void*)list.IdxBuffer.Data, list.IdxBuffer.Size * IndexSize);
            indexBytes.CopyTo(indexTarget);
            indexTarget = indexTarget[indexBytes.Length..];
        }

        return (vertices, indices);
    }
}
