using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Runs <see cref="LocalExposureGraphPass"/> over a gray scene color and reads every log-luminance level back, because the levels are transients the test cannot read directly.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class LogLuminancePyramidCapture(IGpuDevice device)
{
    private static readonly string _shaderRoot = Path.Combine(AppContext.BaseDirectory, "Shaders");
    private static readonly ShaderManifestEntry _captureVertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _capturePixel = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);
    private static readonly TextureAccess _copyDest = new(BarrierSync.Copy, BarrierAccess.CopyDest, TextureLayout.CopyDest);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);

    /// <summary>
    /// Renders the pyramid of a gray scene whose texel at column x and row y has the luminance <paramref name="luminance"/> returns.
    /// </summary>
    /// <param name="size">The scene size, which is also the camera's screen size.</param>
    /// <param name="luminance">The luminance of the texel at a column and row.</param>
    /// <returns>Each level's values in row-major order, from level 0 to the 1 by 1 level.</returns>
    public IReadOnlyList<float[]> Render(Extent2D size, Func<int, int, float> luminance)
    {
        var probe = new GpuProbe(device);
        var sceneDesc = new TextureDesc(size.Width, size.Height, 1, Format.Rgba16Float, TextureUsage.ShaderResource | TextureUsage.CopyDest);
        var scene = probe.CreateTexture(sceneDesc);
        probe.WriteTexture(scene, [CreateGrayTexels(size, luminance)]);
        var sizes = LocalExposurePyramid.CalculateLevelSizes(size.Width, size.Height);
        var captures = sizes
            .Select(level => probe.CreateTexture(new TextureDesc(level.Width, level.Height, 1, Format.Rgba32Float, TextureUsage.RenderTarget | TextureUsage.CopySource)))
            .ToList();
        var capturePipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(probe.CompileShader(_captureVertex), probe.CompileShader(_capturePixel), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            _capturePixel.Name);
        using var pipelines = new PipelineLibrary(device, new ShaderLibrary(_shaderRoot, device.Backend));
        using var executor = new RenderGraphExecutor(device);

        var commands = device.BeginFrame();
        var graph = new RenderGraph();
        var sceneColor = graph.ImportTexture("Scene color", scene.Handle, sceneDesc, _copyDest, null);
        var context = default(RenderContext) with { Camera = new CameraData(Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero, size.Width, size.Height) };
        LocalExposureGraphPass.Add(new ScenePass(graph, pipelines, default, context), sceneColor);
        var textures = graph.Describe().Textures;
        for (var index = 0; index < captures.Count; index++)
        {
            var level = FindLevel(textures, index);
            var target = graph.ImportTexture($"Capture {index}", captures[index].Handle, captures[index].Desc, _undefined, _copySource);
            graph.AddPass(
                $"Capture {index}",
                pass =>
                {
                    pass.ReadTexture(level);
                    pass.WriteColor(target, LoadOp.DontCare);
                },
                passContext =>
                {
                    passContext.Commands.SetPipeline(capturePipeline);
                    passContext.Commands.PushConstants(new GraphProbeConstants(Vector4.Zero, passContext.ResolveBindless(level).Value, 0.0f));
                    passContext.Commands.Draw(3, 1, 0, 0);
                });
        }

        executor.Execute(graph, commands);
        device.EndFrame(commands);
        var levels = captures
            .Select(capture => ReadRed(probe, capture))
            .ToList();

        device.Release(capturePipeline);
        device.Release(scene.Handle);
        foreach (var capture in captures)
        {
            device.Release(capture.Handle);
        }

        return levels;
    }

    private static TextureRef FindLevel(IReadOnlyList<GraphTexture> textures, int level)
    {
        var name = $"Log luminance level {level}";
        var index = textures
            .ToList()
            .FindIndex(texture => texture.Name == name);
        return new TextureRef(index, TextureRef.AllMips, TextureRef.AllLayers);
    }

    private static float[] ReadRed(GpuProbe probe, ProbeTexture capture)
    {
        _ = capture.TransitionTo(TextureState.CopySource);
        return [.. probe.ReadTexture(capture, new TextureRegion(0, 0, 0, capture.Desc.Width, capture.Desc.Height)).Select(texel => texel.X)];
    }

    private static byte[] CreateGrayTexels(Extent2D size, Func<int, int, float> luminance)
    {
        var channels = new Half[size.Width * size.Height * 4];
        for (var y = 0; y < size.Height; y++)
        {
            for (var x = 0; x < size.Width; x++)
            {
                var value = (Half)luminance(x, y);
                var texel = ((y * size.Width) + x) * 4;
                channels[texel] = value;
                channels[texel + 1] = value;
                channels[texel + 2] = value;
                channels[texel + 3] = Half.One;
            }
        }

        return MemoryMarshal.AsBytes(channels.AsSpan()).ToArray();
    }
}
