using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SharpCraft.Engine.Blocks;
using SharpCraft.Engine.Commands;
using SharpCraft.Engine.Messaging;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Lifecycle;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Tests.Lifecycle;

public class ModReloadTests
{
    private static readonly ResourceLocation Grass = new("contentmod", "grass");
    private static readonly ResourceLocation Stone = new("contentmod", "stone");

    /// <summary>
    /// A mod whose OnEnable registers one of everything, so a reload can be observed through the
    /// registries rather than through the mod itself.
    /// </summary>
    private sealed class ContentMod(ISharpCraftSdk sdk) : IMod
    {
        public ModManifest Manifest => new(
            Id: "contentmod",
            Name: "Content",
            Author: "Test",
            Version: "1.0.0",
            Dependencies: [],
            Capabilities: [],
            Entrypoints: ["contentmod.dll"]);

        public string BaseDirectory { get; set; } = string.Empty;

        public float Friction { get; set; } = 0.5f;

        public void OnEnable()
        {
            sdk.Blocks.Register(Grass, new BlockDefinition(Grass, "Grass", Friction: Friction));
            sdk.Blocks.Register(Stone, new BlockDefinition(Stone, "Stone"));
            sdk.Huds.RegisterHud(new StubHud());
            sdk.Commands.RegisterCommand("contentmod", _ => { });
        }

        public void OnDisable()
        {
        }
    }

    /// <summary>A HUD that draws nothing, used to observe duplicate registration.</summary>
    private sealed class StubHud : IHud
    {
        public string Name => "ContentHud";

        public void Draw(double deltaTime, IGui gui, IHudContext context)
        {
        }
    }

    private static (SharpCraftSdk Sdk, BlockRegistry Blocks, HudRegistry Huds) CreateSdk()
    {
        var blocks = new BlockRegistry();
        var huds = new HudRegistry();
        var sdk = new SharpCraftSdk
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

        return (sdk, blocks, huds);
    }

    [Fact]
    public void OnEnable_RunAgain_ShouldNotDuplicateHudRegistrations()
    {
        var (sdk, _, huds) = CreateSdk();
        var mod = new ContentMod(sdk);
        mod.OnEnable();

        mod.OnEnable();

        huds.RegisteredHuds.Should().ContainSingle();
    }

    [Fact]
    public void OnEnable_RunAgain_ShouldKeepBlockIdsStable()
    {
        var (sdk, blocks, _) = CreateSdk();
        var mod = new ContentMod(sdk);
        mod.OnEnable();
        var grassId = blocks.GetId(Grass);
        var stoneId = blocks.GetId(Stone);

        mod.OnEnable();

        (blocks.GetId(Grass), blocks.GetId(Stone)).Should().Be((grassId, stoneId));
    }

    [Fact]
    public void OnEnable_RunAgainAfterEditingContent_ShouldServeTheEditedDefinition()
    {
        var (sdk, blocks, _) = CreateSdk();
        var mod = new ContentMod(sdk);
        mod.OnEnable();

        mod.Friction = 0.9f;
        mod.OnEnable();

        blocks.GetById(blocks.GetId(Grass))?.Friction.Should().Be(0.9f);
    }

    [Fact]
    public void OnEnable_RunAgain_ShouldLeaveTheBlockCountUnchanged()
    {
        var (sdk, blocks, _) = CreateSdk();
        var mod = new ContentMod(sdk);
        mod.OnEnable();

        mod.OnEnable();

        blocks.Count.Should().Be(2);
    }
}
