using System.Numerics;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Meshes;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A 5 by 5 meter ground quad at Y 0 centered on the origin and a 0.2 meter cube standing on it over the origin, drawn through
/// <see cref="GpuStaticMesh"/> and seen from above and in front by a reversed-Z camera, then shadowed through <see cref="ContactShadowGraphPass"/>.
/// The sun shines along +X, so the cube's shadow falls toward +X.
/// </summary>
public sealed class ContactShadowScene : IDisposable
{
    /// <summary>
    /// The width of the frame in texels.
    /// </summary>
    public const int Width = 256;

    /// <summary>
    /// The height of the frame in texels.
    /// </summary>
    public const int Height = 144;

    /// <summary>
    /// Half the cube's edge in meters.
    /// </summary>
    public const float CubeHalfSize = 0.1f;

    private const float GroundHalfSize = 2.5f;
    private const float NearPlane = 0.1f;

    private static readonly Vector3 _cameraPosition = new(0.0f, 1.2f, 1.0f);
    private static readonly Vector2 _uv = new(0.5f, 0.5f);
    private static readonly uint[] _quadCorners = [0, 1, 2, 0, 2, 3];
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly ShaderManifestEntry _captureVertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _capturePixel = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);
    private static readonly GraphicsPipelineKey _opaquePipeline = new(
        "static_mesh_vs",
        "static_mesh_ps",
        Format.Rgba16Float,
        CullMode.None,
        BlendMode.Opaque,
        new DepthTest(Format.D32Float, DepthCompare.Greater, true));

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly PipelineHandle _capture;
    private readonly ProbeTexture _depthCapture;
    private readonly ProbeTexture _shadowCapture;

    /// <summary>
    /// Creates the pipelines, the capture targets, and the render context for a sun at the given elevation.
    /// </summary>
    /// <param name="device">The device the scene renders on.</param>
    /// <param name="sunElevationDegrees">The sun's elevation above the horizon, with the sun toward -X.</param>
    public ContactShadowScene(IGpuDevice device, float sunElevationDegrees)
    {
        _device = device;
        _probe = new GpuProbe(device);
        _pipelines = new PipelineLibrary(device, new ShaderLibrary(Path.Combine(AppContext.BaseDirectory, "Shaders"), device.Backend));
        _executor = new RenderGraphExecutor(device);
        _capture = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(_probe.CompileShader(_captureVertex), _probe.CompileShader(_capturePixel), [Format.Rgba32Float], CullMode.None, BlendMode.Opaque),
            _capturePixel.Name);
        var captureDesc = new TextureDesc(Width, Height, 1, Format.Rgba32Float, TextureUsage.RenderTarget | TextureUsage.CopySource);
        _depthCapture = _probe.CreateTexture(captureDesc);
        _shadowCapture = _probe.CreateTexture(captureDesc);
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        var sunDirection = new Vector3(MathF.Cos(elevation), -MathF.Sin(elevation), 0.0f);
        Context = new RenderContext(
            new CameraData(
                Matrix4x4.CreateLookAt(_cameraPosition, Vector3.Zero, Vector3.UnitY),
                ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), (float)Width / Height, NearPlane),
                _cameraPosition,
                Width,
                Height),
            default,
            new SceneLighting(new DirectionalLightData(sunDirection, Vector3.One, 1.0f), []),
            default,
            default,
            new AtmosphereSettings(1.0f, 1.0f, 1.0f, 0.8f),
            new EffectSettings(false, false, 0.0f, 0.0f, false, true),
            false,
            0.0f);
    }

    /// <summary>
    /// The frame's render context with the fixed camera and the sun.
    /// </summary>
    public RenderContext Context { get; }

    /// <summary>
    /// Draws the ground and the cube, adds the contact shadow pass, and reads the depth and the contact shadows back.
    /// </summary>
    /// <param name="frameIndex">The frame counter that shifts the start dither.</param>
    public ContactShadowFrame Render(int frameIndex)
    {
        var commands = _device.BeginFrame();
        var mesh = new StaticMeshUploader(_device).Upload(commands, new StaticMeshData("Contact shadow scene", CreateVertices(), new RgbaImage(1, 1, [128, 128, 128, 255])));
        mesh.Place(Vector3.Zero);
        var graph = new RenderGraph();
        var frameConstants = FrameConstantsUpload.Write(_device, FrameConstantsUpload.Create(Context, new FrameLighting(null, null, null, null, 0), FrameCamera.Create(Context.Camera, 0, false, null)));
        var scene = new ScenePass(graph, _pipelines, frameConstants, Context);
        var colorDesc = new TextureDesc(Width, Height, 1, Format.Rgba16Float, TextureUsage.RenderTarget);
        var depthDesc = new TextureDesc(Width, Height, 1, Format.D32Float, TextureUsage.DepthStencil | TextureUsage.ShaderResource);
        var depth = default(TextureRef);
        graph.AddPass(
            "Opaque",
            pass =>
            {
                var color = pass.CreateTexture("Scene color", colorDesc);
                depth = pass.CreateTexture("Scene depth", depthDesc);
                pass.WriteColor(color, LoadOp.Clear);
                pass.WriteDepth(depth, LoadOp.Clear);
            },
            passContext =>
            {
                passContext.Commands.SetPipeline(_pipelines.Get(_opaquePipeline));
                passContext.Commands.SetConstantBuffer(scene.FrameConstants);
                mesh.Record(passContext.Commands);
            });
        var shadows = ContactShadowGraphPass.Add(scene, new ContactShadowDraw(depth, frameIndex));
        AddCapture(depth, _depthCapture);
        AddCapture(shadows, _shadowCapture);
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);

        _ = _depthCapture.TransitionTo(TextureState.CopySource);
        _ = _shadowCapture.TransitionTo(TextureState.CopySource);
        var region = new TextureRegion(0, 0, 0, Width, Height);
        var frame = new ContactShadowFrame(_probe.ReadTexture(_depthCapture, region), _probe.ReadTexture(_shadowCapture, region));
        mesh.Release();
        return frame;

        void AddCapture(TextureRef source, ProbeTexture target)
        {
            var capture = graph.ImportTexture("Capture", target.Handle, target.Desc, _undefined, _copySource);
            graph.AddPass(
                "Capture",
                pass =>
                {
                    pass.ReadTexture(source);
                    pass.WriteColor(capture, LoadOp.DontCare);
                },
                context =>
                {
                    context.Commands.SetPipeline(_capture);
                    context.Commands.PushConstants(new GraphProbeConstants(Vector4.Zero, context.ResolveBindless(source).Value, 0.0f));
                    context.Commands.Draw(3, 1, 0, 0);
                });
        }
    }

    /// <summary>
    /// Returns the texel, from the top-left corner of the frame, that a world position projects into.
    /// </summary>
    public (int X, int Y) FindTexel(Vector3 world)
    {
        var clip = Vector4.Transform(new Vector4(world, 1.0f), Context.Camera.ViewProjection);
        var x = (int)MathF.Floor(((clip.X / clip.W) + 1.0f) * 0.5f * Width);
        var y = (int)MathF.Floor((1.0f - (clip.Y / clip.W)) * 0.5f * Height);
        return (x, y);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.WaitIdle();
        _executor.Dispose();
        _device.Release(_capture);
        _pipelines.Dispose();
        _device.Release(_depthCapture.Handle);
        _device.Release(_shadowCapture.Handle);
    }

    private static float[] CreateVertices()
    {
        const float g = GroundHalfSize;
        const float c = CubeHalfSize;
        const float top = 2.0f * CubeHalfSize;
        return
        [
            .. CreateQuad([new(-g, 0, -g), new(g, 0, -g), new(g, 0, g), new(-g, 0, g)], Vector3.UnitY),
            .. CreateQuad([new(-c, top, -c), new(c, top, -c), new(c, top, c), new(-c, top, c)], Vector3.UnitY),
            .. CreateQuad([new(-c, 0, -c), new(c, 0, -c), new(c, top, -c), new(-c, top, -c)], -Vector3.UnitZ),
            .. CreateQuad([new(-c, 0, c), new(c, 0, c), new(c, top, c), new(-c, top, c)], Vector3.UnitZ),
            .. CreateQuad([new(-c, 0, -c), new(-c, 0, c), new(-c, top, c), new(-c, top, -c)], -Vector3.UnitX),
            .. CreateQuad([new(c, 0, -c), new(c, 0, c), new(c, top, c), new(c, top, -c)], Vector3.UnitX)
        ];
    }

    private static float[] CreateQuad(Vector3[] corners, Vector3 normal) =>
    [
        .. _quadCorners.SelectMany(index => new[]
        {
            corners[index].X,
            corners[index].Y,
            corners[index].Z,
            _uv.X,
            _uv.Y,
            normal.X,
            normal.Y,
            normal.Z
        })
    ];
}
