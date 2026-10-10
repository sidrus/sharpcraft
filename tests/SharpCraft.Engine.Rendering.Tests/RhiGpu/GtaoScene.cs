using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Meshes;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Textures;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A 32 by 32 meter ground quad at Y 0 centered on the origin, a unit block standing on it over the origin, and optional static mesh quads,
/// seen from above and in front by a reversed-Z camera, rendered through <see cref="DepthPrepassGraphPass"/> and <see cref="GtaoGraphPass"/>
/// with the default SSAO settings and the normal map off. The chunks sample a 2 by 2 block material whose left column is opaque and whose
/// right column is transparent.
/// </summary>
public sealed class GtaoScene : IDisposable
{
    /// <summary>
    /// The width of the frame in texels.
    /// </summary>
    public const int Width = 320;

    /// <summary>
    /// The height of the frame in texels.
    /// </summary>
    public const int Height = 180;

    private const float GroundHalfSize = 16.0f;
    private const int VertexFloats = 8;
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;
    private const BufferUsage IndexUsage = BufferUsage.Index | BufferUsage.CopyDest;
    private const float OpaqueU = 0.25f;
    private const float TransparentU = 0.75f;

    private static readonly byte[] _albedoPixels = [255, 255, 255, 255, 0, 0, 0, 0, 255, 255, 255, 255, 0, 0, 0, 0];
    private static readonly ResourceLocation _material = new("test", "cutout");
    private static readonly Plane _groundPlane = new(Vector3.UnitY, 0.0f);
    private static readonly StaticMeshData _staticQuad = new(
        "GTAO scene static quad",
        [
            -0.5f, -0.5f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 1.0f,
            0.5f, -0.5f, 0.0f, 1.0f, 1.0f, 0.0f, 0.0f, 1.0f,
            0.5f, 0.5f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f,
            -0.5f, -0.5f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 1.0f,
            0.5f, 0.5f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f,
            -0.5f, 0.5f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f
        ],
        new RgbaImage(1, 1, [255, 255, 255, 255]));

    private static readonly Vector3 _cameraPosition = new(0.0f, 6.0f, 14.0f);
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);
    private static readonly TextureAccess _copySource = new(BarrierSync.Copy, BarrierAccess.CopySource, TextureLayout.CopySource);
    private static readonly ShaderManifestEntry _captureVertex = new("graph_probe_vs", "GraphProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _capturePixel = new("graph_probe_sample_ps", "GraphProbe.hlsl", "PSSample", ShaderStage.Pixel, []);

    private readonly IGpuDevice _device;
    private readonly GpuProbe _probe;
    private readonly PipelineLibrary _pipelines;
    private readonly RenderGraphExecutor _executor;
    private readonly PipelineHandle _capture;
    private readonly ProbeTexture _depthCapture;
    private readonly ProbeTexture _occlusionCapture;
    private readonly ProbeTexture _normalRoughnessCapture;
    private readonly ProbeTexture _velocityCapture;
    private readonly GpuBlockTextures _textures;
    private readonly StaticMeshUploader _staticMeshUploader;
    private readonly List<GpuChunkMesh> _created = [];
    private readonly List<GpuStaticMesh> _createdStaticMeshes = [];
    private readonly List<Vector3> _staticQuadCenters = [];

    /// <summary>
    /// Creates the pipelines and the capture targets.
    /// </summary>
    /// <param name="device">The device the scene renders on.</param>
    public GtaoScene(IGpuDevice device)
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
        _occlusionCapture = _probe.CreateTexture(captureDesc);
        _normalRoughnessCapture = _probe.CreateTexture(captureDesc);
        _velocityCapture = _probe.CreateTexture(captureDesc);
        var material = BlockMaterialImages.Create(new RgbaImage(2, 2, _albedoPixels), null, null);
        _textures = GpuBlockTextures.Upload(device, BlockTextureArrayBuilder.Build([new(_material, material)]));
        _staticMeshUploader = new StaticMeshUploader(device);
        Context = RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(_cameraPosition, Vector3.Zero, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), (float)Width / Height, 0.1f),
            cameraPosition: _cameraPosition,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: Width,
            screenHeight: Height,
            sun: new DirectionalLightData(-Vector3.UnitY, Vector3.One, 1.0f),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings { UseNormalMap = false },
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f,
            adaptedExposure: null);
    }

    /// <summary>
    /// The frame's render context with the fixed camera, the default SSAO radius and intensity, and the normal map off.
    /// </summary>
    public RenderContext Context { get; }

    /// <summary>
    /// Whether the block samples the transparent albedo column, as a cutout block such as leaves does, instead of the opaque one.
    /// </summary>
    public bool CutOutBlock { get; set; }

    /// <summary>
    /// Whether the chunks read their roughness from the specular map.
    /// </summary>
    public bool UseSpecularMap { get; set; } = true;

    /// <summary>
    /// The previous frame's view-projection the velocity is measured against, or null for the current one.
    /// </summary>
    public Matrix4x4? PreviousViewProjection { get; set; }

    /// <summary>
    /// Adds a 1 by 1 opaque static mesh quad facing +Z, centered on a world position, to every later render.
    /// </summary>
    public void AddStaticQuad(Vector3 center) => _staticQuadCenters.Add(center);

    /// <summary>
    /// Uploads the ground, the block, and the static quads, renders the depth prepass and GTAO in one frame, and reads every target back.
    /// </summary>
    /// <param name="frameIndex">The frame counter that rotates the sample pattern.</param>
    public GtaoFrame Render(int frameIndex)
    {
        var context = Context with { Pbr = Context.Pbr with { UseSpecularMap = UseSpecularMap } };
        var commands = _device.BeginFrame();
        var graph = new RenderGraph();
        ChunkUpload[] uploads = [UploadGround(), UploadBlock()];
        GpuStaticMesh[] staticMeshes = [.. _staticQuadCenters.Select(center => UploadStaticQuad(commands, center))];
        var buffers = ChunkUploadGraphPass.Add(graph, uploads);
        var frameCamera = FrameCamera.Create(context.Camera, 0, false, PreviousViewProjection);
        var frameConstants = FrameConstantsUpload.Write(_device, FrameConstantsUpload.Create(context, new FrameLighting(null, null, null, null, 0), frameCamera));
        var scene = new ScenePass(graph, _pipelines, frameConstants, context);
        var prepass = DepthPrepassGraphPass.Add(scene, new DepthPrepassDraw([.. uploads.Select(upload => upload.Mesh)], buffers, _textures.Materials, staticMeshes));
        var occlusion = GtaoGraphPass.Add(scene, new GtaoDraw(prepass.Depth, prepass.NormalRoughness, frameIndex));
        ProbeTexture[] captures = [_depthCapture, _occlusionCapture, _normalRoughnessCapture, _velocityCapture];
        AddCapture(prepass.Depth, _depthCapture);
        AddCapture(occlusion, _occlusionCapture);
        AddCapture(prepass.NormalRoughness, _normalRoughnessCapture);
        AddCapture(prepass.Velocity, _velocityCapture);
        _executor.Execute(graph, commands);
        _device.EndFrame(commands);

        var region = new TextureRegion(0, 0, 0, Width, Height);
        var texels = captures
            .Select(capture =>
            {
                _ = capture.TransitionTo(TextureState.CopySource);
                return _probe.ReadTexture(capture, region);
            })
            .ToArray();
        return new GtaoFrame(texels[0], texels[1], texels[2], texels[3]);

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

    /// <summary>
    /// Returns the reversed-Z depth of the point where the ray through a texel's center meets the ground plane.
    /// </summary>
    public float CalculateGroundDepth((int X, int Y) texel) => CalculateDepth(FindRayHit(texel, _groundPlane));

    /// <summary>
    /// Returns the point where the ray through a texel's center meets a plane.
    /// </summary>
    public Vector3 FindRayHit((int X, int Y) texel, Plane plane)
    {
        Matrix4x4.Invert(Context.Camera.ViewProjection, out var inverse);
        var ndcX = (((texel.X + 0.5f) / Width) * 2.0f) - 1.0f;
        var ndcY = 1.0f - (((texel.Y + 0.5f) / Height) * 2.0f);
        var near = Unproject(inverse, new Vector3(ndcX, ndcY, 1.0f));
        var far = Unproject(inverse, new Vector3(ndcX, ndcY, 0.01f));
        var nearDistance = Plane.DotCoordinate(plane, near);
        return Vector3.Lerp(near, far, nearDistance / (nearDistance - Plane.DotCoordinate(plane, far)));
    }

    /// <summary>
    /// Returns the reversed-Z depth of a world position.
    /// </summary>
    public float CalculateDepth(Vector3 world)
    {
        var clip = Vector4.Transform(new Vector4(world, 1.0f), Context.Camera.ViewProjection);
        return clip.Z / clip.W;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.WaitIdle();
        _executor.Dispose();
        _device.Release(_capture);
        _pipelines.Dispose();
        _device.Release(_depthCapture.Handle);
        _device.Release(_occlusionCapture.Handle);
        _device.Release(_normalRoughnessCapture.Handle);
        _device.Release(_velocityCapture.Handle);
        _textures.Release();
        foreach (var mesh in _created)
        {
            _device.Release(mesh.VertexView);
            _device.Release(mesh.Vertices);
            _device.Release(mesh.Indices);
        }

        foreach (var staticMesh in _createdStaticMeshes)
        {
            staticMesh.Release();
        }

        _created.Clear();
        _createdStaticMeshes.Clear();
    }

    private GpuStaticMesh UploadStaticQuad(ICommandList commands, Vector3 center)
    {
        var mesh = _staticMeshUploader.Upload(commands, _staticQuad);
        mesh.Place(center);
        _createdStaticMeshes.Add(mesh);
        return mesh;
    }

    private static Vector3 Unproject(Matrix4x4 inverse, Vector3 ndc)
    {
        var world = Vector4.Transform(new Vector4(ndc, 1.0f), inverse);
        return new Vector3(world.X, world.Y, world.Z) / world.W;
    }

    private ChunkUpload UploadGround()
    {
        var size = 2.0f * GroundHalfSize;
        var vertices = new List<float>();
        var indices = new List<uint>();
        AddQuad(vertices, indices, [new(0, 0, 0), new(size, 0, 0), new(size, 0, size), new(0, 0, size)], Vector3.UnitY);
        return Upload(new Vector3(-GroundHalfSize, 0.0f, -GroundHalfSize), vertices, indices);
    }

    private ChunkUpload UploadBlock()
    {
        var vertices = new List<float>();
        var indices = new List<uint>();
        AddQuad(vertices, indices, [new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1)], Vector3.UnitY);
        AddQuad(vertices, indices, [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)], -Vector3.UnitZ);
        AddQuad(vertices, indices, [new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)], Vector3.UnitZ);
        AddQuad(vertices, indices, [new(0, 0, 0), new(0, 0, 1), new(0, 1, 1), new(0, 1, 0)], -Vector3.UnitX);
        AddQuad(vertices, indices, [new(1, 0, 0), new(1, 0, 1), new(1, 1, 1), new(1, 1, 0)], Vector3.UnitX);
        if (CutOutBlock)
        {
            for (var u = 3; u < vertices.Count; u += VertexFloats)
            {
                vertices[u] = TransparentU;
            }
        }

        return Upload(new Vector3(-0.5f, 0.0f, -0.5f), vertices, indices);
    }

    private static void AddQuad(List<float> vertices, List<uint> indices, Vector3[] corners, Vector3 normal)
    {
        var first = (uint)(vertices.Count / VertexFloats);
        foreach (var corner in corners)
        {
            vertices.AddRange([corner.X, corner.Y, corner.Z, OpaqueU, 0.0f, normal.X, normal.Y, normal.Z]);
        }

        indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }

    private ChunkUpload Upload(Vector3 origin, List<float> vertices, List<uint> indices)
    {
        var vertexBytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(vertices));
        var indexBytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(indices));
        var vertexUpload = _device.AllocateUpload(vertexBytes.Length, UploadAlignment);
        var indexUpload = _device.AllocateUpload(indexBytes.Length, UploadAlignment);
        vertexBytes.CopyTo(vertexUpload.Span);
        indexBytes.CopyTo(indexUpload.Span);

        var vertexBuffer = _device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexFloats * sizeof(float), VertexUsage, MemoryKind.DeviceLocal), "GTAO scene vertices");
        var vertexView = _device.CreateShaderResourceView(vertexBuffer, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        var indexBuffer = _device.CreateBuffer(new BufferDesc(indexBytes.Length, sizeof(uint), IndexUsage, MemoryKind.DeviceLocal), "GTAO scene indices");
        var mesh = new GpuChunkMesh(vertexBuffer, vertexView, indexBuffer, indices.Count, origin);
        _created.Add(mesh);
        return new ChunkUpload(mesh, vertexUpload, indexUpload);
    }
}
