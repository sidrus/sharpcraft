# Fragment: local exposure

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the top Decisions table

Append after the last row.

| Topic | Decision | Reason |
|---|---|---|
| Local exposure pyramid | The log-luminance pyramid is a chain of separate `R16Float` textures, one per level, each drawn by a full-screen pixel pass from the previous one. | The render graph executor rejects color attachments at mips other than 0, and pixel passes between separate textures need no new RHI command on either backend. |
| Pyramid downsample taps | `log_luminance_ps` and `log_luminance_downsample_ps` average four bilinear taps half a source texel diagonally from the destination texel's center through `SamplerLinearClamp`. | On an even source axis the taps land on the centers of the 2 by 2 source block, which is the box average `glGenerateMipmap` computes. On an odd axis the taps blend the neighboring texels in, so the footprint stays centered on the destination texel and the last row or column contributes instead of being dropped. |

## New section

Add this section after the Auto-exposure section.

> ## Local exposure
>
> `LocalExposureGraphPass` in `SharpCraft.Engine.Rendering.Frame` builds the base layer of local tone mapping, a half-resolution log-luminance pyramid of the HDR scene color. The output pass samples the region level bicubically as each pixel's neighborhood luminance and the 1 by 1 frame level as the frame average, and scales the exposure of each pixel toward the frame average. It ports the legacy `LocalExposureRenderer`, `LocalExposurePass`, `log_luminance.frag`, and the local exposure code of `fxaa.frag` and `PostProcessingRenderer`. Averaging in the log domain keeps a small bright feature from dominating its region.
>
> The top Decisions table holds the separate-level pyramid and the downsample taps.
>
> | Decision | Reason |
> |---|---|
> | Level 0 is `(max(1, width / 2), max(1, height / 2))` of the camera's screen size, and each next level halves each axis with a floor at 1, ending with the first 1 by 1 level. | It is the OpenGL mip chain of the legacy half-resolution base, so the region level six above the last covers the same screen area as the legacy `maxLod - 6`. |
> | Every level is written with `LoadOp.DontCare`. | Each pass writes every texel of its level. |
> | `Common/LocalExposure.hlsli` reads the region size with `GetDimensions` instead of taking it as a constant. | The region level is a texture of its own, so its mip 0 size is the level size, and the output pass needs no extra constant. |
>
> ### LocalExposurePyramid
>
> `LocalExposurePyramid` in `SharpCraft.Engine.Rendering.Exposure` is pure.
>
> | Member | Contents |
> |---|---|
> | `CalculateLevelSizes(width, height)` | The `Extent2D` of every level, from the half-resolution level 0 to the first 1 by 1 level. |
> | `FindRegionLevel(levelCount)` | `max(0, levelCount - 1 - 6)`, the legacy `LocalExposureLodOffset` of 6 below the last level. |
>
> ### Passes/LogLuminance.hlsl
>
> Both entries run on `fullscreen_vs` and take `LogLuminanceConstants(SourceIndex, SourceTexelSize)` from Shared structs, where `SourceTexelSize` is the reciprocal of the source texture's size.
>
> - `PSMain` (`log_luminance_ps`) reads the HDR scene color at `SourceIndex` and returns the mean of `log2(max(luminance, 1e-4))` over four taps at `Uv` plus (±0.5, ±0.5) times `SourceTexelSize`, with the Rec. 709 luminance weights (0.2126, 0.7152, 0.0722).
> - `PSDownsample` (`log_luminance_downsample_ps`) returns the mean of four taps of the previous level at the same offsets.
>
> Both sample through `SamplerLinearClamp` with `SampleLevel` at mip 0, and the top Decisions table gives the reason for the tap positions.
>
> ### Common/LocalExposure.hlsli
>
> The header holds the legacy constants `LocalExposureMinGain` (0.5), `LocalExposureMaxGain` (2.0), and `LocalExposureEdgeStop` (1.0), and two functions for the output pass.
>
> | Function | Contents |
> |---|---|
> | `SampleBaseLayer(regionIndex, uv)` | The 4-tap bicubic B-spline of the region level at `regionIndex`, read as `Texture2D<float>` through `SamplerLinearClamp` with `SampleLevel` at mip 0 and sized with `GetDimensions`. |
> | `CalculateLocalExposureGain(regionLog, frameLog, pixelLog, strength)` | `lerp(1, clamp(exp2((frameLog - regionLog) * strength), 0.5, 2.0), exp(-edge * edge))` with `edge = (pixelLog - regionLog) / LocalExposureEdgeStop`. The output pass multiplies its exposure by this gain. |
>
> | Deviation from the GLSL | Reason |
> |---|---|
> | The pyramid levels are separate textures, so `SampleBaseLayer` takes the region level's bindless index instead of a LOD, and the frame average is the 1 by 1 level instead of `textureLod` at `maxLod`. | The graph cannot attach a color mip other than 0, as the top Decisions table describes. |
> | The base level and every downsample read the source through four explicit taps instead of `glGenerateMipmap`. | The RHI has no mip generation command, and the taps reproduce the box average on even sizes. |
> | `sampleBaseLayer` is `SampleBaseLayer` and the gain computation of `compositeSceneHDR` is the function `CalculateLocalExposureGain`. | HLSL functions use PascalCase, and a function of its own lets a probe test the gain. |
>
> ### Graph passes
>
> `LocalExposureGraphPass.Add(ScenePass scene, TextureRef sceneColor)` returns `LocalExposureLevels(Region, Frame)`. `Region` is the level `FindRegionLevel` picks and `Frame` is the last level. Every level is an `R16Float` texture named "Log luminance level i" with `RenderTarget` and `ShaderResource` usage, sized by `CalculateLevelSizes` of the camera's screen size.
>
> | Pass | Uses | Pipeline | Draw |
> |---|---|---|---|
> | Log luminance | Creates level 0, `ReadTexture` on the scene color, and `WriteColor` on level 0 with `DontCare`. | `fullscreen_vs`, `log_luminance_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `LogLuminanceConstants` of the scene color and the reciprocal of the screen size. |
> | Log luminance level i, for i from 1 to the last level | Creates level i, `ReadTexture` on level i - 1, and `WriteColor` on level i with `DontCare`. | `fullscreen_vs`, `log_luminance_downsample_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `LogLuminanceConstants` of level i - 1 and the reciprocal of its size. |
>
> The levels are transients, so the passes survive culling only when a later pass reads `Region` or `Frame`.
>
> ### Local exposure tests
>
> `LocalExposurePyramidTests` in `tests/SharpCraft.Engine.Rendering.Tests/Exposure` need no GPU. For Faker even sizes, Faker odd sizes, and a Faker height with a width of 1, `CalculateLevelSizes` equals the OpenGL mip chain of the floored half-resolution base, and (64, 8) gives (32, 4), (16, 2), (8, 1), (4, 1), (2, 1), (1, 1), so the shorter axis stays at 1. `FindRegionLevel` returns `levelCount - 7` for a Faker count above 7 and 0 for a count from 1 to 7.
>
> `LocalExposureTests` in `RhiGpu` run on both backends. `LogLuminancePyramidCapture` writes a gray `Rgba16Float` scene color through `GpuProbe.WriteTexture`, imports it, adds `LocalExposureGraphPass.Add` over a context whose camera has the scene's size, and copies every level into an `Rgba32Float` target through `GraphProbe.hlsl`'s `PSSample`, because the levels are transients.
>
> | Case | Proves | Tolerance |
> |---|---|---|
> | A uniform scene of Faker luminance L from 2^-16 to 2^13 at a Faker size from 2 to 96 on each axis | Every texel of every level holds `log2(max(L, 1e-4))`. | 1e-2 |
> | A scene whose left half has Faker luminance L1 and right half L2, at a Faker power-of-two size | The frame level holds `(log2(L1) + log2(L2)) / 2`. | 2e-2 |
> | The probe `LocalExposureGain.hlsl` with Faker region, frame, and pixel logs and strength | `CalculateLocalExposureGain` matches the legacy formula, including inputs whose unclamped gain lies above 2 and below 0.5. | 1e-4 |
> | The probe `BaseLayerSample.hlsl` over a uniform `R16Float` region of Faker size and value at a Faker uv | `SampleBaseLayer` returns the region's value. | 1e-3 |

## Shader toolchain, Source layout

Add these rows to the manifest table after the `copy_ps` row, unless the P4 shader scaffold has already added them.

| Name | Source | Entry point | Stage |
|---|---|---|---|
| `log_luminance_ps`, `log_luminance_downsample_ps` | `Passes/LogLuminance.hlsl` | `PSMain`, `PSDownsample` | Pixel |

Add this row to the header table after the `Common/Ibl.hlsli` row.

| Header | Contents |
|---|---|
| `Common/LocalExposure.hlsli` | `LocalExposureMinGain`, `LocalExposureMaxGain`, `LocalExposureEdgeStop`, `SampleBaseLayer`, and `CalculateLocalExposureGain`, described in Local exposure. |

## Shader toolchain, Shared structs

Add this passage after the `CopyConstants` table.

> `LogLuminanceConstants`, 12 bytes, pass constants of `log_luminance_ps` and `log_luminance_downsample_ps`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `SourceIndex` | `uint` |
> | 4 | `SourceTexelSize` | `float2` |

## Shader toolchain, Passes

Add this bullet after the `water_vs` and `water_ps` bullet.

> - `log_luminance_ps` and `log_luminance_downsample_ps` build the local exposure pyramid, as Local exposure describes.

## GPU testing, Renderer GPU tests

Add this row to the probe table after the `CubeConvention.hlsl` row.

| Probe | Entries | Mirror | Contents |
|---|---|---|---|
| `LocalExposureGain.hlsl`, `BaseLayerSample.hlsl` | `CSMain` | `LocalExposureGainConstants`, `BaseLayerSampleConstants` | Described in Local exposure tests. |

Add this row to the feature test class table after the `WaterPassTests` row.

| Test classes | Section |
|---|---|
| `LocalExposureTests` | Local exposure tests |

In the paragraph that lists the GPU-free tests, replace

> `WaterGraphPassTests`, `ShadowCascadesTests`,

with

> `WaterGraphPassTests`, `LocalExposurePyramidTests`, `ShadowCascadesTests`,

## Phases, P4

In the P4 **TDD** paragraph, replace

> Ported invariants from `TemporalAa`, `AutoExposureConvergence`, and `BloomPyramid` on both backends,

with

> Ported invariants from `TemporalAa`, `AutoExposureConvergence`, and `BloomPyramid` on both backends, the local exposure pyramid sizes, levels, gain, and base layer sample,
