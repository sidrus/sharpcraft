using Microsoft.Extensions.Logging;
using SharpCraft.CoreMods.Blocks;
using SharpCraft.CoreMods.Commands;
using SharpCraft.CoreMods.UI;
using SharpCraft.CoreMods.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Assets;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Lifecycle;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.Resources;

namespace SharpCraft.CoreMods;

/// <summary>
/// Core mod that registers the default vanilla blocks.
/// </summary>
public sealed class CoreMod(ISharpCraftSdk sdk) : IMod
{
    internal const string Namespace = "sharpcraft";

    private static readonly string[] _materialNames =
        ["grass_top", "stone", "dirt", "grass_side", "bedrock", "sand", "water", "glowstone"];

    public ModManifest Manifest => new(
        Id: Namespace,
        Name: "Core",
        Author: "Ejafi Software",
        Version: "0.0.1",
        Dependencies: [],
        Capabilities: ["blocks", "world-gen"],
        Entrypoints: ["SharpCraft.CoreMods.dll"]
    );

    public string BaseDirectory { get; set; } = string.Empty;

    public void OnEnable()
    {
        LoadTextures();
        RegisterMaterials();
        RegisterDefaultBlocks();
        RegisterWorldGenerators();
        RegisterHuds();
        RegisterCommands();
    }

    private void RegisterCommands()
    {
        DefaultCommands.Register(sdk);
    }

    private void RegisterHuds()
    {
        sdk.Huds.RegisterHud(new MainHud());
        sdk.Huds.RegisterHud(new DebugHud());
        sdk.Huds.RegisterHud(new GraphicsSettingsHud(sdk.GraphicsSettings));
        sdk.Huds.RegisterHud(new DeveloperHud());
    }

    public void OnDisable()
    {
        // No cleanup needed
    }

    private void RegisterWorldGenerators()
    {
        sdk.World.Register(new ResourceLocation(Namespace, "default"), new DefaultWorldGenerator());
    }

    private void LoadTextures()
    {
        var assetsDir = Path.Combine(BaseDirectory, "Assets", "Textures");
        var material = new Material(Path.Combine(assetsDir, "terrain.png"))
        {
            NormalPath = Path.Combine(assetsDir, "normals.png"),
            AmbientOcclusionPath = Path.Combine(assetsDir, "ao.png"),
            MetallicPath = Path.Combine(assetsDir, "metallic.png"),
            RoughnessPath = Path.Combine(assetsDir, "roughness.png")
        };

        var textureMapping = new Dictionary<string, int>
        {
            { "grass_top", 0 },
            { "stone", 1 },
            { "dirt", 2 },
            { "grass_side", 3 },
            { "bedrock", 17 },
            { "sand", 18 },
            { "water", 19 }
        };

        var textureData = TextureLoader.LoadTexturesFromAtlas(
            material,
            textureMapping,
            sdk.LoggerFactory.CreateLogger<CoreMod>());

        foreach (var (name, data) in textureData)
        {
            var rl = new ResourceLocation(Namespace, name);
            sdk.Assets.Register(rl, data);
        }
    }

    private void RegisterMaterials()
    {
        var blocksDir = Path.Combine(BaseDirectory, "Assets", "Textures", "Blocks");

        foreach (var name in _materialNames)
        {
            var material = new BlockMaterial(
                Path.Combine(blocksDir, $"{name}.png"),
                Path.Combine(blocksDir, $"{name}_n.png"),
                Path.Combine(blocksDir, $"{name}_s.png"));
            sdk.Materials.Register(new ResourceLocation(Namespace, name), material);
        }
    }

    private void RegisterDefaultBlocks()
    {
        foreach (var def in CoreBlocks.Definitions)
        {
            sdk.Blocks.Register(def.Id, def);
        }
    }
}