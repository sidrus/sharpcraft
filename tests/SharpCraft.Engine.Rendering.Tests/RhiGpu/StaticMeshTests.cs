using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Meshes;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class StaticMeshTests
{
    private const int TargetSize = 128;
    private const int TextureWidth = 2;
    private const int TextureHeight = 8;
    private const int GlowRow = 7;
    private const int TransparentColumn = 1;
    private const int TransparentRow = 3;
    private const float HalfExtent = 0.5f;
    private const float RelativeTolerance = 0.01f;
    private const float ClearTolerance = 1e-3f;
    private const int ConstantBufferAlignment = 256;
    private const float NearPlane = 0.1f;

    private static readonly ShaderManifestEntry _vertexShader = new("static_mesh_probe_vs", "StaticMeshProbe.hlsl", "VSMain", ShaderStage.Vertex, []);
    private static readonly ShaderManifestEntry _pixelShader = new("static_mesh_probe_ps", "StaticMeshProbe.hlsl", "PSMain", ShaderStage.Pixel, []);
    private static readonly Vector3 _quadNormal = -Vector3.UnitZ;
    private static readonly Vector3 _firstOffset = new(-0.7f, 0f, 3f);
    private static readonly Vector3 _secondOffset = new(0.7f, 0f, 3f);
    private static readonly Vector2 _handleUv = new(0.25f, 0.1875f);
    private static readonly Vector2 _glowUv = new(0.25f, 0.9375f);
    private static readonly Vector2 _transparentUv = new(0.75f, 0.4375f);

    private readonly GpuDeviceFixture _fixture;
    private readonly Vector3 _camera;
    private readonly byte[] _handleColor;
    private readonly byte[] _glowColor;
    private readonly Vector4 _clearColor;
    private readonly Vector3 _sunDirection;
    private readonly Vector3 _sunColor;
    private readonly float _sunIlluminance;

    public StaticMeshTests(GpuDeviceFixture fixture)
    {
        var faker = new Faker();
        _fixture = fixture;
        _camera = new Vector3(faker.Random.Float(-100f, 100f), faker.Random.Float(-100f, 100f), faker.Random.Float(-100f, 100f));
        _handleColor = [.. faker.Make(3, () => faker.Random.Byte(20, 255))];
        _glowColor = [.. faker.Make(3, () => faker.Random.Byte(20, 255))];
        _clearColor = new Vector4(faker.Random.Float(0f, 0.2f), faker.Random.Float(0f, 0.2f), faker.Random.Float(0f, 0.2f), 1f);
        _sunDirection = Vector3.Normalize(new Vector3(faker.Random.Float(-1f, 1f), faker.Random.Float(-1f, -0.2f), faker.Random.Float(0.2f, 1f)));
        _sunColor = new Vector3(faker.Random.Float(0.5f, 1f), faker.Random.Float(0.5f, 1f), faker.Random.Float(0.5f, 1f));
        _sunIlluminance = faker.Random.Float(0.5f, 3f);
    }

    private Matrix4x4 ViewProjection =>
        Matrix4x4.CreateLookAt(_camera, _camera + Vector3.UnitZ, Vector3.UnitY)
        * ReversedZ.InfinitePerspective(float.DegreesToRadians(60f), 1f, NearPlane);

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenAnOpaqueTexelIsBelowTheGlowRegion_ShouldLightItWithAmbientAndSun(GpuBackend backend)
    {
        var placement = _camera + _firstOffset;

        var texels = Render(backend, [placement]);

        ShouldMatch(texels[PixelOf(placement, _handleUv)], Shade(_handleColor, 0f));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenATexelIsAboveTheGlowRegion_ShouldAddFourTimesItsAlbedo(GpuBackend backend)
    {
        var placement = _camera + _firstOffset;

        var texels = Render(backend, [placement]);

        ShouldMatch(texels[PixelOf(placement, _glowUv)], Shade(_glowColor, 1f));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenATexelIsTransparent_ShouldLeaveTheClearColor(GpuBackend backend)
    {
        var placement = _camera + _firstOffset;

        var texels = Render(backend, [placement]);

        new[] { texels[PixelOf(placement, _transparentUv)] }.ShouldBeApproximately([_clearColor], ClearTolerance);
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void Record_WhenTheMeshHasTwoPlacements_ShouldDrawACopyAtEach(GpuBackend backend)
    {
        var first = _camera + _firstOffset;
        var second = _camera + _secondOffset;

        var texels = Render(backend, [first, second]);

        ShouldMatch(texels[PixelOf(first, _handleUv)], Shade(_handleColor, 0f));
        ShouldMatch(texels[PixelOf(second, _handleUv)], Shade(_handleColor, 0f));
        _fixture.GetDevice(backend).Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static void ShouldMatch(Vector4 actual, Vector4 expected)
    {
        var tolerance = MathF.Max(expected.X, MathF.Max(expected.Y, expected.Z)) * RelativeTolerance;
        new[] { actual }.ShouldBeApproximately([expected], tolerance);
    }

    private static Vector3 ToAlbedo(byte[] color) => new Vector3(color[0], color[1], color[2]) / 255f;

    private static float[] CreateQuad()
    {
        Vector3[] corners =
        [
            new(-HalfExtent, -HalfExtent, 0f),
            new(HalfExtent, -HalfExtent, 0f),
            new(HalfExtent, HalfExtent, 0f),
            new(-HalfExtent, HalfExtent, 0f)
        ];
        Vector2[] uvs = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)];
        int[] order = [0, 1, 2, 0, 2, 3];
        return
        [
            .. order.SelectMany(corner => new[]
            {
                corners[corner].X,
                corners[corner].Y,
                corners[corner].Z,
                uvs[corner].X,
                uvs[corner].Y,
                _quadNormal.X,
                _quadNormal.Y,
                _quadNormal.Z
            })
        ];
    }

    private RgbaImage CreateTexture()
    {
        var pixels = new byte[TextureWidth * TextureHeight * 4];
        for (var row = 0; row < TextureHeight; row++)
        {
            var color = row == GlowRow ? _glowColor : _handleColor;
            for (var column = 0; column < TextureWidth; column++)
            {
                var texel = ((row * TextureWidth) + column) * 4;
                color.CopyTo(pixels, texel);
                pixels[texel + 3] = column == TransparentColumn && row == TransparentRow ? (byte)0 : (byte)255;
            }
        }

        return new RgbaImage(TextureWidth, TextureHeight, pixels);
    }

    private FrameConstants CreateFrameConstants() => new()
    {
        ViewProjection = ViewProjection,
        CameraPosition = _camera,
        SunDirection = _sunDirection,
        SunColor = _sunColor,
        SunIlluminance = _sunIlluminance
    };

    private Vector4 Shade(byte[] color, float glow)
    {
        var albedo = ToAlbedo(color);
        var ndl = MathF.Max(Vector3.Dot(_quadNormal, -_sunDirection), 0f);
        var lit = albedo * (new Vector3(0.30f) + (_sunColor * _sunIlluminance * ndl * 0.8f));
        return new Vector4(lit + (albedo * 4f * glow), 1f);
    }

    private int PixelOf(Vector3 placement, Vector2 uv)
    {
        var world = placement + new Vector3(((uv.X * 2f) - 1f) * HalfExtent, ((uv.Y * 2f) - 1f) * HalfExtent, 0f);
        var clip = Vector4.Transform(new Vector4(world, 1f), ViewProjection);
        var x = (int)(((clip.X / clip.W * 0.5f) + 0.5f) * TargetSize);
        var y = (int)((0.5f - (clip.Y / clip.W * 0.5f)) * TargetSize);
        return (y * TargetSize) + x;
    }

    private Vector4[] Render(GpuBackend backend, IReadOnlyList<Vector3> placements)
    {
        var device = _fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var color = probe.CreateTexture(new TextureDesc(TargetSize, TargetSize, 1, Format.Rgba16Float, TextureUsage.RenderTarget | TextureUsage.CopySource));
        var depth = probe.CreateTexture(new TextureDesc(TargetSize, TargetSize, 1, Format.D32Float, TextureUsage.DepthStencil));
        var pipeline = device.CreateGraphicsPipeline(
            new GraphicsPipelineDesc(
                probe.CompileShader(_vertexShader),
                probe.CompileShader(_pixelShader),
                [Format.Rgba16Float],
                CullMode.None,
                BlendMode.Opaque,
                new DepthTest(Format.D32Float, DepthCompare.Greater, true)),
            "Static mesh probe");
        var area = new Rectangle(0, 0, TargetSize, TargetSize);

        var commands = device.BeginFrame();
        var mesh = GpuStaticMesh.Upload(commands, device, CreateQuad(), CreateTexture(), "Static mesh probe");
        foreach (var placement in placements)
        {
            mesh.Place(placement);
        }

        var frame = device.AllocateUpload(Marshal.SizeOf<FrameConstants>(), ConstantBufferAlignment);
        MemoryMarshal.Write(frame.Span, CreateFrameConstants());
        commands.Barrier([], [], [color.TransitionTo(TextureState.RenderTarget), depth.TransitionTo(TextureState.DepthStencilWrite)]);
        commands.BeginRendering(new RenderingDesc(
            [new ColorAttachment(color.Handle, LoadOp.Clear, StoreOp.Store, _clearColor)],
            area,
            new DepthAttachment(depth.Handle, LoadOp.Clear, StoreOp.Store, 0f, false)));
        commands.SetPipeline(pipeline);
        commands.SetConstantBuffer(frame);
        mesh.Record(commands);
        commands.EndRendering();
        device.EndFrame(commands);

        var texels = probe.ReadTexture(color, new TextureRegion(0, 0, 0, TargetSize, TargetSize));
        mesh.Release();
        device.Release(pipeline);
        device.Release(color.Handle);
        device.Release(depth.Handle);
        return texels;
    }
}
