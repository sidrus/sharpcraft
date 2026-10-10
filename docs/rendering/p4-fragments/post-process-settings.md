# Fragment: post-process settings

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the Decisions table

Append after the "Static meshes" row.

| Topic | Decision | Reason |
|---|---|---|
| Post-process settings | One `PostProcessSettings` class in `SharpCraft.Engine.Rendering.Pipeline` holds the HUD-editable atmosphere, volumetric, and bloom values. Each game renderer owns one instance and passes it to the HUDs as `HudContext.PostProcessing`. | The RHI renderer and the P4 volumetric and bloom passes need these values without a `Silk.NET.OpenGL` type, and one shared class lets `AtmosphereControlHud` edit either renderer. |
| Tone map and display effects | `AtmosphereControlHud` has no tone map choice and no vignette or chromatic aberration controls, and `PostProcessSettings` holds none of them. | The RHI output transform implements only the ACES Hill tone map, vignette and chromatic aberration default to off, and the P4 port list does not include them, so they are not carried into the RHI renderer. |

## Game renderer seam

Replace this sentence:

> Each frame it adds what it owns to the `HudContext` (`MeshManager`, `PostProcessing`, `Avatar`) and calls `HudManager.Draw` inside its own ImGui frame, so every HUD draws exactly once per frame after the scene.

with:

> Each frame it adds what it owns to the `HudContext` (`MeshManager`, `PostProcessing`, `Avatar`) and calls `HudManager.Draw` inside its own ImGui frame, so every HUD draws exactly once per frame after the scene. `PostProcessing` is the renderer's own `PostProcessSettings`.

Replace this sentence:

> `LegacyGlGameRenderer.Render` applies VSync, builds the render context, sets the clear color, runs `DefaultRenderPipeline.Execute`, uploads the avatar, begins the ImGui frame, draws the HUDs, and renders ImGui, in that order.

with:

> `LegacyGlGameRenderer.Render` applies VSync, copies the post-process settings into its `PostProcessingRenderer`, builds the render context, sets the clear color, runs `DefaultRenderPipeline.Execute`, uploads the avatar, begins the ImGui frame, draws the HUDs, and renders ImGui, in that order. The copy sets `ScatteringG` from `MieG`, `DensityMultiplier` from `VolumetricDensity`, and `ExtinctionMultiplier` from `VolumetricExtinction`. Every other value goes to the property of the same name.

## Render context

Replace this paragraph:

> `LegacyGlGameRenderer` passes the window size and replaces the atmosphere with the scales of its `PostProcessingRenderer`, which `AtmosphereControlHud` edits. `RhiGameRenderer` passes the framebuffer size and keeps the default atmosphere.

with:

> `LegacyGlGameRenderer` passes the window size and `RhiGameRenderer` passes the framebuffer size. Both replace the atmosphere with `PostProcessSettings.Atmosphere`, the (`RayleighScale`, `MieScale`, `OzoneScale`, `MieG`) of the settings that `AtmosphereControlHud` edits.

### Post-process settings

Add this passage under Render context, after the paragraph above.

> `PostProcessSettings` is a mutable class shared by reference, like `GraphicsSettings`. Its defaults are the legacy renderer's values.
>
> | Property | Default | Consumer |
> |---|---|---|
> | `MieG` | 0.8 | Sky, IBL bake, and volumetrics, through `AtmosphereSettings.MieG` |
> | `RayleighScale`, `MieScale`, `OzoneScale` | 1 | Sky, through `AtmosphereSettings` |
> | `VolumetricEnabled` | true | Volumetrics |
> | `VolumetricDensity` | 0.012 | Volumetrics, the scattering and extinction coefficient at the fog floor |
> | `VolumetricExtinction` | 0.005 | Volumetrics, the extra haze extinction |
> | `VolumetricSamples` | 48 | Volumetrics, the ray-march step count |
> | `VolumetricIntensity` | 0.5 | Volumetrics, the scale on the in-scatter |
> | `BloomIntensity` | 0.05 | Bloom composite strength |
> | `BloomThreshold` | 1 | Bloom source threshold |
> | `BloomMaxLuminance` | 4 | Bloom source luminance ceiling |
>
> `AtmosphereControlHud` draws while the HUD context carries both `Lighting.WorldTime` and `PostProcessing`, so it runs under both renderers. Its sections are Time of Day, Atmospheric Scattering with the Earth, Mars, Hazy, and Clear presets, Volumetrics, and Bloom.

## RHI game renderer

Replace step 6 of `RhiGameRenderer.Render`:

> 6. Build the render context through `GameRenderContextBuilder` at the framebuffer size.

with:

> 6. Build the render context through `GameRenderContextBuilder` at the framebuffer size, with the atmosphere from the renderer's `PostProcessSettings`.

Replace this sentence in step 8:

> The HUD context carries the chunk mesh manager as `MeshManager` and the avatar, and no `PostProcessing`.

with:

> The HUD context carries the chunk mesh manager as `MeshManager`, the renderer's `PostProcessSettings` as `PostProcessing`, and the avatar.
