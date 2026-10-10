# Fragment: preset equivalence

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the top Decisions table

Append after the last row.

| Topic | Decision | Reason |
|---|---|---|
| Synthetic scene presets | The cross-backend equivalence test renders synthetic versions of the five scene presets, built by `SyntheticScene` from the real `World`, `Chunk`, and `BlockRegistry` types, instead of the game's seed 42 world. | The rendering tests cannot load the base game's world generator, which ships in the `SharpCraft.CoreMods` mod. The synthetic presets keep each preset's feature: its sun, an enclosure that hides the sky, or a camera in water. |
| Preset sun elevation | A synthetic preset takes its sun elevation from the game's `WorldTime.SetHour` and `Sun` at the game preset's hour, through `GameSun.CalculateElevationDegrees`. | The elevation then follows the game's sun model instead of a copy of it. The model puts the sun 15 degrees from overhead per hour from noon, so noon is 90 degrees, dawn at 5:30 is -7.5, and night at 22:00 is -60. |
| Preset feature checks | The dawn, night, and cave checks compare scene luminance in cd/m², the captured scene color divided by `DaylightModel.PreExposure` at the scene's sun elevation, rather than display values. | Auto-exposure brings every preset's display toward middle gray, so the night image displays brighter than the noon sky and display brightness cannot tell the presets apart. |

## Scene tests

In the first paragraph of Scene tests, replace

> `SyntheticScene` builds every frame's context from its `Settings` (`GraphicsSettings`), `PointLights`, and `SunElevationDegrees` (45 by default), all settable between frames.

with

> `SyntheticScene` builds every frame's context from its `Settings` (`GraphicsSettings`), `PointLights`, and `SunElevationDegrees` (45 by default), all settable between frames, and reports `IsUnderwater` when the block holding the camera is a fluid, as `GameRenderContextBuilder` decides it.

In the same paragraph, replace

> `ProjectToPixel(world)` returns the top-left pixel position of a world position under the scene's camera,

with

> `ProjectToPixel(world)` returns the top-left pixel position of a world position under the default camera,

## GPU testing

In the support-type table, replace the `SyntheticScene` row with these two rows.

| Support type | Role |
|---|---|
| `SyntheticScene` | A fixed world from the real `World`, `Chunk`, and `BlockRegistry` types. It holds three by three chunks, a ground layer at Y 0 with a grass top and dirt sides, and five stone pillars, with an atlas of three 4 by 4 textures packed by `AtlasPacker`. The default camera sits at (8, 6, -14) looking at (8, 3.5, 0) with a 70 degree reversed-Z infinite projection, and the sun stands at 30 degrees azimuth and `SunElevationDegrees` elevation, 45 by default. It renders through `SceneRenderer` into a 160 by 96 `Rgba8Unorm` target. `RenderUntilMeshed` renders frames until two consecutive frames find no dirty chunk and no pending mesh, and returns the second. `SyntheticScene(device, preset)` builds a `SyntheticPreset` scene. |
| `SyntheticPreset` | The synthetic versions of the game's scene presets, each at the sun elevation `GameSun.CalculateElevationDegrees` gives for the game preset's hour. `Noon` (12:00, 90 degrees), `Dawn` (5:30, -7.5 degrees), and `Night` (22:00, -60 degrees) keep the default camera. `Cave` (12:00) builds a stone shell from (2, 1, -4) to (14, 6, 4) with a solid roof at Y 6 on the ground layer, places the camera at (4, 3, 0.5) looking at (13, 2, 0.5) along the shell, and lights it with the game's torch light at (8.5, 1.55, 0.5): color (1, 0.55, 0.2), intensity 3, attenuation (1, 0.18, 0.10). `Underwater` (12:00) fills every non-solid block from (-4, 1, -16) to (20, 4, 12) with `SyntheticScene.Water`, so the surface is at Y 5, and places the camera at (8, 3, -12) looking at (8, 2, 0), inside the water. |

In the test class table, replace the `CrossBackendEquivalenceTests` row with

| Test class | Proves | Tolerance |
|---|---|---|
| `CrossBackendEquivalenceTests` | For each of the five `SyntheticPreset` scenes, the display on Direct3D 12 and on Vulkan differs by more than 4/255 in some color channel in at most 0.5% of texels. On each backend, for noon, dawn, and night, the top row's mean color is more than 0.1 from the bottom row's, so the image holds both sky and terrain. Each preset shows its feature on each backend. The noon top row's mean blue radiance is more than 2 times its red. The dawn mean luminance is more than 100 times below noon's. The night mean luminance is more than 30 times below dawn's. The cave top row's mean luminance is more than 10 times below the noon top row's. The underwater display's mean blue is more than 3 times its red. | 4/255 per channel, 0.5% of texels. The feature bounds sit at least 1.7 times below the measured ratios: noon 3.45, dawn 2160, night 357, cave 19.1, underwater 5.44. |

Replace the paragraph

> The equivalence tolerance absorbs rasterization and transcendental differences between drivers, while a Y flip, a winding error, or a wrong exposure on one backend moves far more than 0.5% of the texels by more than 4/255. The largest measured difference is 2/255 on hardware devices and on WARP against lavapipe.

with

> The equivalence tolerance absorbs rasterization and transcendental differences between drivers, while a Y flip, a winding error, or a wrong exposure on one backend moves far more than 0.5% of the texels by more than 4/255. One tolerance serves all five presets on hardware devices and on WARP against lavapipe. Noon, dawn, and cave differ by at most 4/255 everywhere. Night and underwater differ by up to 46/255 in isolated texels, which make up 0.02% of the image, a 25-fold margin under the 0.5% bound.

In the paragraph that lists the GPU-free tests, replace

> `SharedStructLayoutTests`, plus `SwapchainImageStatesTests`

with

> `SharedStructLayoutTests`, `GameSunTests` in `RhiGpu`, plus `SwapchainImageStatesTests`

and add this paragraph after it.

> `GameSunTests` checks that `GameSun.CalculateElevationDegrees` at a Faker hour gives 90 degrees less 15 degrees per hour from noon, within 0.05 degrees.
