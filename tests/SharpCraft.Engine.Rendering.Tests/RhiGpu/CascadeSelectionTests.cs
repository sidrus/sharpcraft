using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Bogus;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

[Collection(RenderingGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class CascadeSelectionTests(GpuDeviceFixture fixture)
{
    private const int ConstantBufferAlignment = 256;
    private const float NearPlane = 0.1f;

    private static readonly ShaderManifestEntry _cascadeSelection = new("cascade_selection_cs", "CascadeSelection.hlsl", "CSMain", ShaderStage.Compute, []);

    private readonly Faker _faker = new();

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SelectShadowCascade_WhenAReceiverNearAScreenCornerLiesInsideTheFirstSplitByViewDepth_ShouldSelectTheFirstCascade(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var camera = CreateCamera();
        var cascades = ShadowCascades.ComputeReversedDepth(camera, CreateLightDirection());
        var depth = cascades.SplitDepths[0] * _faker.Random.Float(0.85f, 0.97f);
        var corner = new Vector2(_faker.PickRandom(-1f, 1f), _faker.PickRandom(-1f, 1f)) * _faker.Random.Float(0.8f, 0.95f);
        var viewPosition = new Vector3(corner.X * depth / camera.Projection.M11, corner.Y * depth / camera.Projection.M22, -depth);
        Matrix4x4.Invert(camera.View, out var inverseView);
        var frame = new FrameConstants
        {
            View = camera.View,
            CascadeSplits = new Vector4(cascades.SplitDepths[0], cascades.SplitDepths[1], cascades.SplitDepths[2], cascades.SplitDepths[3]),
            CascadeCount = (uint)cascades.SplitDepths.Length
        };

        var layer = Select(device, frame, Vector3.Transform(viewPosition, inverseView));

        layer.Should().Be(0f);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static float Select(IGpuDevice device, FrameConstants frame, Vector3 worldPosition)
    {
        var probe = new GpuProbe(device);
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_cascadeSelection)), _cascadeSelection.Name);
        var stored = new StorageReadback(device).Read((commands, output) =>
        {
            var constants = device.AllocateUpload(Marshal.SizeOf<FrameConstants>(), ConstantBufferAlignment);
            MemoryMarshal.Write(constants.Span, in frame);
            commands.SetPipeline(pipeline);
            commands.SetConstantBuffer(constants);
            commands.PushConstants(new CascadeSelectionConstants(worldPosition, output));
            commands.Dispatch(1, 1, 1);
        });
        device.Release(pipeline);
        return stored.X;
    }

    private CameraData CreateCamera()
    {
        var position = new Vector3(_faker.Random.Float(-100f, 100f), _faker.Random.Float(0f, 100f), _faker.Random.Float(-100f, 100f));
        var yaw = float.DegreesToRadians(_faker.Random.Float(-180f, 180f));
        var pitch = float.DegreesToRadians(_faker.Random.Float(-60f, 60f));
        var forward = new Vector3(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw));
        var width = _faker.Random.Int(640, 2560);
        var height = _faker.Random.Int(360, 1440);
        return new CameraData(
            Matrix4x4.CreateLookAt(position, position + forward, Vector3.UnitY),
            ReversedZ.InfinitePerspective(float.DegreesToRadians(_faker.Random.Float(60f, 90f)), (float)width / height, NearPlane),
            position,
            width,
            height);
    }

    private Vector3 CreateLightDirection()
    {
        var elevation = float.DegreesToRadians(_faker.Random.Float(10f, 80f));
        var azimuth = float.DegreesToRadians(_faker.Random.Float(0f, 360f));
        return -new Vector3(MathF.Cos(elevation) * MathF.Cos(azimuth), MathF.Sin(elevation), MathF.Cos(elevation) * MathF.Sin(azimuth));
    }
}
