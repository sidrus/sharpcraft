# P2 frame shaders

The P2 passes live in `src/SharpCraft.Engine.Rendering/Assets/Shaders/` and port the legacy GLSL in `src/SharpCraft.Client/Assets/Shaders/` one to one, apart from the deviations listed below.

## Manifest

| Name | Source | Entry | Stage |
|---|---|---|---|
| `fullscreen_vs` | `Passes/Fullscreen.hlsl` | `VSMain` | Vertex |
| `sky_ps` | `Passes/Sky.hlsl` | `PSMain` | Pixel |
| `sun_vs` | `Passes/Sun.hlsl` | `VSMain` | Vertex |
| `sun_ps` | `Passes/Sun.hlsl` | `PSMain` | Pixel |
| `terrain_vs` | `Passes/Terrain.hlsl` | `VSMain` | Vertex |
| `terrain_ps` | `Passes/Terrain.hlsl` | `PSMain` | Pixel |
| `output_ps` | `Passes/Output.hlsl` | `PSMain` | Pixel |
| `imgui_vs`, `imgui_ps` | `Passes/ImGui.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |

`sky_ps` and `output_ps` run on `fullscreen_vs`. Every pass that reads the frame declares `CONSTANT_BUFFER(FrameConstants, g_Frame)` at `b1` and its own `PASS_CONSTANTS` at `b0`. `output_ps` reads no frame constants.

## Shared structs

Each `Shared/X.hlsli` declares one struct `X`, and `SharpCraft.Engine.Rendering.Gpu.X` mirrors it with `[StructLayout(LayoutKind.Sequential, Pack = 4)]`. No member straddles a 16-byte boundary, so Direct3D constant-buffer packing and C# `Pack = 4` give the same offsets with no padding.

`FrameConstants`, 256 bytes, the constant buffer at `b1`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ViewProjection` | `float4x4` |
| 64 | `InverseViewProjection` | `float4x4` |
| 128 | `View` | `float4x4` |
| 192 | `CameraPosition` | `float3` |
| 204 | `Time` | `float` |
| 208 | `SunDirection` | `float3` |
| 220 | `SunIlluminance` | `float` |
| 224 | `SunColor` | `float3` |
| 236 | `PreExposure` | `float` |
| 240 | `ScreenSize` | `float2` |
| 248 | `InverseScreenSize` | `float2` |

`SunDirection` is the direction sunlight travels, as `DirectionalLightData.Direction`. `SunIlluminance` is pre-exposed lux, so the terrain's sun radiance is `SunColor * SunIlluminance`, matching the legacy `dirLight.color`.

`SkyConstants`, 44 bytes, pass constants of `sky_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `MoonDirection` | `float3` |
| 12 | `MoonLuminance` | `float` |
| 16 | `MoonColor` | `float3` |
| 28 | `NightSkyLuminance` | `float` |
| 32 | `SunIlluminance` | `float` |
| 36 | `MieG` | `float` |
| 40 | `Samples` | `uint` |

`MoonDirection` is the direction moonlight travels. `SunIlluminance` is the extraterrestrial illuminance in lux times the pre-exposure, or 0 without a sun. The sky takes the sun's direction and color from `FrameConstants`.

`SunConstants`, 40 bytes, pass constants of `sun_vs` and `sun_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ToSun` | `float3` |
| 12 | `Luminance` | `float` |
| 16 | `Color` | `float3` |
| 28 | `Elevation` | `float` |
| 32 | `ElevationFade` | `float` |
| 36 | `Size` | `float` |

`Elevation` is the sine of the elevation. `Size` is the billboard's half extent at distance 100, which the legacy renderer sets to `100 * tan(SunAngularRadiusRadians)`.

`TerrainConstants`, 56 bytes, pass constants of `terrain_vs` and `terrain_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ChunkOrigin` | `float3` |
| 12 | `VertexBufferIndex` | `uint` |
| 16 | `AlbedoIndex` | `uint` |
| 20 | `NormalIndex` | `uint` |
| 24 | `AmbientOcclusionIndex` | `uint` |
| 28 | `MetallicIndex` | `uint` |
| 32 | `RoughnessIndex` | `uint` |
| 36 | `MaterialFlags` | `uint` |
| 40 | `NormalStrength` | `float` |
| 44 | `AmbientOcclusionStrength` | `float` |
| 48 | `MetallicStrength` | `float` |
| 52 | `RoughnessStrength` | `float` |

`MaterialFlags` enables the normal map with bit 0, the ambient occlusion map with bit 1, the metallic map with bit 2, and the roughness map with bit 3.

`OutputConstants`, 24 bytes, pass constants of `output_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SceneTextureIndex` | `uint` |
| 4 | `Exposure` | `float` |
| 8 | `Underwater` | `uint` |
| 12 | `Time` | `float` |
| 16 | `InverseScreenSize` | `float2` |

## Common headers

| Header | Contents |
|---|---|
| `Common/Math.hlsli` | `PI`, `TWO_PI`, `INV_PI`. |
| `Common/Screen.hlsli` | `ScreenUvToNdc` and `NdcToScreenUv` for top-left UVs, so uv (0, 0) is NDC (-1, 1). |
| `Common/Fullscreen.hlsli` | `FullscreenVaryings`, the `fullscreen_vs` output: `SV_Position`, top-left `Uv` at `TEXCOORD0`, and `Ndc` at `TEXCOORD1`. Pixel shaders on `fullscreen_vs` take this struct, so both backends link the same interface. |
| `Common/Atmosphere.hlsli` | The atmosphere constants, density and phase functions, `RaySphereIntersect`, `ComputeTransmittance`, `TransmittanceToSun`, `ComputeSkyColor`, `SkyRadiance(viewDir, sunDirection, sunIlluminance, mieG, samples)`, and `NightSkyRadiance(viewDir, nightSkyLuminance)`. |
| `Common/Brdf.hlsli` | `DistributionGgx`, `VisibilitySmithGgxCorrelated`, `FresnelSchlick`. |
| `Common/Lighting.hlsli` | `CalcPbrLighting` and `SpecularAntiAliasing`. |

HLSL functions use PascalCase, as `Passes/ImGui.hlsl` does, so the GLSL names are renamed (`skyRadiance` is `SkyRadiance`, `getTransmittanceToSun` is `TransmittanceToSun`, `V_SmithGGXCorrelated` is `VisibilitySmithGgxCorrelated`).

## Passes

- `fullscreen_vs` emits one triangle from `SV_VertexID` with uv (0, 0), (2, 0), and (0, 2), at clip depth 0, the reversed-Z far plane.
- `sky_ps` reconstructs the view ray as `mul(float4(Ndc, 0.5, 1), InverseViewProjection)` minus `CameraPosition`, then adds the scattered sky radiance, the night sky, the stars scaled by `NightSkyLuminance`, and the moon.
- `sun_vs` builds the six billboard corners (-1, 1), (-1, -1), (1, -1), (-1, 1), (1, -1), (1, 1) from `SV_VertexID`, places the billboard at `ToSun * 100` around `CameraPosition`, and writes clip depth 0. `sun_ps` clips at the horizon, discards outside the disk, softens the edge, tints toward orange near the horizon, and outputs alpha for `AlphaBlend`. The billboard has no consistent winding, so its pipeline uses `CullMode.None`.
- `terrain_vs` pulls the 32-byte vertex from the `ByteAddressBuffer` at `VertexBufferIndex`, at `SV_VertexID * 32`, with position at byte 0, uv at 12, and normal at 20. The world position is the vertex position plus `ChunkOrigin`. The tangent and bitangent are built per face as `terrain.vert` does and passed as two interpolants.
- `terrain_ps` samples the albedo and every enabled material map through `SamplerPointClamp`, discards alpha below 0.1, lights with the unshadowed sun through `CalcPbrLighting`, and adds the legacy non-IBL ambient fallback. The atlas albedo texture uses an sRGB format, so sampling decodes it and the shader applies no conversion.
- `output_ps` samples the scene with `SamplerPointClamp` through `SampleLevel`, multiplies by `Exposure`, applies the underwater tint and wobble when `Underwater` is nonzero, sanitizes, tone maps with ACES Hill, applies the piecewise sRGB OETF, and adds the TPDF dither at `SV_Position.xy`.

## Deviations from the legacy GLSL

| Deviation | Reason |
|---|---|
| The star twinkle is `0.9 + 0.1 * sin(starNoise1 * 1000)` without the `FogNear * 0.001` term. | `FogNear` served as a pseudo-time that never changed during play, and P2 has no fog constants. The twinkle stays static, and its phase differs from the legacy one by that constant. |
| `skybox.frag`'s `computeSunDisk` is not ported. | The legacy sky never calls it, because the sun pass draws the disk. |
| The unused sky uniforms `atmosphereRayleighScale`, `atmosphereMieScale`, and `atmosphereOzoneScale` have no constants. | `skybox.frag` declares them but never reads them. |
| `ComputeSkyColor` has no transmittance output. | `skyRadiance`, its only caller, discards it. |
| `computeOpticalDepth`, `phaseCornetteShank`, `getMultipleScattering`, `getTwilightPhase`, `getTwilightFactor`, `computeAerialPerspective`, `H_OZONE`, and `DEFAULT_MIE_G` are not ported. | No legacy pass or probe uses them. |
| `GeometrySchlickGGX`, `GeometrySmith`, `fresnelSchlickRoughness`, `computeSpecularAO`, and `EvaluateIBL` are not ported. | They serve water and IBL, which arrive in P3. |
| `SpecularAntiAliasing` lives in `Lighting.hlsli` rather than with the BRDF terms. | It belongs with the lighting entry points the terrain calls. |
| Terrain has no cascaded or contact shadows, no clustered point lights, no IBL, and no GTAO. | P2 lights terrain with the unshadowed sun only. Those features arrive in P3. |
| The terrain's world position is the vertex position plus `ChunkOrigin` and the normal is used as stored. | The legacy model matrix is a pure translation, so this is the same transform. |
| `terrain_ps` reads the tangent basis as two interpolants and combines them with the normal instead of a `mat3` interpolant. | The result is identical, and two `float3` interpolants keep the signature simple on both backends. |
| `output_ps` has no FXAA, bloom, local exposure, auto-exposure, vignette, chromatic aberration, or AgX and Reinhard tone maps. | P2 ports the manual physical-camera exposure and the ACES Hill path only. |
| The scene is sampled with `SamplerPointClamp`. | P2 specifies point sampling of the scene target. |
| The NaN test uses `isnan` rather than `color == color`. | DXC may fold a self-comparison under its default floating-point rules, while `isnan` compiles to a dedicated instruction on both targets. |
| The underwater wobble converts the top-left uv to the legacy bottom-up uv, applies the legacy offsets, and converts back. | The wobble then displaces the same screen positions as the legacy renderer. |
| The dither hashes `SV_Position.xy` with a top-left origin. | The noise pattern is mirrored vertically against the legacy one and has the same statistics. |
