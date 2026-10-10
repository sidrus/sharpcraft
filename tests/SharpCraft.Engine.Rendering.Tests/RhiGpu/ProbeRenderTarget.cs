using System.Numerics;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A render target that a probe clears, draws one three-vertex triangle into, and reads back.
/// </summary>
public sealed class ProbeRenderTarget
{
    private readonly GpuProbe _probe;
    private readonly ProbeTexture _target;
    private readonly Rectangle _area;

    /// <summary>
    /// Creates the target.
    /// </summary>
    /// <param name="probe">The probe over the device under test.</param>
    /// <param name="size">The target's size and format.</param>
    public ProbeRenderTarget(GpuProbe probe, ProbeTargetSize size)
    {
        _probe = probe;
        _area = new Rectangle(0, 0, size.Width, size.Height);
        _target = probe.CreateTexture(new TextureDesc(size.Width, size.Height, 1, size.Format, TextureUsage.RenderTarget | TextureUsage.CopySource));
    }

    /// <summary>
    /// The color the target clears to before each draw.
    /// </summary>
    public Vector4 ClearColor { get; init; }

    /// <summary>
    /// Clears the target, draws vertices 0 to 2 with the pipeline and pass constants in one frame, and reads every texel back in row-major order.
    /// </summary>
    /// <typeparam name="T">The pass constants struct.</typeparam>
    /// <param name="pipeline">A graphics pipeline whose color format matches the target.</param>
    /// <param name="constants">The pass constants.</param>
    /// <returns>The texels.</returns>
    public Vector4[] Draw<T>(PipelineHandle pipeline, T constants) where T : unmanaged
    {
        var device = _probe.Device;
        var commands = device.BeginFrame();
        commands.Barrier([], [], [_target.TransitionTo(TextureState.RenderTarget)]);
        commands.BeginRendering(new RenderingDesc([new ColorAttachment(_target.Handle, LoadOp.Clear, StoreOp.Store, ClearColor)], _area));
        commands.SetPipeline(pipeline);
        commands.PushConstants(constants);
        commands.Draw(3, 1, 0, 0);
        commands.EndRendering();
        device.EndFrame(commands);
        return _probe.ReadTexture(_target, new TextureRegion(0, 0, 0, _area.Width, _area.Height));
    }

    /// <summary>
    /// Releases the target.
    /// </summary>
    public void Release() => _probe.Device.Release(_target.Handle);
}
