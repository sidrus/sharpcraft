using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Tests.Lifecycle;

internal static class SdkFactory
{
    public static SharpCraftSdk CreateSdk() => CreateSdk(new BlockRegistry(), new HudRegistry());

    public static SharpCraftSdk CreateSdk(BlockRegistry blocks, HudRegistry huds) => new()
    {
        Materials = new Registry<BlockMaterial>(),
        Blocks = blocks,
        Channels = new ChannelManager(NullLoggerFactory.Instance),
        Commands = new CommandRegistry(NullLogger.Instance),
        World = new Registry<IWorldGenerator>(),
        WorldCommands = new WorldCommandQueue(blocks, 1),
        Huds = huds,
        Lighting = Substitute.For<ILightingSystem>(),
        GraphicsSettings = new GraphicsSettings(),
        LoggerFactory = NullLoggerFactory.Instance,
    };
}