using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Resolves a uniform scene, a uniform bloom, and an exposure buffer holding a known gain through the built <c>fullscreen_vs</c> and
/// <c>output_ps</c> into a 4 by 4 <see cref="Format.Rgba8Unorm"/> target.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class OutputTransformProbe(IGpuDevice device)
{
    private const int Size = 4;
    private const int GainSize = sizeof(float);
    private const int UploadAlignment = 16;
    private const uint BloomFlag = 1;

    private static readonly TextureState _pixelRead = new(BarrierSync.PixelShading, BarrierAccess.ShaderResource, TextureLayout.ShaderResource);
    private static readonly BufferDesc _exposureDesc = new(GainSize, 0, BufferUsage.ShaderResource | BufferUsage.CopyDest, MemoryKind.DeviceLocal);

    /// <summary>
    /// Resolves the case and returns every color channel of every texel in row-major order.
    /// </summary>
    public IReadOnlyList<float> Resolve(OutputTransformCase outputCase)
    {
        var probe = new GpuProbe(device);
        var shaders = new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend);
        var scene = CreateUniformTexture(probe, outputCase.SceneLuminance);
        var bloom = CreateUniformTexture(probe, outputCase.BloomLuminance);
        var exposure = device.CreateBuffer(_exposureDesc, "Output transform exposure");

        var commands = device.BeginFrame();
        var gain = device.AllocateUpload(GainSize, UploadAlignment);
        MemoryMarshal.Write(gain.Span, outputCase.Gain);
        commands.CopyBuffer(gain.Buffer, gain.Offset, exposure, 0, GainSize);
        commands.Barrier(
            [],
            [new BufferBarrier(exposure, BarrierSync.Copy, BarrierSync.PixelShading, BarrierAccess.CopyDest, BarrierAccess.ShaderResource)],
            [scene.TransitionTo(_pixelRead), bloom.TransitionTo(_pixelRead)]);
        device.EndFrame(commands);

        var sceneView = device.CreateShaderResourceView(scene.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var bloomView = device.CreateShaderResourceView(bloom.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var exposureView = device.CreateShaderResourceView(exposure, new BufferViewDesc(BufferViewKind.Raw, 0, GainSize));
        var target = new ProbeRenderTarget(probe, new ProbeTargetSize(Size, Size, Format.Rgba8Unorm));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(shaders.Load("fullscreen_vs"), shaders.Load("output_ps"), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque),
            "Output transform");
        var constants = new OutputConstants
        {
            SceneTextureIndex = sceneView.Value,
            Exposure = 1.0f,
            InverseScreenSize = new Vector2(1.0f / Size),
            ExposureIndex = exposureView.Value,
            BloomIndex = bloomView.Value,
            BloomStrength = outputCase.BloomStrength,
            Flags = outputCase.BloomStrength > 0.0f ? BloomFlag : 0
        };

        var display = target.Draw(pipeline, constants);
        device.Release(pipeline);
        device.Release(sceneView);
        device.Release(bloomView);
        device.Release(exposureView);
        device.Release(scene.Handle);
        device.Release(bloom.Handle);
        device.Release(exposure);
        target.Release();
        return display.SelectMany(texel => new[] { texel.X, texel.Y, texel.Z }).ToList();
    }

    private static ProbeTexture CreateUniformTexture(GpuProbe probe, float value)
    {
        var texture = probe.CreateTexture(new TextureDesc(Size, Size, 1, Format.Rgba32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var texels = Enumerable.Repeat(new Vector4(value, value, value, 1.0f), Size * Size).ToArray();
        probe.WriteTexture(texture, [MemoryMarshal.AsBytes(texels.AsSpan()).ToArray()]);
        return texture;
    }
}
