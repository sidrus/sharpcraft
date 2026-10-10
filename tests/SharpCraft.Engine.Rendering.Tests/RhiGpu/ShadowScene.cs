using System.Numerics;
using System.Runtime.InteropServices;
using SharpCraft.Engine.Rendering.Chunks;
using SharpCraft.Engine.Rendering.Frame;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Sdk.UI;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// A 32 by 32 meter ground quad at Y 0 centered on the origin and a unit block standing on it over the origin, seen by a fixed camera under a sun at
/// a given elevation, with the reversed-depth cascades the sun casts them into.
/// </summary>
public sealed class ShadowScene : IDisposable
{
    private const float SunAzimuthRadians = MathF.PI / 6.0f;
    private const float GroundHalfSize = 16.0f;
    private const int VertexFloats = 8;
    private const int UploadAlignment = 16;
    private const BufferUsage VertexUsage = BufferUsage.ShaderResource | BufferUsage.CopyDest;
    private const BufferUsage IndexUsage = BufferUsage.Index | BufferUsage.CopyDest;

    private static readonly Vector3 _cameraPosition = new(0.0f, 6.0f, 14.0f);

    private readonly IGpuDevice _device;
    private readonly List<GpuChunkMesh> _created = [];

    /// <summary>
    /// Builds the camera, the sun, and the cascades.
    /// </summary>
    /// <param name="device">The device the casters upload to.</param>
    /// <param name="sunElevationDegrees">The sun's elevation above the horizon.</param>
    public ShadowScene(IGpuDevice device, float sunElevationDegrees)
    {
        _device = device;
        var elevation = float.DegreesToRadians(sunElevationDegrees);
        ToSun = new Vector3(MathF.Cos(elevation) * MathF.Cos(SunAzimuthRadians), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(SunAzimuthRadians));
        Context = RenderContextBuilder.Build(
            view: Matrix4x4.CreateLookAt(_cameraPosition, Vector3.Zero, Vector3.UnitY),
            projection: ReversedZ.InfinitePerspective(float.DegreesToRadians(70.0f), 16.0f / 9.0f, 0.1f),
            cameraPosition: _cameraPosition,
            fogColor: Vector3.One,
            viewDistance: 128.0f,
            screenWidth: 160,
            screenHeight: 90,
            sun: new DirectionalLightData(-ToSun, Vector3.One, DaylightModel.DirectNormalIlluminance(elevation)),
            pointLights: [],
            isUnderwater: false,
            time: 0.0f,
            settings: new GraphicsSettings(),
            atmosphereRayleigh: 1.0f,
            atmosphereMie: 1.0f,
            atmosphereOzone: 1.0f,
            atmosphereMieG: 0.8f);
        Cascades = ShadowCascades.ComputeReversedDepth(
            Context.Camera.View,
            Context.Camera.Projection,
            -ToSun,
            ShadowMapSettings.ShadowDistance,
            ShadowMapSettings.MapSize,
            ShadowMapSettings.CascadeCount);
    }

    /// <summary>
    /// The unit direction from the scene toward the sun.
    /// </summary>
    public Vector3 ToSun { get; }

    /// <summary>
    /// The unit horizontal direction perpendicular to the sun's azimuth, along which the block casts no shadow.
    /// </summary>
    public Vector3 Beside => Vector3.Normalize(Vector3.Cross(ToSun, Vector3.UnitY));

    /// <summary>
    /// The frame's render context with the fixed camera and the sun.
    /// </summary>
    public RenderContext Context { get; }

    /// <summary>
    /// The reversed-depth cascades of the camera and the sun.
    /// </summary>
    public ShadowCascades.Result Cascades { get; }

    /// <summary>
    /// Uploads the ground and the block as two new chunk meshes and adds the upload pass and <see cref="ShadowGraphPass"/>.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <returns>The imported shadow map.</returns>
    public TextureRef AddPasses(RenderGraph graph, PipelineLibrary pipelines, ShadowMap map)
    {
        ChunkUpload[] uploads = [UploadGround(), UploadBlock()];
        var buffers = ChunkUploadGraphPass.Add(graph, uploads);
        var frameConstants = FrameConstantsUpload.Write(_device, Context, new FrameLighting(new ShadowLighting(Cascades, map.View), null, null));
        var scene = new ScenePass(graph, pipelines, frameConstants, Context);
        return ShadowGraphPass.Add(scene, new ShadowDraw(map, Cascades, [.. uploads.Select(upload => upload.Mesh)], buffers));
    }

    /// <summary>
    /// Returns the cascade a world position falls into by its view depth, as the shading passes select it.
    /// </summary>
    public int SelectCascade(Vector3 position)
    {
        var viewDepth = -Vector3.Transform(position, Context.Camera.View).Z;
        var cascade = Array.FindIndex(Cascades.SplitDepths, split => viewDepth < split);
        return cascade < 0 ? Cascades.SplitDepths.Length - 1 : cascade;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var mesh in _created)
        {
            _device.Release(mesh.VertexView);
            _device.Release(mesh.Vertices);
            _device.Release(mesh.Indices);
        }

        _created.Clear();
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
        AddQuad(vertices, indices, [new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1)], -Vector3.UnitY);
        AddQuad(vertices, indices, [new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)], -Vector3.UnitZ);
        AddQuad(vertices, indices, [new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)], Vector3.UnitZ);
        AddQuad(vertices, indices, [new(0, 0, 0), new(0, 0, 1), new(0, 1, 1), new(0, 1, 0)], -Vector3.UnitX);
        AddQuad(vertices, indices, [new(1, 0, 0), new(1, 0, 1), new(1, 1, 1), new(1, 1, 0)], Vector3.UnitX);
        return Upload(new Vector3(-0.5f, 0.0f, -0.5f), vertices, indices);
    }

    private static void AddQuad(List<float> vertices, List<uint> indices, Vector3[] corners, Vector3 normal)
    {
        var first = (uint)(vertices.Count / VertexFloats);
        foreach (var corner in corners)
        {
            vertices.AddRange([corner.X, corner.Y, corner.Z, 0.0f, 0.0f, normal.X, normal.Y, normal.Z]);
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

        var vertexBuffer = _device.CreateBuffer(new BufferDesc(vertexBytes.Length, VertexFloats * sizeof(float), VertexUsage, MemoryKind.DeviceLocal), "Shadow caster vertices");
        var vertexView = _device.CreateShaderResourceView(vertexBuffer, new BufferViewDesc(BufferViewKind.Raw, 0, vertexBytes.Length));
        var indexBuffer = _device.CreateBuffer(new BufferDesc(indexBytes.Length, sizeof(uint), IndexUsage, MemoryKind.DeviceLocal), "Shadow caster indices");
        var mesh = new GpuChunkMesh(vertexBuffer, vertexView, indexBuffer, indices.Count, origin);
        _created.Add(mesh);
        return new ChunkUpload(mesh, vertexUpload, indexUpload);
    }
}
