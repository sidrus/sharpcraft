# Fragment: volumetrics

Changes to merge into `docs/rendering/rendering-architecture.md`.

## New section

Add this section after the Ambient occlusion section, which follows Water.

## Volumetrics

`VolumetricGraphPass` in `SharpCraft.Engine.Rendering.Frame` adds height fog with shadowed sun shafts to the scene color. A half-resolution ray march through a height-fog slab samples the sun's cascaded shadow map at each step and writes in-scatter in rgb and transmittance in alpha, and a full-screen composite upsamples it with a depth-aware 2x2 filter and blends it into the HDR scene as scene times transmittance plus in-scatter. It ports the legacy `VolumetricPass`, `VolumetricRenderer`, `volumetric_march.frag`, and `volumetric_composite.frag`.

| Decision | Reason |
|---|---|
| The scatter texture is a transient `Rgba16Float` of `max(1, width / 2)` by `max(1, height / 2)` of the camera's screen size, created by the march pass every frame. | It is the legacy half-resolution target, and the graph's transient pool returns the same texture in consecutive frames, so no persistent texture is needed. |
| The composite blends with `BlendMode.Transmittance` and `LoadOp.Load` on the scene color. | It is the legacy `glBlendFunc(GL_ONE, GL_SRC_ALPHA)`, which gives scene times transmittance plus in-scatter. The same factors apply to alpha, so the scene color's alpha is multiplied by the transmittance and the in-scatter alpha is added, which no later pass reads. |
| `MaxDistance` is `ShadowMapSettings.ShadowDistance`. | The legacy `VolumetricPass` passes its shadow distance, and the march length matches the range the cascades cover. |
| `FrameJitter` is `(FrameIndex % 8) / 8`, with the frame index supplied by the caller in `VolumetricDraw`. | The legacy renderer counts its own frames modulo 8. A caller-supplied index keeps the static pass free of state. |
| `Steps` is `max(1, Samples)`, clamped in `VolumetricGraphPass`. | The legacy shader clamps the signed `steps` uniform in the shader, and the unsigned constant cannot carry a value below 1. |
| `Near` is `Camera.Projection.M43`. | The reversed-Z infinite projection stores the near distance there, and depth is `near / viewDepth`, so the composite linearizes depth as `near / depth`. The legacy `VolumetricPass` passes the same element. |
| The composite does not bind the frame constants. | It reads only its pass constants, the scatter texture, and the depth. |

### Types

| Type | Contents |
|---|---|
| `VolumetricDraw(Targets, ShadowMap, Density, Extinction, Intensity, Samples, FrameIndex)` | The scene targets, the graph reference of the cascade texture array or null without sun shadows, the fog density at the fog floor, the extra haze extinction, the in-scatter scale and extinction fade, the march step count, and the frame number that animates the dither. The scene depth needs `ShaderResource` usage. |
| `VolumetricMarchConstants(DepthIndex, Steps, FrameJitter, Density, Extinction, Intensity, MieG, MaxDistance, FogColor)` | The march's pass constants, 44 bytes, in Shared structs. |
| `VolumetricCompositeConstants(ScatterIndex, DepthIndex, Near)` | The composite's pass constants, 12 bytes, in Shared structs. |

`VolumetricGraphPass.Add(scene, draw)` adds two passes.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Volumetric march | Creates "Volumetric scatter" with `RenderTarget` and `ShaderResource` usage, `ReadTexture` on the scene depth and on `ShadowMap` when it is set, and `WriteColor` on the scatter texture with `DontCare`. | `fullscreen_vs`, `volumetric_march_ps`, `Rgba16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with the frame constants at `b1` and `VolumetricMarchConstants`. `Density`, `Extinction`, and `Intensity` come from the draw, `MieG` from `Atmosphere.MieG`, and `FogColor` from `Fog.FogColor`. |
| Volumetric composite | `ReadTexture` on the scatter texture and the scene depth, and `WriteColor` on the scene color with `Load`. | `fullscreen_vs`, `volumetric_composite_ps`, `Rgba16Float`, `CullMode.None`, `Transmittance`, no depth | One full-screen triangle with `VolumetricCompositeConstants`. |

### Passes/VolumetricMarch.hlsl and Passes/VolumetricComposite.hlsl

`VolumetricMarch.hlsl`'s `PSMain` ports `volumetric_march.frag` with PascalCase names (`phaseHG` is `PhaseHenyeyGreenstein`, `sunVisibility` is `SunVisibility`).

- The view ray runs from `CameraPosition` through the point `InverseViewProjection` gives at the pixel's NDC and depth 0.5.
- The march ends at the opaque surface reconstructed from the scene depth through `InverseViewProjection`, capped at `MaxDistance`, or at `MaxDistance` for a sky texel with depth 0.
- The start is dithered by `frac(dot(SV_Position.xy, (0.7548776662, 0.5698402909)) + FrameJitter)` of a step.
- The height-fog profile keeps the legacy constants, a base of 63, a falloff of 0.04 per meter above the base, a fade to 0 over the 8 meters below the base, and an ambient scatter of 0.12 of `FogColor`. The extinction coefficient is `density * (1 + Extinction / max(Density, 1e-5))`.
- The sun radiance is `SunColor * SunIlluminance` toward `-SunDirection`, weighted by the Henyey-Greenstein phase with `MieG`.
- The output is the in-scatter times `Intensity` in rgb and `1 - saturate(Intensity) * (1 - transmittance)` in alpha, so `Intensity` fades the whole effect.

`SunVisibility` follows the RHI shadow conventions. It returns 1 when `CascadeCount` is 0. Otherwise `SelectShadowCascade` picks the cascade by view depth, the world position goes through that cascade's `ShadowMatrixN`, and a light-space uv outside [0, 1] or a depth below 0 is outside the cascade and returns 1. Inside, the visibility is one `SampleCmpLevelZero` tap of the map at `ShadowMapIndex` through `SamplerShadowCompare` at the reference depth plus 0.0008, which moves it toward the light, so a tap is lit where the reference is strictly greater than the stored depth.

`VolumetricComposite.hlsl`'s `PSMain` ports the bilateral upsample. It linearizes the depth at `SV_Position` as `Near / depth`, or 1e8 for the sky, and blends the 2x2 scatter texels around the pixel by their bilinear weights times `exp(-|d - d_s| / (0.1 d + 1))`, plus 1e-5, where `d_s` is the linearized depth at each scatter texel's center.

| Deviation from the GLSL | Reason |
|---|---|
| The cascade is chosen by view depth through `SelectShadowCascade` instead of the camera distance. | `ShadowCascades.Compute` fits each cascade to a slice bounded by view depths, as Shadows records. |
| The light-space position uses reversed depth, the uv comes from `NdcToScreenUv`, and the reference moves 0.0008 toward the light, so it is the depth plus 0.0008. A depth below 0 is outside the cascade. | The RHI cascades map the light's near plane to 1 and the far end to 0, and the shadow compare passes where the reference is greater. The legacy test against a conventional depth above 1 becomes a test against a reversed depth below 0. |
| A frame with `CascadeCount` 0 has a visibility of 1 everywhere. | A frame without sun shadows has no map to sample, and its sun illuminance is 0 or below, so the sun term adds nothing. |
| `CascadeShadowMatrix(layer)` is a copy of the helper of the same name in `Passes/Terrain.hlsl`. | Volumetrics owns neither `Passes/Terrain.hlsl` nor `Common/Shadows.hlsli`, so a later change moves the helper into `Common/Shadows.hlsli` for both passes. |
| The march and the composite `Load` the full-resolution depth at `min(uv * fullSize, fullSize - 1)` instead of sampling it. | The legacy depth texture uses nearest filtering, so the same texel is read. |
| The composite `Load`s the scatter texels with their indices clamped to the texture instead of sampling at their centers. | A linear sample at a texel center returns that texel, and the legacy clamp-to-edge sampler clamps the same way at the border. |
| The dither hashes `SV_Position` with a top-left origin instead of `gl_FragCoord` with a bottom-left origin. | The hash is a per-pixel offset with no direction, so the dither pattern is mirrored vertically and statistically unchanged. |
| The ray uses the full-screen triangle's interpolated NDC instead of `TexCoords * 2 - 1`. | Both are the pixel center's NDC with Y up, and `InverseViewProjection` expects that convention on both backends. |

### Volumetric tests

`VolumetricTests` in `RhiGpu` run on both backends. Each graph imports a 64 by 64 `Rgba16Float` scene color, and a "Scene" pass of the test clears it to a Faker color and creates and clears a `D32Float` depth with `ShaderResource` usage to 0, so every ray marches `MaxDistance`. The frame constants come from `FrameConstantsUpload` with a Faker sun at 10 to 30 degrees elevation, 0.2 to 0.5 lux, and a near-white color, and a Faker fog color from 0.02 to 0.1. The camera sits at a Faker height between 60 and 66 with a 70 degree reversed-Z infinite projection and looks toward the horizon at the sun's azimuth. The fog draws a Faker density from 0.04 to 0.08, extinction from 0.005 to 0.02, intensity from 0.5 to 0.9, 64 to 128 steps, and frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Density 0 | Every scene color texel keeps its clear color in rgb. | 1e-3 |
| Faker density over two Faker clear colors `s1` in [0, 0.4] and `s2` in [0.6, 1] | Each texel changes by `T * (s1 - s2)`, with `T` the least-squares fit over the three channels and in (0, 1), which proves the scene times transmittance plus in-scatter blend. | 3e-3 for the channels and the bounds of `T` |
| Black scene | The mean in-scatter with a fully blocking shadow map is less than half the mean without shadows. The map is a `ShadowMap` whose four layers four passes of the test clear to depth 1, with the cascades of `ShadowCascades.ComputeReversedDepth` written into the frame constants through `ShadowLighting`. Without shadows the frame constants carry `CascadeCount` 0. | 0.5 times |

The density and step ranges keep fog on every ray. A ray that leaves the camera downward exits the slab within about 10 meters, and with fewer steps its dithered first step can already lie below the fog floor, which leaves a transmittance of exactly 1. At 64 steps or more a step is at most 4.7 meters, so at least one sample lies inside the slab. The measured shadowed ratio is 0.02 to 0.06 on hardware devices and on WARP and lavapipe, because inside the cascades only the ambient scatter remains.

## GPU testing

Add this row to the table of feature test classes under Renderer GPU tests.

| Test classes | Section |
|---|---|
| `VolumetricTests` | Volumetrics |
