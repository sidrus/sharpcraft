using System.Numerics;
using SharpCraft.Engine.Rhi;
using SharpCraft.Rendering.TestSupport;

namespace SharpCraft.Engine.Rendering.Tests.RhiGpu;

/// <summary>
/// Reads every texel of a cube through its cube view, because a cube view cannot be loaded or copied by texel.
/// <c>CubeConvention.hlsl</c>'s <c>CSSample</c> point-samples the cube at <c>CubeDirection</c> of each texel center into an <c>Rgba32Float</c> array.
/// </summary>
/// <param name="device">The device under test.</param>
public sealed class CubeTexelReader(IGpuDevice device)
{
    private const int Faces = TextureDescValidator.CubeFaces;
    private const int GroupSize = 8;

    private static readonly ShaderManifestEntry _sample = new("cube_convention_sample_cs", "CubeConvention.hlsl", "CSSample", ShaderStage.Compute, []);

    /// <summary>
    /// Samples mip 0 of a cube in a frame of its own and returns each face's texels in row-major order.
    /// The cube must already be readable by compute shaders. Call between frames.
    /// </summary>
    /// <param name="cube">The cube's shader-resource view.</param>
    /// <param name="size">The face size of mip 0 in texels.</param>
    /// <returns>The texels of faces +X, -X, +Y, -Y, +Z, and -Z.</returns>
    public IReadOnlyList<Vector4[]> Read(BindlessIndex cube, int size)
    {
        var probe = new GpuProbe(device);
        var output = probe.CreateTexture(new TextureDesc(
            size,
            size,
            1,
            Format.Rgba32Float,
            TextureUsage.UnorderedAccess | TextureUsage.CopySource,
            TextureDimension.Texture2D,
            Faces));
        var outputView = device.CreateUnorderedAccessView(output.Handle, new TextureViewDesc(Format.Rgba32Float, 0, 1, TextureViewDimension.Texture2DArray, 0, Faces));
        var pipeline = device.CreateComputePipeline(new ComputePipelineDesc(probe.CompileShader(_sample)), _sample.Name);

        var commands = device.BeginFrame();
        commands.Barrier([], [], [output.TransitionTo(TextureState.ComputeWrite)]);
        commands.SetPipeline(pipeline);
        commands.PushConstants(new CubeConventionConstants(cube.Value, outputView.Value, (uint)size));
        commands.Dispatch(ComputeGroups.Count(size, GroupSize), ComputeGroups.Count(size, GroupSize), Faces);
        device.EndFrame(commands);

        var faces = Enumerable.Range(0, Faces)
            .Select(face => probe.ReadTexture(output, new TextureRegion(0, 0, 0, size, size, face)))
            .ToList();
        device.Release(pipeline);
        device.Release(outputView);
        device.Release(output.Handle);
        return faces;
    }
}
