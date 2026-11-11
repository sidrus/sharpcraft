using SharpCraft.CoreMods.Blocks;
using SharpCraft.CoreMods.Commands;
using SharpCraft.CoreMods.UI;
using SharpCraft.CoreMods.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Lifecycle;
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

    private static readonly string[] _verticallyBoundedMaterialNames = ["grass_side"];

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

    private void RegisterMaterials()
    {
        var blocksDir = Path.Combine(BaseDirectory, "Assets", "Textures", "Blocks");

        foreach (var name in _materialNames)
        {
            var material = new BlockMaterial(
                Path.Combine(blocksDir, $"{name}.png"),
                Path.Combine(blocksDir, $"{name}_n.png"),
                Path.Combine(blocksDir, $"{name}_s.png"),
                !_verticallyBoundedMaterialNames.Contains(name));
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