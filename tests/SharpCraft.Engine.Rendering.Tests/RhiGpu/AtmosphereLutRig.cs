using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Renders the atmosphere LUTs through <see cref="AtmosphereLutGraphPass"/> in one frame and reads values from them through the <c>AtmosphereLutProbe.hlsl</c> compute probes, or hands the sky-view LUT to a caller's pass.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class AtmosphereLutRig(IGpuDevice device) : IDisposable
{
    private const int ElementSize = 16;
    private const int ConstantBufferAlignment = 256;
    private const int ScreenSize = 64;

    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly BufferAccess _untouched = new(BarrierSync.None, BarrierAccess.NoAccess);

    private readonly Dictionary<AtmosphereLutProbeEntry, PipelineHandle> _probes = [];

    /// <summary>
    /// Returns a render context with a white sun in the XY plane at the given elevation, the pre-exposure <see cref="RenderContextBuilder"/> derives from it, and the given atmosphere.
    /// </summary>
    public static RenderContext CreateContext(float sunElevationDegrees, AtmosphereSettings atmosphere)
    {
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        var toSun = new Vector3(MathF.Cos(elevation), MathF.Sin(elevation), 0.0f);
        return RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(Vector3.Zero, Vector3.UnitX, Vector3.UnitY),
            projection: Matrix4x4.CreatePerspectiveFieldOfView(float.DegreesToRadians(70.0f), 1.0f, 0.1f, 1000.0f),
            cameraPosition: Vector3.Zero,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: ScreenSize,
            screenHeight: ScreenSize,
            sun: new DirectionalLightData(-toSun, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: atmosphere.RayleighScale,
            atmosphereMie: atmosphere.MieScale,
            atmosphereOzone: atmosphere.OzoneScale,
            atmosphereMieG: atmosphere.MieG,
            adaptedExposure: null);
    }

    /// <summary>
    /// Renders the LUTs for <paramref name="context"/> and returns one value per query, in query order. Call between frames.
    /// </summary>
    public Vector4[] Read(RenderContext context, IReadOnlyList<AtmosphereLutQuery> queries)
    {
        var size = queries.Count * ElementSize;
        var outputDesc = new BufferDesc(size, 0, BufferUsage.UnorderedAccess | BufferUsage.CopySource, MemoryKind.DeviceLocal);
        var output = device.CreateBuffer(outputDesc, "Atmosphere probe output");
        var outputView = device.CreateUnorderedAccessView(output, new BufferViewDesc(BufferViewKind.Raw, 0, size));
        var readback = device.CreateBuffer(new BufferDesc(size, 0, BufferUsage.CopyDest, MemoryKind.Readback), "Atmosphere probe readback");
        var probes = queries.Select(query => CreateProbe(query.Entry)).ToList();

        Execute(context, (graph, luts) =>
        {
            var outputRef = graph.ImportBuffer("Atmosphere probe output", output, outputDesc, _untouched, null);
            graph.AddPass(
                "Atmosphere probe",
                pass =>
                {
                    pass.ReadTexture(luts.Transmittance, BarrierSync.ComputeShading);
                    pass.ReadTexture(luts.MultipleScattering, BarrierSync.ComputeShading);
                    pass.ReadTexture(luts.SkyView, BarrierSync.ComputeShading);
                    pass.WriteBuffer(outputRef);
                },
                passContext =>
                {
                    var atmosphere = AtmosphereLutGraphPass.CreateConstants(context) with
                    {
                        TransmittanceIndex = passContext.ResolveBindless(luts.Transmittance).Value,
                        MultipleScatteringIndex = passContext.ResolveBindless(luts.MultipleScattering).Value
                    };
                    var skyViewIndex = passContext.ResolveBindless(luts.SkyView).Value;
                    var constants = device.AllocateUpload(Marshal.SizeOf<AtmosphereConstants>(), ConstantBufferAlignment);
                    MemoryMarshal.Write(constants.Span, in atmosphere);
                    for (var index = 0; index < queries.Count; index++)
                    {
                        var query = queries[index];
                        passContext.Commands.SetPipeline(probes[index]);
                        passContext.Commands.SetConstantBuffer(constants);
                        passContext.Commands.PushConstants(new AtmosphereLutProbeConstants(query.Direction, outputView.Value, query.Radius, query.CosZenith, skyViewIndex, (uint)(index * ElementSize), query.NightSkyLuminance));
                        passContext.Commands.Dispatch(1, 1, 1);
                    }
                });
            graph.AddPass(
                "Atmosphere probe readback",
                pass =>
                {
                    pass.CopySource(outputRef);
                    pass.MarkSideEffects();
                },
                passContext => passContext.Commands.CopyBuffer(output, 0, readback, 0, size));
        });

        var values = MemoryMarshal.Cast<byte, Vector4>(device.MapBuffer(readback)).ToArray();
        device.Release(outputView);
        device.Release(output);
        device.Release(readback);
        return values;
    }

    /// <summary>
    /// Renders the LUTs for <paramref name="context"/> and calls <paramref name="record"/> with the sky-view LUT's heap index in a compute pass that reads it. Call between frames.
    /// </summary>
    public void RecordWithSkyView(RenderContext context, Action<ICommandList, uint> record) =>
        Execute(context, (graph, luts) => graph.AddPass(
            "Sky view consumer",
            pass =>
            {
                pass.ReadTexture(luts.SkyView, BarrierSync.ComputeShading);
                pass.MarkSideEffects();
            },
            passContext => record(passContext.Commands, passContext.ResolveBindless(luts.SkyView).Value)));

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

    private void Execute(RenderContext context, Action<RenderGraph, AtmosphereLuts> addPasses)
    {
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), FrameCamera.Create(context.Camera, 0, false, null)));
        addPasses(graph, AtmosphereLutGraphPass.Add(new ScenePass(graph, pipelines, frameConstants, context)));
        executor.Execute(graph, commands);
        device.EndFrame(commands);
        device.WaitIdle();
    }

    private PipelineHandle CreateProbe(AtmosphereLutProbeEntry entry)
    {
        if (_probes.TryGetValue(entry, out var existing))
        {
            return existing;
        }

        var manifestEntry = new ShaderManifestEntry($"atmosphere_lut_probe_{entry}", "AtmosphereLutProbe.hlsl", $"CS{entry}", ShaderStage.Compute, []);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(new GpuProbe(device).CompileShader(manifestEntry)), manifestEntry.Name);
        _probes[entry] = pipeline;
        return pipeline;
    }
}
