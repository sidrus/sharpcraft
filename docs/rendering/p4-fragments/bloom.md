# Fragment: bloom

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New rows for the top Decisions table

Append after the last row.

| Topic | Decision | Reason |
|---|---|---|
| Bloom upsample | Each upsample writes a separate "Bloom up i" texture. Its shader lerps the downsampled level i toward the 3x3 tent of the next smaller level by `BloomPyramid.CalculateUpsampleWeight`, which is the legacy constant alpha accumulated / (accumulated + 1). | `BlendMode` has no constant-alpha member, and the shader lerp needs none. A pass cannot sample the texture it renders into, so the result goes to a new texture instead of back into the downsampled level. |
| Bloom pyramid | The pyramid is a chain of single-mip transient `Rgba16Float` textures, one per level, and not the mips of one texture. | Color attachments stay at mip 0 of layer 0, as the Render graph decisions describe, so each level must be its own texture to be rendered into. |

## Bloom

Insert this section after the Local exposure section.

> ## Bloom
>
> `BloomGraphPass` in `SharpCraft.Engine.Rendering.Frame` builds the dual-filter HDR bloom pyramid from the scene color. It ports the legacy `BloomPass`, `BloomRenderer`, `bloom_down.frag`, and `bloom_up.frag`. The pyramid downsamples the source through at most 6 levels with a 13-tap filter, applying a Karis average and a soft-knee prefilter capped at the maximum luminance on the first level, then upsamples back to level 0 with a 3x3 tent so that every level weighs equally in the result. The output pass composites the result.
>
> The top Decisions table holds the upsample lerp and the pyramid textures.
>
> | Decision | Reason |
> |---|---|
> | `BloomUpConstants` puts `SourceTexelSize` first. | After three 4-byte members the `float2` would straddle a 16-byte boundary, which Shared structs forbids. |
> | Both shaders write 1 to alpha. | The legacy shaders write a `vec3`, which leaves the alpha of the `Rgba16Float` target undefined. The pixel shader must return a `float4`, and no pass reads the bloom's alpha. |
> | The upsample reads the downsampled level with `SampleLevel` at the pixel's uv. | The destination and the downsampled level have the same size, so the uv lies at a texel center, and linear filtering returns that texel unchanged. |
> | `Add` adds no pass and returns null when `CalculateLevelSizes` returns no level. | The legacy renderer returns no texture for a source too small for any level, and a graph pass with nothing to read would only waste a render pass. |
>
> ### Pyramid math
>
> `BloomPyramid` is a static class of pure functions.
>
> - `CalculateLevelSizes(width, height)` returns the `Extent2D` of each level, largest first. Level i is the source size shifted right by i + 1 on both axes. It returns at most 6 levels and stops before the first level whose width or height is below 4, so a source narrower or shorter than 8 gives none.
> - `CalculateUpsampleWeight(levelCount, destinationLevel)` returns accumulated / (accumulated + 1) with accumulated = levelCount - destinationLevel - 1, the number of levels already folded into the smaller level. The first upsample therefore weighs 0.5, and the chain gives each of the levels a weight of 1 / levelCount in level 0.
>
> ### Passes/BloomDown.hlsl and Passes/BloomUp.hlsl
>
> Both run on `fullscreen_vs`, read only their pass constants, and sample through `SamplerLinearClamp` with `SampleLevel` at mip 0, the legacy linear filtering with clamped edges. They take `BloomDownConstants` and `BloomUpConstants` from Shared structs.
>
> `BloomDown.hlsl`'s `PSMain` takes 13 samples of the texture at `SourceIndex` around the pixel's uv, at offsets of 0, 1, and 2 texels of `SourceTexelSize`. With `FirstPass` nonzero it averages the five overlapping 2 by 2 boxes, weighting each by 1 / (1 + its Rec. 709 luma), and passes the result through `Prefilter`. `Prefilter` is the legacy soft knee with a knee of half of `Threshold`, at least 1e-4, and caps each channel at `MaxLuminance`. Otherwise it returns the weighted sum 0.125 for the center, 0.03125 for each outer corner, 0.0625 for each outer edge, and 0.125 for each inner corner. It clamps the color at 0 and writes 1 to alpha.
>
> `BloomUp.hlsl`'s `PSMain` samples the texture at `SourceIndex` with the 3x3 tent of weights 4, 2, and 1 over 16 at offsets of one texel of `SourceTexelSize`, samples the texture at `BaseIndex` at the pixel's uv, and returns `lerp(downsampled, tent, Weight)` with alpha 1.
>
> | Deviation from the GLSL | Reason |
> |---|---|
> | The sample offsets are unchanged under the top-left uv. | The 13-tap weights, the five Karis boxes, and the tent are symmetric about the horizontal axis, so flipping the vertical offsets gives the same result. |
> | The upsample lerps in the shader and writes a new texture instead of blending into the downsampled level with `GL_CONSTANT_ALPHA`. | The top Decisions table's Bloom upsample row gives the reason. The lerp computes the same value as the legacy blend. |
> | `texture` becomes `SampleLevel` at mip 0. | Every level texture has one mip, as the legacy textures do. |
>
> ### Graph passes
>
> `BloomDraw(Source, Width, Height, Threshold, MaxLuminance)` holds the scene color the pyramid reads, its size in pixels, and the prefilter's threshold and ceiling, which are `PostProcessSettings.BloomThreshold` and `BloomMaxLuminance`.
>
> `BloomGraphPass.Add(scene, draw)` returns the `TextureRef` of the bloom at level 0, or null when `CalculateLevelSizes(Width, Height)` returns no level. Every pass draws one full-screen triangle with `fullscreen_vs`, `CullMode.None`, `BlendMode.Opaque`, and no depth into an `Rgba16Float` texture with `RenderTarget` and `ShaderResource` usage, created by the pass under the pass's own name and written with `DontCare`.
>
> | Pass | Uses | Pipeline | Constants |
> |---|---|---|---|
> | Bloom down 0 to n - 1 | `ReadTexture` on the source for level 0 and on "Bloom down i - 1" otherwise, and `WriteColor` on "Bloom down i" at level i's size. | `bloom_down_ps` | `BloomDownConstants` with the source's view, `FirstPass` 1 only for level 0, the draw's threshold and ceiling, and the reciprocal of the source's size. |
> | Bloom up n - 2 to 0 | `ReadTexture` on "Bloom down n - 1" for the first upsample and on "Bloom up i + 1" otherwise, `ReadTexture` on "Bloom down i", and `WriteColor` on "Bloom up i" at level i's size. | `bloom_up_ps` | `BloomUpConstants` with the reciprocal of level i + 1's size, both views, and `CalculateUpsampleWeight(n, i)`. |
>
> The result is "Bloom up 0", or "Bloom down 0" when there is one level.
>
> ### Bloom tests
>
> `BloomPyramidTests` in `tests/SharpCraft.Engine.Rendering.Tests/Frame` need no GPU. `CalculateLevelSizes` returns six halved levels for a Faker source of at least 256 on both axes, stops before the first level below 4 when either the width or the height runs out first at a Faker level count, and returns no level for a Faker width below 8. `CalculateUpsampleWeight` returns 0.5 for the first upsample, and folding its weights over a Faker level count of 2 to 6 gives every level a contribution of 1 / levelCount within 1e-6.
>
> `BloomPyramidTests` in `RhiGpu` run on both backends. Each graph imports a 64 by 64 `Rgba16Float` source filled through `GpuProbe.WriteTexture` in `CopyDest`, adds `BloomGraphPass` with a threshold of 1, and copies the 32 by 32 result through `copy_ps` into an imported target for readback.
>
> | Case | Proves | Tolerance |
> |---|---|---|
> | A source at 100, 5000, and `Photometry.HalfPrecisionSceneCeiling` with a ceiling of 4 | No color channel of any texel is above 4. | 1e-3 |
> | A source at 2 below a ceiling of 4 | The brightest red channel is above 0. | none |
> | A uniform Faker source in [2, 3) above the threshold with a Faker ceiling above 4 | Every texel is within 1e-3 of the center texel per channel, and the center's red is the half-precision source minus the threshold, so the upsample weights sum to one. | 1e-3 per channel, 0.1% for the excess |
> | A 4 by 4 source | `Add` returns null and the graph has no pass. | none |

## Shader toolchain, Source layout

Add this row to the manifest table, after the `copy_ps` row.

> \| `bloom_down_ps`, `bloom_up_ps` \| `Passes/BloomDown.hlsl`, `Passes/BloomUp.hlsl` \| `PSMain` \| Pixel \|

Replace this sentence:

> `sky_ps`, `output_ps`, and `copy_ps` run on `fullscreen_vs`.

with:

> `sky_ps`, `output_ps`, `copy_ps`, `bloom_down_ps`, and `bloom_up_ps` run on `fullscreen_vs`.

Replace this sentence:

> `output_ps`, `copy_ps`, `imgui_*`, and the IBL compute shaders read only their pass constants.

with:

> `output_ps`, `copy_ps`, `bloom_down_ps`, `bloom_up_ps`, `imgui_*`, and the IBL compute shaders read only their pass constants.

## Shader toolchain, Shared structs

Add these two structs.

> `BloomDownConstants`, 24 bytes, pass constants of `bloom_down_ps`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `SourceIndex` | `uint` |
> | 4 | `FirstPass` | `uint` |
> | 8 | `Threshold` | `float` |
> | 12 | `MaxLuminance` | `float` |
> | 16 | `SourceTexelSize` | `float2` |
>
> `BloomUpConstants`, 20 bytes, pass constants of `bloom_up_ps`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `SourceTexelSize` | `float2` |
> | 8 | `SourceIndex` | `uint` |
> | 12 | `BaseIndex` | `uint` |
> | 16 | `Weight` | `float` |

## GPU testing, Renderer GPU tests

Add this row to the table of feature GPU test classes, after the `WaterPassTests` row.

> \| `BloomPyramidTests` \| Bloom tests \|

In the paragraph that lists the GPU-free tests, replace

> `WaterGraphPassTests`, `ShadowCascadesTests`,

with

> `WaterGraphPassTests`, `BloomPyramidTests` in `Frame`, `ShadowCascadesTests`,
