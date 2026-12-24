using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.CoreMods.Tests;

internal static class SdkFactory
{
    private const int ChangesPerStep = 16;

    public static SharpCraftSdk CreateSdk() => CreateSdk(new BlockRegistry());

    private static SharpCraftSdk CreateSdk(BlockRegistry blocks) => new()
    {
        Materials = new Registry<BlockMaterial>(),
        Blocks = blocks,
        Channels = new ChannelManager(NullLoggerFactory.Instance),
        Commands = new CommandRegistry(NullLogger.Instance),
        World = new Registry<IWorldGenerator>(),
        WorldCommands = new WorldCommandQueue(blocks, ChangesPerStep),
        Huds = new HudRegistry(),
        Lighting = Substitute.For<ILightingSystem>(),
        GraphicsSettings = new GraphicsSettings(),
        LoggerFactory = NullLoggerFactory.Instance,
    };
}