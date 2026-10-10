using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.UI;
using SharpCraft.Sdk.Blocks;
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
            Materials = new Registry<BlockMaterial>(),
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

    [Fact]
    public void OnEnable_WithShippedAssets_ShouldResolveEveryBlockFaceToARegisteredMaterial()
    {
        var sdk = CreateSdk();
        var mod = new CoreMod(sdk) { BaseDirectory = AppContext.BaseDirectory };

        mod.OnEnable();

        var unresolved = sdk.Blocks.All
            .SelectMany(entry => new[]
            {
                (Block: entry.Key, Face: "top", Material: entry.Value.MaterialTop ?? entry.Value.MaterialSides),
                (Block: entry.Key, Face: "bottom", Material: entry.Value.MaterialBottom ?? entry.Value.MaterialSides),
                (Block: entry.Key, Face: "sides", Material: entry.Value.MaterialSides),
            })
            .Where(face => face.Material is not { } material || !sdk.Materials.TryGet(material, out _))
            .ToList();
        unresolved.Should().BeEmpty();
    }

    [Fact]
    public void OnEnable_WithShippedAssets_ShouldRegisterMaterialsWhoseFilesExist()
    {
        var sdk = CreateSdk();
        var mod = new CoreMod(sdk) { BaseDirectory = AppContext.BaseDirectory };

        mod.OnEnable();

        var missing = sdk.Materials.All
            .SelectMany(entry => new[] { entry.Value.AlbedoPath, entry.Value.NormalPath, entry.Value.SpecularPath }
                .Select(path => (Material: entry.Key, Path: path)))
            .Where(file => file.Path is null || !File.Exists(file.Path))
            .ToList();
        sdk.Materials.All.Should().NotBeEmpty();
        missing.Should().BeEmpty();
    }
}
