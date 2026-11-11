using System.Numerics;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rhi.Tests.Gpu;

[Collection(RhiGpuCollection.Name)]
[Trait("Category", "Gpu")]
public class SamplerSlotTests(GpuDeviceFixture fixture)
{
    private const float Tolerance = 0.01f;
    private const int GroupSize = 64;
    private const float FirstTexelCenter = 0.25f;
    private const float TexelBoundary = 0.5f;
    private const float SecondTexelCenter = 0.75f;
    private const float LeftOfTexelBoundary = 0.375f;
    private const float LeftEdge = 0f;
    private const float Row = 0.5f;
    private const float BetweenMips = 0.3f;
    private const float AnisotropicBlendMargin = 0.05f;
    private const float NearDepth = 0.25f;
    private const float FarDepth = 0.75f;
    private const float Reference = 0.5f;

    private static readonly ShaderManifestEntry _sample = new("sample_texture_cs", "SampleTexture.hlsl", "CSSample", ShaderStage.Compute, []);
    private static readonly ShaderManifestEntry _sampleCompare = new("sample_compare_cs", "SampleTexture.hlsl", "CSSampleCompare", ShaderStage.Compute, []);

    private static readonly Vector4[] _filterCoordinates =
    [
        new(LeftOfTexelBoundary, Row, 0f, 0f),
        new(LeftEdge, Row, 0f, 0f),
        new(LeftOfTexelBoundary, Row, BetweenMips, 0f)
    ];

    private static readonly (SamplerSlot Slot, float[] Lowest, float[] Highest)[] _filterSlots =
    [
        (SamplerSlot.PointClamp, [0f, 0f, 0f], [0f, 0f, 0f]),
        (SamplerSlot.LinearClamp, [0.25f, 0f, 0.25f], [0.25f, 0f, 0.25f]),
        (SamplerSlot.LinearWrap, [0.25f, 0.5f, 0.25f], [0.25f, 0.5f, 0.25f]),
        (SamplerSlot.AnisotropicWrap, [0.25f, 0.5f, 0.25f + AnisotropicBlendMargin], [0.25f, 0.5f, 1f - AnisotropicBlendMargin]),
        (SamplerSlot.TrilinearClamp, [0.25f, 0f, 0.475f], [0.25f, 0f, 0.475f])
    ];

    private static readonly GpuBackend[] _backends = [GpuBackend.D3D12, GpuBackend.Vulkan];

    public static TheoryData<GpuBackend, SamplerSlot, float[], float[]> FilterSlots
    {
        get
        {
            var data = new TheoryData<GpuBackend, SamplerSlot, float[], float[]>();
            foreach (var backend in _backends)
            {
                foreach (var (slot, lowest, highest) in _filterSlots)
                {
                    data.Add(backend, slot, lowest, highest);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(FilterSlots))]
    public void SampleLevel_WhenTheSlotFilters_ShouldMatchTheSlotDefinition(GpuBackend backend, SamplerSlot slot, float[] lowest, float[] highest)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var texture = probe.CreateTexture(new TextureDesc(2, 1, 2, Format.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var view = device.CreateShaderResourceView(texture.Handle, new TextureViewDesc(Format.Rgba8Unorm, 0, 2));
        byte[] blackThenWhite = [0, 0, 0, 255, 255, 255, 255, 255];
        byte[] white = [255, 255, 255, 255];
        probe.WriteTexture(texture, [blackThenWhite, white]);

        var samples = Sample(probe, new SampleRequest(texture, view, slot, _filterCoordinates));
        device.Release(view);
        device.Release(texture.Handle);

        var inRange = lowest
            .Zip(highest)
            .Select(range => (Action<float>)(red => red.Should().BeInRange(range.First - Tolerance, range.Second + Tolerance)))
            .ToArray();
        samples.Select(sample => sample.X).Should().SatisfyRespectively(inRange);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleLevel_WhenTheSlotIsAnisotropicWrapClampV_ShouldWrapAcrossTheLeftEdgeAndClampAtTheTopEdge(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var texture = probe.CreateTexture(new TextureDesc(2, 2, 1, Format.Rgba8Unorm, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var view = device.CreateShaderResourceView(texture.Handle, new TextureViewDesc(Format.Rgba8Unorm, 0, 1));
        byte[] blackTopLeft = [0, 0, 0, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255];
        probe.WriteTexture(texture, [blackTopLeft]);
        Vector4[] coordinates =
        [
            new(LeftEdge, FirstTexelCenter, 0f, 0f),
            new(FirstTexelCenter, LeftEdge, 0f, 0f)
        ];

        var samples = Sample(probe, new SampleRequest(texture, view, SamplerSlot.AnisotropicWrapClampV, coordinates));
        device.Release(view);
        device.Release(texture.Handle);

        samples.Select(sample => sample.X).Should().SatisfyRespectively(
            red => red.Should().BeApproximately(0.5f, Tolerance),
            red => red.Should().BeApproximately(0f, Tolerance));
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    [Theory]
    [InlineData(GpuBackend.D3D12)]
    [InlineData(GpuBackend.Vulkan)]
    public void SampleCmpLevelZero_WhenTheSlotIsShadowCompare_ShouldPassWhereTheReferenceIsGreaterAndFilterLinearly(GpuBackend backend)
    {
        var device = fixture.GetDevice(backend);
        var probe = new GpuProbe(device);
        var texture = probe.CreateTexture(new TextureDesc(2, 1, 1, Format.D32Float, TextureUsage.ShaderResource | TextureUsage.CopyDest));
        var view = device.CreateShaderResourceView(texture.Handle, new TextureViewDesc(Format.D32Float, 0, 1));
        float[] depths = [NearDepth, FarDepth];
        probe.WriteTexture(texture, [MemoryMarshal.AsBytes(depths.AsSpan()).ToArray()]);
        Vector4[] coordinates =
        [
            new(FirstTexelCenter, Row, 0f, Reference),
            new(SecondTexelCenter, Row, 0f, Reference),
            new(TexelBoundary, Row, 0f, Reference),
            new(FirstTexelCenter, Row, 0f, NearDepth)
        ];

        var samples = Sample(probe, new SampleRequest(texture, view, SamplerSlot.ShadowCompare, coordinates));
        device.Release(view);
        device.Release(texture.Handle);

        samples.ShouldBeApproximately([new(1f, 0f, 0f, 1f), new(0f, 0f, 0f, 1f), new(0.5f, 0f, 0f, 1f), new(0f, 0f, 0f, 1f)], Tolerance);
        device.Diagnostics.ValidationErrorCount.Should().Be(0);
    }

    private static Vector4[] Sample(GpuProbe probe, SampleRequest request)
    {
        var device = probe.Device;
        var count = request.Coordinates.Count;
        var entry = request.Slot == SamplerSlot.ShadowCompare ? _sampleCompare : _sample;
        var output = probe.CreateTexture(new TextureDesc(count, 1, 1, Format.Rgba32Float, TextureUsage.UnorderedAccess | TextureUsage.CopySource));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(entry)), entry.Name);

        var commands = device.BeginFrame();
        var coordinates = device.AllocateUpload(count * Marshal.SizeOf<Vector4>(), Marshal.SizeOf<Vector4>());
        MemoryMarshal.AsBytes(request.Coordinates.ToArray().AsSpan()).CopyTo(coordinates.Span);
        commands.Barrier([], [], [request.Texture.TransitionTo(TextureState.ComputeRead), output.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new SampleTextureConstants(request.View.Value, (uint)request.Slot, outputView.Value, coordinates.RawView.Value, (uint)coordinates.Offset, (uint)count));
        commands.Dispatch(ComputeGroups.Count(count, GroupSize), 1, 1);
        device.EndFrame(commands);
        var samples = probe.ReadTexture(output, new TextureRegion(0, 0, 0, count, 1));
        device.Release(outputView);
        device.Release(output.Handle);
        return samples;
    }
}
