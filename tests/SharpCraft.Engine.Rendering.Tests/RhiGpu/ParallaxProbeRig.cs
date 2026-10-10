using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Draws the full-screen entries of <c>ParallaxProbe.hlsl</c> into <see cref="Size"/> by <see cref="Size"/> <c>Rgba32Float</c> targets and reads them back.
/// </summary>
/// <param name="probe">The probe over the device under test.</param>
public sealed class ParallaxProbeRig(GpuProbe probe)
{
    /// <summary>
    /// The width and height of every target in pixels.
    /// </summary>
    public const int Size = 4;

    private const int ConstantBufferAlignment = 256;

    private static readonly ShaderManifestEntry _vertex = new("parallax_probe_vs", "ParallaxProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _framePixel = new("parallax_probe_frame_ps", "ParallaxProbe.hlsl", "PSFrame", ShaderStage.Pixel, []);
    private static readonly ShaderManifestEntry _tracePixel = new("parallax_probe_trace_ps", "ParallaxProbe.hlsl", "PSTrace", ShaderStage.Pixel, []);
    private static readonly Format[] _frameFormats = [Format.Rgba32Float, Format.Rgba32Float];
    private static readonly Format[] _traceFormats = [Format.Rgba32Float];
    private static readonly byte[] _flatNormal = [128, 128, 255];
    private static readonly TextureState _pixelRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);

    /// <summary>
    /// Draws <c>PSFrame</c> and returns the tangents and the bitangents in row-major order.
    /// </summary>
    /// <param name="constants">The constants, with <see cref="ParallaxProbeConstants.HeightIndex"/> unused.</param>
    /// <returns>The tangent texels at index 0 and the bitangent texels at index 1.</returns>
    public Vector4[][] DrawFrame(ParallaxProbeConstants constants) => Draw(new GraphicsPipelineDesc(probe.CompileShader(_vertex), probe.CompileShader(_framePixel), _frameFormats, CullMode.None, BlendMode.Opaque), constants);

    /// <summary>
    /// Uploads a flat normal map array with the given heights, draws <c>PSTrace</c> over it, and returns the traced uvs in x and y in row-major order.
    /// </summary>
    /// <param name="heightLayers">Each layer's alpha rows, all of the same width and height.</param>
    /// <param name="constants">The constants, with <see cref="ParallaxProbeConstants.HeightIndex"/> replaced by the uploaded array's view.</param>
    /// <returns>The traced uv texels.</returns>
    public Vector4[] Trace(IReadOnlyList<byte[][]> heightLayers, ParallaxProbeConstants constants)
    {
        var device = probe.Device;
        var rows = heightLayers[0];
        var width = rows[0].Length;
        var texture = probe.CreateTexture(new TextureDesc(width, rows.Length, 1, Format.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest, TextureDimension.Texture2D, heightLayers.Count));
        probe.WriteLayers(texture, heightLayers
            .Select(layer => (IReadOnlyList<byte[]>)[CreateNormalTexels(layer)])
            .ToList());
        var view = device.CreateShaderResourceView(texture.Handle, new TextureViewDesc(Format.Rgba8Unorm, 0, 1, TextureViewDimension.Texture2DArray, 0, heightLayers.Count));
        var commands = device.BeginFrame();
        commands.Barrier([], [], [texture.TransitionTo(_pixelRead)]);
        device.EndFrame(commands);

        var texels = Draw(new GraphicsPipelineDesc(probe.CompileShader(_vertex), probe.CompileShader(_tracePixel), _traceFormats, CullMode.None, BlendMode.Opaque), constants with { HeightIndex = view.Value });
        device.Release(view);
        device.Release(texture.Handle);
        return texels[0];
    }

    private static byte[] CreateNormalTexels(byte[][] alphaRows) => alphaRows
        .SelectMany(row => row)
        .SelectMany(alpha => (byte[])[.. _flatNormal, alpha])
        .ToArray();

    private Vector4[][] Draw(GraphicsPipelineDesc desc, ParallaxProbeConstants constants)
    {
        var device = probe.Device;
        var area = new Rectangle(0, 0, Size, Size);
        var targets = desc.ColorFormats
            .Select(format => probe.CreateTexture(new TextureDesc(Size, Size, 1, format, TextureUsage.RenderTarget | TextureUsage.CopySource)))
            .ToList();
        var pipeline = device.CreateGraphicsPipeline(desc, "Parallax probe");

        var commands = device.BeginFrame();
        commands.Barrier([], [], targets.Select(target => target.TransitionTo(TextureState.RenderTarget)).ToArray());
        commands.BeginRendering(new RenderingDesc(targets.Select(target => new ColorAttachment(target.Handle, LoadOp.Clear, StoreOp.Store, Vector4.Zero)).ToList(), area));
        var upload = device.AllocateUpload(Marshal.SizeOf<ParallaxProbeConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(upload.Span, in constants);
        commands.SetPipeline(pipeline);
        commands.SetConstantBuffer(upload);
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);

        var texels = targets
            .Select(target => probe.ReadTexture(target, new TextureRegion(0, 0, 0, Size, Size)))
            .ToArray();
        device.Release(pipeline);
        foreach (var target in targets)
        {
            device.Release(target.Handle);
        }

        return texels;
    }
}
