using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Clears a scene, adds the atmosphere LUTs and <see cref="AerialPerspectiveGraphPass"/> in one frame, then reads the composited
/// scene and the <c>AerialPerspectiveProbe.hlsl</c> values of each query against the frame's atlas.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class AerialPerspectiveRig(IGpuDevice device) : IDisposable
{
    private const int ElementSize = 16;
    private const int ConstantBufferAlignment = 256;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly BufferAccess _untouched = new(BarrierSync.None, BarrierAccess.NoAccess);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    private readonly Dictionary<AerialPerspectiveProbeEntry, PipelineHandle> _probes = [];

    /// <summary>
    /// Renders one frame of <paramref name="scene"/>. Call between frames.
    /// </summary>
    public AerialPerspectiveFrame Render(AerialPerspectiveScene scene)
    {
        var context = scene.Context;
        var camera = context.Camera;
        var queries = scene.Queries;
        var size = Math.Max(1, queries.Count) * ElementSize;
        var gpuProbe = new GpuProbe(device);
        var target = gpuProbe.CreateTexture(new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.ShaderResource | TextureUsage.CopySource));
        var depthDesc = new TextureDesc(camera.ScreenWidth, camera.ScreenHeight, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var outputDesc = new BufferDesc(size, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal);
        var output = device.CreateBuffer(outputDesc, "Aerial perspective probe output");
        var outputView = device.CreateUnorderedAccessView(output, new BufferViewDesc(BufferViewKind.Raw, 0, size));
        var readback = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Aerial perspective probe readback");
        var probes = queries.Select(query => CreateProbe(query.Entry)).ToList();
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), FrameCamera.Create(camera, 0, false, null)));
        var scenePass = new ScenePass(graph, pipelines, frameConstants, context);
        var color = graph.ImportTexture("Scene color", target.Handle, target.Desc, _undefined, _copySource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Scene",
            pass =>
            {
                depth = pass.CreateTexture("Scene depth", depthDesc);
                pass.WriteColor(color, LoadOp.Clear, scene.ClearColor);
                pass.WriteDepth(depth, LoadOp.Clear, scene.ClearDepth);
            },
            _ => { });
        var luts = AtmosphereLutGraphPass.Add(scenePass);
        var atlas = AerialPerspectiveGraphPass.Add(scenePass, new AerialPerspectiveDraw(new SceneTargets(color, depth), luts));
        var outputRef = graph.ImportBuffer("Aerial perspective probe output", output, outputDesc, _untouched, null);
        graph.AddPass(
            "Aerial perspective probe",
            pass =>
            {
                pass.ReadTexture(luts.Transmittance, BarrierSync.ComputeShading);
                pass.ReadTexture(luts.MultipleScattering, BarrierSync.ComputeShading);
                pass.ReadTexture(atlas, BarrierSync.ComputeShading);
                pass.WriteBuffer(outputRef);
            },
            passContext =>
            {
                var atmosphere = AtmosphereLutGraphPass.CreateConstants(context) with
                {
                    TransmittanceIndex = passContext.ResolveBindless(luts.Transmittance).Value,
                    MultipleScatteringIndex = passContext.ResolveBindless(luts.MultipleScattering).Value
                };
                var atlasIndex = passContext.ResolveBindless(atlas).Value;
                var constants = device.AllocateUpload(Marshal.SizeOf<AtmosphereConstants>(), ConstantBufferAlignment);
                MemoryMarshal.Write(constants.Span, in atmosphere);
                for (var index = 0; index < queries.Count; index++)
                {
                    var query = queries[index];
                    passContext.Commands.SetPipeline(probes[index]);
                    passContext.Commands.SetConstantBuffer(constants);
                    passContext.Commands.PushConstants(new AerialPerspectiveProbeConstants(query.Direction, outputView.Value, query.Uv, query.Distance, atlasIndex, (uint)(index * ElementSize)));
                    passContext.Commands.Dispatch(1, 1, 1);
                }
            });
        graph.AddPass(
            "Aerial perspective probe readback",
            pass =>
            {
                pass.CopySource(outputRef);
                pass.MarkSideEffects();
            },
            passContext => passContext.Commands.CopyBuffer(output, 0, readback, 0, size));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        device.WaitIdle();

        var values = MemoryMarshal.Cast<byte, Vector4>(device.MapBuffer(readback))[..queries.Count].ToArray();
        _ = target.TransitionTo(TextureState.CopySource);
        var texels = gpuProbe.ReadTexture(target, new TextureRegion(0, 0, 0, camera.ScreenWidth, camera.ScreenHeight));

        device.Release(outputView);
        device.Release(output);
        device.Release(readback);
        device.Release(target.Handle);
        return new AerialPerspectiveFrame(texels, values);
    }

    /// <summary>
    /// Releases the probe pipelines.
    /// </summary>
    public void Dispose()
    {
        foreach (var pipeline in _probes.Values)
        {
            device.Release(pipeline);
        }

        _probes.Clear();
    }

    private PipelineHandle CreateProbe(AerialPerspectiveProbeEntry entry)
    {
        if (_probes.TryGetValue(entry, out var existing))
        {
            return existing;
        }

        var manifestEntry = new ShaderManifestEntry($"aerial_perspective_probe_{entry}", "AerialPerspectiveProbe.hlsl", $"CS{entry}", ShaderStage.Compute, []);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(manifestEntry)), manifestEntry.Name);
        _probes[entry] = pipeline;
        return pipeline;
    }
}
