using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;
using TextureLayout = SharpCraft.Engine.Rhi.TextureLayout;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Builds the Hi-Z depth pyramid, whose every texel holds the nearest reversed-Z depth of its footprint in the depth.
/// </summary>
public static class HiZGraphPass
{
    private const int GroupSize = 8;

    private static readonly ComputePipelineKey _copy = new("hiz_copy_cs");
    private static readonly ComputePipelineKey _reduce = new("hiz_reduce_cs");
    private static readonly TextureAccess _undefined = new(BarrierSync.None, BarrierAccess.NoAccess, TextureLayout.Undefined);

    private static readonly GlobalBarrier[] _mipBarrier =
    [
        new(BarrierSync.ComputeShading, BarrierSync.ComputeShading, BarrierAccess.UnorderedAccess, BarrierAccess.UnorderedAccess)
    ];

    /// <summary>
    /// Prepares the buffer at the camera's screen size, imports it with undefined contents, and adds the "Hi-Z build" compute pass,
    /// which copies the depth into mip 0 and reduces each further mip from the one before it.
    /// </summary>
    /// <returns>The imported pyramid, left in the unordered-access layout until a reader's <c>ReadTexture</c> moves it.</returns>
    public static HiZLevels Add(ScenePass scene, HiZDraw draw)
    {
        var camera = scene.Context.Camera;
        var size = new Extent2D(camera.ScreenWidth, camera.ScreenHeight);
        var buffer = draw.Buffer;
        buffer.Prepare(size);
        var dispatches = CreateDispatches(buffer.Desc, buffer.MipViews);
        var pyramid = scene.Graph.ImportTexture("Hi-Z", buffer.Texture, buffer.Desc, _undefined, null);
        scene.Graph.AddPass(
            "Hi-Z build",
            pass =>
            {
                pass.ReadTexture(draw.Depth, BarrierSync.ComputeShading);
                pass.ReadWriteStorage(pyramid);
            },
            context =>
            {
                var commands = context.Commands;
                commands.SetPipeline(scene.Pipelines.Get(_copy));
                Dispatch(commands, dispatches[0] with { SourceIndex = context.ResolveBindless(draw.Depth).Value });
                commands.SetPipeline(scene.Pipelines.Get(_reduce));
                foreach (var reduction in dispatches.Skip(1))
                {
                    commands.Barrier(_mipBarrier, [], []);
                    Dispatch(commands, reduction);
                }
            });
        return new HiZLevels(pyramid, buffer.MipCount, size);
    }

    private static HiZConstants[] CreateDispatches(TextureDesc desc, IReadOnlyList<BindlessIndex> mipViews) =>
        Enumerable.Range(0, desc.MipLevels)
            .Select(mip =>
            {
                var source = RenderGraphCompiler.CalculateMipSize(desc, Math.Max(mip - 1, 0));
                var destination = RenderGraphCompiler.CalculateMipSize(desc, mip);
                return new HiZConstants
                {
                    SourceIndex = mip == 0 ? 0 : mipViews[mip - 1].Value,
                    DestinationIndex = mipViews[mip].Value,
                    SourceWidth = (uint)source.Width,
                    SourceHeight = (uint)source.Height,
                    DestinationWidth = (uint)destination.Width,
                    DestinationHeight = (uint)destination.Height
                };
            })
            .ToArray();

    private static void Dispatch(ICommandList commands, HiZConstants constants)
    {
        commands.PushConstants(constants);
        commands.Dispatch(CountGroups(constants.DestinationWidth), CountGroups(constants.DestinationHeight), 1);
    }

    private static int CountGroups(uint size) => (int)((size + GroupSize - 1) / GroupSize);
}
