using System.Numerics;
using Bogus;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

/// <summary>
/// A color target, a depth target, and a <c>DepthQuad.hlsl</c> pipeline that draws full-screen quads into both.
/// </summary>
public sealed class DepthQuadScene
{
    private static readonly ShaderManifestEntry _vertex = new("depth_quad_vs", "DepthQuad.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _pixel = new("depth_quad_ps", "DepthQuad.hlsl", "PSMain", ShaderStage.Pixel, []);

    private readonly GpuProbe _probe;
    private readonly ProbeTexture _color;
    private readonly ProbeTexture _depth;
    private readonly PipelineHandle _pipeline;
    private readonly Rectangle _area;

    /// <summary>
    /// Creates the targets at a random size and the pipeline with <paramref name="depthTest"/>.
    /// </summary>
    public DepthQuadScene(GpuProbe probe, DepthTest depthTest)
    {
        var faker = new Faker();
        _probe = probe;
        _area = new Rectangle(0, 0, faker.Random.Int(1, 64), faker.Random.Int(1, 64));
        _color = probe.CreateTexture(new TextureDesc(_area.Width, _area.Height, 1, Format.Rgba8Unorm, TextureUsage.RenderTarget | TextureUsage.CopySource));
        _depth = probe.CreateTexture(new TextureDesc(_area.Width, _area.Height, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.CopySource));
        _pipeline = probe.Device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_vertex), probe.CompileShader(_pixel), [Format.Rgba8Unorm], CullMode.None, BlendMode.Opaque, depthTest),
            "Depth quad");
    }

    /// <summary>
    /// Clears color to transparent black and depth to <paramref name="clearDepth"/>, then draws each quad in order, in one frame.
    /// </summary>
    public void Draw(float clearDepth, IReadOnlyList<DepthQuadConstants> quads)
    {
        var device = _probe.Device;
        var commands = device.BeginFrame();
        commands.Barrier([], [], [_color.TransitionTo(TextureState.RenderTarget), _depth.TransitionTo(TextureState.DepthStencilWrite)]);
        commands.BeginRendering(new RenderingDesc(
            [new ColorAttachment(_color.Handle, LoadOp.Clear, StoreOp.Store, Vector4.Zero)],
            _area,
            new DepthAttachment(_depth.Handle, LoadOp.Clear, StoreOp.Store, clearDepth, false)));
        commands.SetPipeline(_pipeline);
        foreach (var quad in quads)
        {
            commands.PushConstants(quad);
            commands.Draw(3, 1, 0, 0);
        }

        commands.EndRendering();
        device.EndFrame(commands);
    }

    /// <summary>
    /// Reads back every color texel.
    /// </summary>
    public Vector4[] ReadColor() => _probe.ReadTexture(_color, new TextureRegion(0, 0, 0, _area.Width, _area.Height));

    /// <summary>
    /// Reads back every depth texel, with the depth in red.
    /// </summary>
    public Vector4[] ReadDepth() => _probe.ReadTexture(_depth, new TextureRegion(0, 0, 0, _area.Width, _area.Height));

    /// <summary>
    /// Releases the targets and the pipeline.
    /// </summary>
    public void Release()
    {
        _probe.Device.Release(_pipeline);
        _probe.Device.Release(_color.Handle);
        _probe.Device.Release(_depth.Handle);
    }
}
