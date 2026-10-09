using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.UI;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.CoreMods.Tests;

public class CoreModTests
{
    private static SharpCraftSdk CreateSdk() =>
        new()
        {
            Assets = new Registry<TextureData>(),
            Blocks = new BlockRegistry(),
            Channels = new ChannelManager(NullLoggerFactory.Instance),
            Commands = new CommandRegistry(NullLogger.Instance),
            World = new Registry<IWorldGenerator>(),
            Huds = new HudRegistry(),
            Lighting = Substitute.For<ILightingSystem>(),
            GraphicsSettings = new GraphicsSettings(),
            LoggerFactory = NullLoggerFactory.Instance,
        };

    [Fact]
    public void OnEnable_WithShippedAssets_ShouldRegisterEveryMaterialLayerFromItsFile()
    {
        var sdk = CreateSdk();
        var mod = new CoreMod(sdk) { BaseDirectory = AppContext.BaseDirectory };

        mod.OnEnable();

        var stone = sdk.Assets.Get(new ResourceLocation("sharpcraft", "stone"));
        var tileLength = stone.Width * stone.Height * 4;
        stone.Data.Should().HaveCount(tileLength);
        stone.NormalData.Should().HaveCount(tileLength);
        stone.AoData.Should().HaveCount(tileLength);
        stone.MetallicData.Should().HaveCount(tileLength);
        stone.RoughnessData.Should().HaveCount(tileLength);
    }
}
