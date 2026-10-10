# Adding a Custom Block to SharpCraft

This guide explains how to add a new block to the game using the SharpCraft SDK. We will use a "Smooth Stone" block as an example.

## Prerequisites
- **Namespacing**: Block and material IDs follow the `namespace:id` pattern (e.g., `mymod:smooth_stone`) and are `ResourceLocation` values.
- **Assets**: A mod resolves its files from `BaseDirectory`, the mod's own directory, which the loader sets before `OnEnable`.

---

## Block Materials

A block's look comes from a `BlockMaterial`, a LabPBR 1.3 texture set registered in `ISharpCraftSdk.Materials`. LabPBR is the format Minecraft resource packs ship, so a pack's textures work unconverted.

```csharp
public sealed record BlockMaterial(string AlbedoPath, string? NormalPath = null, string? SpecularPath = null);
```

Every file in a set is a square power-of-two PNG, and all files in one set share one size. Paths are absolute, so build them from `BaseDirectory`. A set named `smooth_stone` uses these files:

| File | Content |
| :--- | :--- |
| `smooth_stone.png` | Albedo in sRGB, with alpha. |
| `smooth_stone_n.png` | LabPBR normal map, described below. |
| `smooth_stone_s.png` | LabPBR specular map, described below. |

The `_n` channels:

| Channel | Meaning |
| :--- | :--- |
| R | Normal X, 0 is left and 255 is right. |
| G | Normal Y in DirectX convention, 0 is up and 255 is down. |
| B | Ambient occlusion, linear, 255 is unoccluded. |
| A | Height, linear, 255 is the surface and 0 is 25% depth. Use 1 as the minimum. |

The `_s` channels:

| Channel | Meaning |
| :--- | :--- |
| R | Perceptual smoothness, 1 minus perceptual roughness. |
| G | F0 as value/255 for 0 to 229 (10 is about 0.04 for dielectrics); 255 means a metal that takes its F0 from the albedo. |
| B | Porosity and subsurface scattering. |
| A | Emission, 0 to 254 linear up to 100%; 255 means no emission. |

The core mod ships its sets under `Assets/Textures/Blocks/` and registers them in `RegisterMaterials`, before it registers its blocks.

---

## Tier 1: Compiled Mod (C# DLL)
Tier 1 mods are best for complex logic and high-performance features.

### 1. Implement `IMod`
Create a class that implements the `IMod` interface. The engine injects the SDK through the constructor.

```csharp
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Lifecycle;
using SharpCraft.Sdk.Resources;

namespace MyStoneMod;

public sealed class StoneMod(ISharpCraftSdk sdk) : IMod
{
    public ModManifest Manifest => new(
        Id: "my_stone_mod",
        Name: "Stone Expansion",
        Author: "Developer",
        Version: "1.0.0",
        Dependencies: [],
        Capabilities: ["blocks"],
        Entrypoints: ["MyStoneMod.dll"]);

    public string BaseDirectory { get; set; } = string.Empty;

    public void OnEnable()
    {
        var textures = Path.Combine(BaseDirectory, "Assets", "Textures", "Blocks");
        var material = new ResourceLocation("my_stone_mod", "smooth_stone");
        sdk.Materials.Register(material, new BlockMaterial(
            Path.Combine(textures, "smooth_stone.png"),
            Path.Combine(textures, "smooth_stone_n.png"),
            Path.Combine(textures, "smooth_stone_s.png")));

        var smoothStone = new BlockDefinition(
            Id: new ResourceLocation("my_stone_mod", "smooth_stone"),
            Name: "Smooth Stone",
            Friction: 0.6f,
            MaterialSides: material);

        sdk.Blocks.Register(smoothStone.Id, smoothStone);
    }

    public void OnDisable()
    {
    }
}
```

---

## Tier 2: Scripted Mod (.csx)
Tier 2 mods are lightweight scripts for quick content additions.

### 1. Create `mod.json`
Every mod needs a manifest file in its root directory.

```json
{
  "id": "script_stone_mod",
  "name": "Scripted Stone",
  "author": "Modder",
  "version": "1.0.0",
  "entrypoints": ["scripts/main.csx"]
}
```

### 2. Write the Script (`scripts/main.csx`)
The script has direct access to the `Sdk` global object.

```csharp
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Resources;

var scriptedStone = new BlockDefinition(
    Id: new ResourceLocation("script_stone_mod", "magic_stone"),
    Name: "Magic Stone",
    Friction: 0.8f
);

Sdk.Blocks.Register(scriptedStone.Id, scriptedStone);
```

---

## Block Properties

The `BlockDefinition` record supports these properties:

| Property | Type | Default | Description |
| :--- | :--- | :--- | :--- |
| `Id` | `ResourceLocation` | *Required* | Unique ID in `namespace:id` format. |
| `Name` | `string` | *Required* | Display name in the UI. |
| `Flags` | `BlockFlags` | `Solid` | `Solid` collides, `Transparent` renders the faces behind it, `Fluid` is swum through. |
| `Friction` | `float` | `0.8f` | Movement friction on top of the block. |
| `Fluid` | `FluidProperties?` | `null` | Swimming behavior for fluid blocks. |
| `TextureTop` | `ResourceLocation?` | `null` | Texture in `ISharpCraftSdk.Assets` for the top face. The renderer does not read it. |
| `TextureBottom` | `ResourceLocation?` | `null` | Texture for the bottom face. The renderer does not read it. |
| `TextureSides` | `ResourceLocation?` | `null` | Texture for the four side faces. The renderer does not read it. |
| `MaterialTop` | `ResourceLocation?` | `null` | Material in `ISharpCraftSdk.Materials` for the top face. Falls back to `MaterialSides`. |
| `MaterialBottom` | `ResourceLocation?` | `null` | Material for the bottom face. Falls back to `MaterialSides`. |
| `MaterialSides` | `ResourceLocation?` | `null` | Material for the four side faces. |

The renderer draws block faces from the `Material*` LabPBR sets, and the hotbar shows a block's `MaterialSides` albedo, or its `MaterialTop` albedo when it has no side material. A face with no material meshes with zero uvs, so it shows the top-left texel of the first registered material.
