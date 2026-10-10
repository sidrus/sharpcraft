# Fragment: scene wiring

Changes to merge into `docs/rendering/rendering-architecture.md`. This fragment adds the P4 passes to `SceneRenderer`, so where it and another P4 fragment both change the same text, this fragment's text wins.

## Decisions table

Remove the "P2 exposure" row.

In the "P2 atlas filtering" row, replace the reason

> It matches the legacy atlas filtering, for the same reason as P2 exposure.

with

> It matches the legacy atlas filtering, so differences in a side-by-side comparison with the legacy renderer come from the port alone.

Append these rows.

| Topic | Decision | Reason |
|---|---|---|
| Contact shadows | Contact shadows stay unported until P8. | P8 ports the screen-space passes together, and the P4 port list does not include them. |
| TAA jitter scope | With TAA on, the frame constants carry the jittered view-projection, so every pass that rasterizes or reconstructs screen positions uses it. Shadow cascades, light clusters, and chunk visibility use the unjittered camera. | The sky, terrain, depth prepass, GTAO, water, volumetrics, and the resolve must agree on where each texel lies. Cascade fitting, cluster bounds, and frustum culling are not drawn to the screen, so the jitter would only move them without antialiasing anything. |
| Frame counter | `SceneRenderer` keeps one frame counter, masked to stay non-negative when it wraps, and passes it to the TAA jitter, GTAO, and volumetrics. | One counter keeps the three per-frame sequences in step, and the passes stay free of state. |

## Scene renderer

Replace the whole Scene renderer section, from its heading up to the Visibility heading, with this text.

> ## Scene renderer
>
> `SceneRenderer(device, pipelines, chunks, clusters, environment, shadowMap, history, exposure)` in `SharpCraft.Engine.Rendering.Frame` adds the scene to a frame's graph through `AddPasses(graph, frame, output, outputFormat)`, called between `BeginFrame` and `EndFrame`. `clusters` is the `LightClusters` that culls the frame's point lights, `environment` is the `EnvironmentLighting` that bakes the IBL maps, `shadowMap` is the `ShadowMap` the sun's cascades render into, `history` is the `TemporalHistory` the TAA resolve reads and writes, and `exposure` is the `HistogramExposure` that meters the scene. The caller creates and disposes all five. The caller imports the output, which is the swapchain image in the game and an offscreen texture in tests, at the camera's screen size. `AddPasses` returns the `SceneTargets`, so a caller can add passes that read the scene color or depth after the scene, as the GPU tests do to read back the scene radiance. The returned color is the scene before the TAA resolve.
>
> | Decision | Reason |
> |---|---|
> | The IBL bake is a side-effect pass of its own at the start of the graph, with no resource uses, and calls `EnvironmentLighting.Record` from its execute lambda. | The bake records its own barriers and owns its textures, as Image-based lighting describes, so the graph only has to order it before the shading passes. Declaration order does that, and `MarkSideEffects` keeps the pass from being culled. |
> | The frame constants always carry the IBL maps, and `FrameConstantsUpload` sets the IBL flag whenever `Effects.UseIbl` is set. | `AddPasses` runs before any lambda, so no bake has been recorded when the first frame is declared. The bake pass is added every frame and runs before the terrain in the same command list, and `IblBakeSchedule.FindBakeDirection` returns a direction on its first call, so `Record` bakes on the first frame and the maps are valid in every frame that reads them. `IblBakeScheduleTests` cover the first-call bake. |
> | The terrain and water passes read the shadow map through an optional graph reference, null in a frame without sun shadows. | Both shaders take every shadow input from the frame constants, and `CascadeCount` 0 leaves the sun unshadowed, so a frame without shadows needs no other change. |
> | The depth prepass writes its view constants through `ShadowMap.WriteViewConstants` with the jittered view-projection. | The prepass draws with the caster pipeline's `ShadowViewConstants`, and the shadow map already holds the device that allocates them. The jittered matrix puts the prepass depth on the same texels as the terrain that reads the occlusion. |
> | Each optional pass is added under the legacy renderer's condition, and a pass that is not added leaves its reader's optional input null. | The terrain, output, and resolve read their optional inputs through null graph references and flag bits, as the shadow map already is, so a disabled effect costs no pass and no barrier. |
>
> | Type | Contents |
> |---|---|
> | `SceneFrame(Context, Materials, LoadedChunks, StaticMeshes, DeltaSeconds, PostProcessing)` | One frame's `RenderContext`, the atlas views, the world's loaded chunks, the `GpuStaticMesh` list drawn in the terrain pass, the seconds since the previous frame, which pace the exposure adaptation, and the `PostProcessSettings` the volumetrics and bloom draw with. |
> | `ScenePass(Graph, Pipelines, FrameConstants, Context)` | What every scene pass reads, which is the graph, the `PipelineLibrary`, the frame constants allocation, and the render context. |
> | `SceneTargets(Color, Depth)` | The `Rgba16Float` scene color and the `D32Float` depth. |
> | `TerrainDraw(Targets, Materials, Meshes, Uploads, Clusters, ShadowMap, StaticMeshes, AmbientOcclusion)` | The terrain pass's targets, atlas views, resident chunk meshes, this frame's uploaded buffers, the `ClusterLightViews` it reads, the graph reference of the cascade texture array or null, the static meshes, and the graph reference of the GTAO occlusion or null. |
> | `ShadowDraw(Map, Cascades, Meshes, Uploads)` | The shadow passes' inputs, described in Shadow graph pass. |
> | `DepthPrepassDraw(Meshes, Uploads, ViewConstants)` | The depth prepass's inputs, described in Ambient occlusion. |
> | `GtaoDraw(Depth, FrameIndex)` | The GTAO pass's inputs, described in Ambient occlusion. |
> | `WaterDraw(Targets, Meshes, Uploads, Clusters, ShadowMap)` | The water pass's inputs, described in the Water section's Graph passes. |
> | `VolumetricDraw(Targets, ShadowMap, Density, Extinction, Intensity, Samples, FrameIndex)` | The volumetric passes' inputs, described in Volumetrics. |
> | `TaaDraw(SceneColor, SceneDepth, History, ViewProjection)` | The resolve's inputs, described in TAA graph pass. |
> | `ExposureFrame(SceneColor, Width, Height, MinEv100, MaxEv100, InversePreExposure, TimeCoefficient)` | The metering passes' inputs, described in Auto-exposure. |
> | `BloomDraw(Source, Width, Height, Threshold, MaxLuminance)` | The bloom pyramid's inputs, described in Bloom. |
> | `OutputDraw(SceneColor, Target, TargetFormat, Exposure, Bloom, BloomStrength, LocalExposure)` | The resolved scene color the output pass reads, the display target it writes and its format, the `ExposureViews` of the adapted gain, the bloom result or null, the lerp weight toward the bloom, and the `LocalExposureLevels` or null. |
> | `ChunkUploadBuffers(Vertices, Indices)` | The graph references of one uploaded chunk mesh's buffers. |
> | `FrameLighting(Shadows, Ibl, Clusters)` | The frame-wide lighting resources `FrameConstantsUpload` writes into the frame constants, described in Frame and pass constants. |
>
> `AddPasses` takes the frame counter's value for this frame and advances it. With `Effects.UseTaa` it jitters the camera's projection through `TemporalJitter.Apply` with `TemporalJitter.CalculateOffset(frameIndex, width, height)`, and the drawn view-projection is the camera's `View` times that projection. Without TAA the drawn view-projection is the unjittered one.
>
> `AddPasses` first adds the IBL bake pass with `IblBakeInputs.FromContext(context)`. It then calls `GpuChunkMeshStore.Update(LoadedChunks)` and `PrepareUploads()` and adds the chunk upload pass. It adds the light clusters pass through `LightClusters.AddPass` with the camera's `View` and unjittered `Projection` and `Lighting.PointLights`, or an empty list when that is null. `LightClusterFrame` takes no screen size, because the cluster bounds do not depend on it. `SunShadowCascades.Compute(context)` returns the cascades from `ShadowCascades.ComputeReversedDepth` with the camera and the sun's direction, or null when the context has no sun or the sun's illuminance is at most 0. `AddPasses` creates the frame constants through `FrameConstantsUpload.Create` with `FrameLighting(shadows, ibl, clusterViews)` and the drawn view-projection, where `shadows` is `ShadowLighting(cascades, shadowMap.View)` or null, and `ibl` is the `IblMaps` of the environment's `Irradiance`, `Prefilter`, `Dfg`, and `PrefilterMipCount`, and writes them through `FrameConstantsUpload.Write`. With cascades it adds the shadow passes through `ShadowGraphPass.Add` over a snapshot of `GpuChunkMeshStore.Meshes` taken after `PrepareUploads`, the same snapshot the terrain and depth prepass draw.
>
> With `Effects.UseSsao` it adds the depth prepass with the view constants from `ShadowMap.WriteViewConstants` of the drawn view-projection, and the GTAO pass over the prepass depth with the frame index. It then adds the sky, the terrain with the frame's static meshes and the occlusion or null, the sun, and the water through `WaterGraphPass.Add` with `GpuChunkMeshStore.WaterMeshes`. When `PostProcessing.VolumetricEnabled` is set and `VolumetricIntensity` is above 0, it adds the volumetrics with the settings' density, extinction, intensity, and samples and the frame index. With `Effects.UseTaa` it adds the TAA resolve over the scene color and depth with the history and the drawn view-projection, and the resolved texture replaces the scene color for every later pass.
>
> It adds the auto-exposure passes through `HistogramExposure.AddPasses` with the resolved color, the camera's screen size, `Exposure.MinEv100` and `MaxEv100`, `1 / Lighting.PreExposure`, and `ExposureAdaptation.CalculateTimeCoefficient(DeltaSeconds, Exposure.AutoExposureSpeed)`. When `Exposure.LocalExposureStrength` is above 0 it adds the local exposure pyramid over the resolved color. With `Effects.UseBloom` and `PostProcessing.BloomIntensity` above 0 it adds the bloom pyramid over the resolved color with `BloomThreshold` and `BloomMaxLuminance`. Last it adds the output with the exposure views, the bloom or null with `BloomIntensity` as its strength, and the local exposure levels or null. The terrain, water, and volumetric passes take the shadow map reference `ShadowGraphPass.Add` returned, or null. Every drawing pass that reads the frame binds the frame constants with `SetConstantBuffer` after `SetPipeline`. `SunShadowCascadesTests` cover the frame without a sun and the sun without light.
>
> | Pass | Uses | Pipeline | Draw |
> |---|---|---|---|
> | IBL bake | None, with `MarkSideEffects`. | Set by `EnvironmentLighting.Record` | `EnvironmentLighting.Record` with the frame's `IblBakeInputs`, which bakes the DFG table on its first call and the cubes whenever the sun has moved about 1 degree. |
> | Chunk upload | Imports every buffer `PrepareUploads` returned, with no access and no stages as the initial state and a null final state, and declares each `CopyDest`. | none | `ChunkUpload.Record` for each upload. |
> | Light clusters | Imports the cluster count and index buffers and declares `WriteBuffer` on both, as described in LightClusters. | `cluster_cull_cs` | 54 thread groups with `ClusterCullConstants`. |
> | Shadow cascade 0 to 3 | As Shadow graph pass describes, only in a frame with sun shadows. | `shadow_vs`, `shadow_ps`, depth-only | Every resident opaque mesh into the cascade's layer. |
> | Depth prepass and GTAO | As Ambient occlusion describes, only with `Effects.UseSsao`. | `shadow_vs`, `shadow_ps`, depth-only, then `fullscreen_vs`, `gtao_ps` | Every resident opaque mesh into the prepass depth, then the occlusion. |
> | Sky | Creates the scene color (`RenderTarget` and `ShaderResource` usage) and the depth (`DepthStencil` and `ShaderResource` usage, because the water, volumetric, and resolve passes sample it). `WriteColor` with `Clear` to (0, 0, 0, 1) and `WriteDepth` with `Clear` to 0. | `fullscreen_vs`, `sky_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, GreaterEqual, false)` | One full-screen triangle with `SkyConstants`. |
> | Terrain | `ReadBuffer` at `VertexShading` on each uploaded vertex buffer and `ReadIndexBuffer` on each uploaded index buffer, `ReadBuffer` at `PixelShading` on the cluster count and index buffers, `ReadTexture` at `PixelShading` on `ShadowMap` and on `AmbientOcclusion` when each is set, then `WriteColor` and `WriteDepth` with `Load`. | `terrain_vs`, `terrain_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, Greater, true)`, then `static_mesh_vs`, `static_mesh_ps` with the same target, cull, blend, and depth state | Per visible chunk, `TerrainConstants`, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. Then the static mesh pipeline, the frame constants again, and `GpuStaticMesh.Record` for each static mesh. |
> | Sun | `WriteColor` with `Load` and `ReadDepth`. | `sun_vs`, `sun_ps`, `CullMode.None`, `AlphaBlend`, `DepthTest(D32Float, GreaterEqual, false)` | Six billboard vertices with `SunConstants`, or nothing when `SunDiskConstants.Compute` returns null. |
> | Opaque snapshot and Water | As the Water section's Graph passes describes, only when a water mesh is in the frustum. The snapshot needs `Effects.UseSsr`. | `fullscreen_vs`, `copy_ps`, then `water_vs`, `water_ps` | The scene color copy, then every visible water mesh. |
> | Volumetric march and Volumetric composite | As Volumetrics describes, only when the volumetrics are enabled with an intensity above 0. | `fullscreen_vs`, `volumetric_march_ps`, then `fullscreen_vs`, `volumetric_composite_ps` | The half-resolution in-scatter, then its composite into the scene color. |
> | TAA resolve | As TAA graph pass describes, only with `Effects.UseTaa`. | `fullscreen_vs`, `taa_resolve_ps` | The resolved scene into the history's write texture. |
> | Exposure histogram and Exposure average | As Auto-exposure describes. | `exposure_histogram_cs`, then `exposure_average_cs` | The histogram of the resolved color, then the adapted gain. |
> | Log luminance and Log luminance level 1 to n | As Local exposure describes, only with a local exposure strength above 0. | `fullscreen_vs`, `log_luminance_ps`, then `log_luminance_downsample_ps` | The log-luminance pyramid of the resolved color. |
> | Bloom down 0 to n and Bloom up n - 1 to 0 | As Bloom describes, only with `Effects.UseBloom` and a bloom intensity above 0. | `fullscreen_vs`, `bloom_down_ps`, then `bloom_up_ps` | The bloom pyramid of the resolved color. |
> | Output | `ReadTexture` on the resolved color, `ReadBuffer` at `PixelShading` on the exposure buffer, `ReadTexture` on the bloom result and on both local exposure levels when each is set, and `WriteColor` on the output with `DontCare`. | `fullscreen_vs`, `output_ps`, the output format, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `OutputConstants`. |
>
> The terrain's buffer reads tie the upload pass to the terrain pass, so the upload pass survives culling whenever it uploads anything, and the compiler places the `CopyDest` to `ShaderResource` and `IndexBuffer` barriers between them. An edited chunk's new buffers are copied and drawn in the same frame, and the replaced buffers stay alive through the release queue until that frame's fence passes. A frame therefore draws either the whole old mesh or the whole new mesh of a chunk, never a mix of the two. Chunks without an upload this frame are not imported, because their buffers are already in their read state from the frame that uploaded them. The light clusters pass writes imported buffers that the terrain pass reads, so the compiler places the barrier from the cull's writes to the terrain's pixel-shader reads between them. The shadow passes read the same uploaded buffers as the terrain and write the imported shadow map, which the terrain, water, and volumetric passes read, so the compiler moves every layer from `DepthStencilWrite` to `ShaderResource` in one barrier before the terrain. The terrain's read of the occlusion places the barrier from the GTAO write before the terrain. The resolve, metering, local exposure, bloom, and output passes declare their reads of the scene color, the resolved color, the exposure buffer, the bloom, and the local exposure levels, so the compiler places a barrier between each writer and its first reader and none between passes that only read.
>
> The passes run in declaration order.
>
> 1. IBL bake.
> 2. Chunk upload.
> 3. Light clusters.
> 4. Shadow cascades 0 to 3, in a frame with sun shadows.
> 5. Depth prepass and GTAO, with SSAO.
> 6. Sky.
> 7. Terrain, with the static meshes after the chunks.
> 8. Sun.
> 9. Opaque snapshot, with SSR and a visible water mesh.
> 10. Water, with a visible water mesh.
> 11. Volumetric march and Volumetric composite, with the volumetrics enabled and an intensity above 0.
> 12. TAA resolve, with TAA.
> 13. Exposure histogram and Exposure average.
> 14. Log luminance and its levels, with a local exposure strength above 0.
> 15. Bloom down and Bloom up, with bloom and a bloom intensity above 0.
> 16. Output.
> 17. ImGui, added by the caller in the game.
>
> ### Frame and pass constants
>
> `FrameConstantsUpload.Create(context, lighting, viewProjection)` fills the frame constants, and `FrameConstantsUpload.Write(device, constants)` writes them into a 608-byte upload allocation aligned to 256. `ViewProjection` is the given view-projection and `InverseViewProjection` its inverse, which `SceneRenderer` jitters with TAA on. `SunDirection`, `SunColor`, and `SunIlluminance` come from the pre-exposed sun. A context without a sun gets a straight-down direction, a white color, and 0 lux, which matches the legacy sky's fallback.
>
> `FrameLighting(Shadows, Ibl, Clusters)` in `SharpCraft.Engine.Rendering.Frame` carries the frame-wide lighting resources, each null when the frame lacks it. `ShadowLighting(Cascades, Map)` holds a `ShadowCascades.Result` and the cascade array's sampled view. `IblMaps(Irradiance, Prefilter, Dfg, PrefilterMipCount)` holds the three sampled views and the prefiltered cube's mip count. `Clusters` is the `ClusterLightViews` that `LightClusters.AddPass` returns. `Create` fills the lighting members by these rules, and every member a rule does not set stays 0.
>
> - With `Shadows`, the four shadow matrices, `CascadeSplits`, `PenumbraScales`, and `DepthRanges` take the cascades in order, `ShadowMapIndex` is the map's view, `CascadeCount` is the number of cascades, and `ShadowMapTexelSize` is `1 / ShadowMapSettings.MapSize`. A cascade past the result's count is 0 in every member.
> - With `Ibl` and `Effects.UseIbl`, `LightingFlags` sets bit 0, the three IBL indices take the views, and `PrefilterMaxMip` is `PrefilterMipCount - 1`. Either one missing leaves the flag and the indices at 0, so the shading passes test one bit.
> - With `Clusters`, the four cluster members take the light list's view and byte offset and the count and index SRVs.
>
> `Create` is public rather than internal, because `SharpCraft.Engine.Rendering` grants no `InternalsVisibleTo`, and it matches the other tested pure frame functions, `SunDiskConstants.Compute` and `ChunkVisibility.SelectVisible`. `FrameConstantsUploadTests` cover only its decisions, which are a frame without shadows leaving receivers fully lit, the IBL flag with the maps and the effect, without the effect, and without the maps, and a jittered view-projection written with its inverse.
>
> - `SkyConstants` follow `SkyboxRenderer`. `MoonDirection` is the negated sun direction, `MoonColor` is (0.5, 0.6, 1.0), and `MoonLuminance` and `NightSkyLuminance` are `Photometry.FullMoonLuminance` and `Photometry.NightSkyLuminance` times the pre-exposure. `SunIlluminance` is `DaylightModel.ExtraterrestrialIlluminanceLux` times the pre-exposure, or 0 without a sun. `MieG` is `AtmosphereSettings.MieG` and `Samples` is 16, the legacy `atmosphereSamples` default.
> - `TerrainConstants` take the chunk's `Origin`, its vertex view, the five atlas views, and the `PbrSettings` toggles and strengths. `MaterialFlags` sets bit 0 for `UseNormalMap`, bit 1 for `UseAoMap`, bit 2 for `UseMetallicMap`, and bit 3 for `UseRoughnessMap`. With an occlusion texture it sets bit 4, and `ScreenOcclusionIndex` is the occlusion's view, resolved in the execute lambda.
> - `SunDiskConstants.Compute(sun)` returns null exactly where the legacy `SunRenderer` returns early, which is no sun, an illuminance of 0 or less, or a sun more than 0.03 below the horizon in the sine of its elevation. Otherwise `ToSun` is the normalized negated direction, `Elevation` is its Y component, `ElevationFade` rises linearly from 0 at -0.03 to 1 at the horizon, `Luminance` is `Photometry.SunDiskLuminance` of the pre-exposed illuminance capped at `Photometry.HalfPrecisionSceneCeiling`, and `Size` is `100 * tan(SunAngularRadiusRadians)`.
> - `OutputConstants.Exposure` is `ExposureSettings.Exposure`, the compensation that multiplies the adapted gain. `Underwater` is 1 when `IsUnderwater` is set, `Time` is `RenderContext.Time`, and `InverseScreenSize` is the reciprocal of the camera's screen size. `ExposureIndex` is the exposure buffer's raw SRV, `BloomStrength` is `PostProcessSettings.BloomIntensity`, and `LocalStrength` is `ExposureSettings.LocalExposureStrength`. `Flags` sets bit 0 with a bloom result and bit 1 with local exposure levels, and `BloomIndex`, `LocalRegionIndex`, and `LocalFrameIndex` are their views, resolved in the execute lambda, or 0 without them.

## RHI game renderer

Replace step 5 of `Load`

> 5. Create the `PipelineLibrary` over the same `ShaderLibrary`, the `ChunkMeshManager`, the `GpuChunkMeshStore`, the `LightClusters` and the `EnvironmentLighting` over the pipeline library, the `ShadowMap`, the `SceneRenderer`, and the `RenderGraphExecutor`.

with

> 5. Create the `PipelineLibrary` over the same `ShaderLibrary`, the `ChunkMeshManager`, the `GpuChunkMeshStore`, the `LightClusters` and the `EnvironmentLighting` over the pipeline library, the `ShadowMap`, the `TemporalHistory`, the `HistogramExposure` over the pipeline library, the `SceneRenderer`, and the `RenderGraphExecutor`.

Replace step 7 of `Render`

> 7. `SceneRenderer.AddPasses` with the context, the atlas materials, the world's loaded chunks, the torch as the only static mesh, and the swapchain image as the output in the swapchain format. This adds the scene passes in the order Scene renderer lists.

with

> 7. `SceneRenderer.AddPasses` with the context, the atlas materials, the world's loaded chunks, the torch as the only static mesh, the frame's delta time, the renderer's `PostProcessSettings`, and the swapchain image as the output in the swapchain format. This adds the scene passes in the order Scene renderer lists.

In the `Dispose` paragraph, replace

> the environment lighting, the shadow map, the torch mesh,

with

> the environment lighting, the shadow map, the TAA history, the histogram exposure, the torch mesh,

## Shader toolchain, Shared structs

In the `FrameConstants` paragraph, replace

> because a pass's push constants hold at most 64 bytes and `TerrainConstants` already uses 56.

with

> because a pass's push constants hold at most 64 bytes and `TerrainConstants` already uses 60.

Replace the `TerrainConstants` heading line, table, and `MaterialFlags` sentence with this text.

> `TerrainConstants`, 60 bytes, pass constants of `terrain_vs` and `terrain_ps`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `ChunkOrigin` | `float3` |
> | 12 | `VertexBufferIndex` | `uint` |
> | 16 | `AlbedoIndex` | `uint` |
> | 20 | `NormalIndex` | `uint` |
> | 24 | `AmbientOcclusionIndex` | `uint` |
> | 28 | `MetallicIndex` | `uint` |
> | 32 | `RoughnessIndex` | `uint` |
> | 36 | `MaterialFlags` | `uint` |
> | 40 | `NormalStrength` | `float` |
> | 44 | `AmbientOcclusionStrength` | `float` |
> | 48 | `MetallicStrength` | `float` |
> | 52 | `RoughnessStrength` | `float` |
> | 56 | `ScreenOcclusionIndex` | `uint` |
>
> `MaterialFlags` enables the normal map with bit 0, the ambient occlusion map with bit 1, the metallic map with bit 2, the roughness map with bit 3, and the screen-space ambient occlusion with bit 4.

Replace the `OutputConstants` heading line and table with this text.

> `OutputConstants`, 52 bytes, pass constants of `output_ps`.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `SceneTextureIndex` | `uint` |
> | 4 | `Exposure` | `float` |
> | 8 | `Underwater` | `uint` |
> | 12 | `Time` | `float` |
> | 16 | `InverseScreenSize` | `float2` |
> | 24 | `ExposureIndex` | `uint` |
> | 28 | `BloomIndex` | `uint` |
> | 32 | `BloomStrength` | `float` |
> | 36 | `LocalRegionIndex` | `uint` |
> | 40 | `LocalFrameIndex` | `uint` |
> | 44 | `LocalStrength` | `float` |
> | 48 | `Flags` | `uint` |
>
> `Flags` enables the bloom composite with bit 0 and local exposure with bit 1.

## Shader toolchain, Passes

Replace the ambient sub-bullet of `terrain_ps`

> - The ambient, `EvaluateIbl` with the interpolated normal as the geometric normal when bit 0 of `LightingFlags` is set, and otherwise the legacy non-IBL fallback.

with

> - The ambient, `EvaluateIbl` with the interpolated normal as the geometric normal when bit 0 of `LightingFlags` is set, and otherwise the legacy non-IBL fallback. When bit 4 of `MaterialFlags` is set, the ambient is multiplied by the `Texture2D<float>` at `ScreenOcclusionIndex`, loaded at `SV_Position.xy`.

Replace the `output_ps` bullet

> - `output_ps` samples the scene with `SamplerPointClamp` through `SampleLevel`, multiplies by `Exposure`, applies the underwater tint and wobble when `Underwater` is nonzero, sanitizes, tone maps with ACES Hill, applies the piecewise sRGB OETF, and adds the TPDF dither at `SV_Position.xy`.

with

> - `output_ps` composites in the legacy `compositeSceneHDR` order. It samples the scene with `SamplerPointClamp` through `SampleLevel`, at the wobbled uv when `Underwater` is nonzero. With bit 0 of `Flags` it lerps the scene toward the bloom, sampled with `SamplerLinearClamp`, by `BloomStrength`. The exposure is `LoadExposure(ExposureIndex)` times `Exposure`. With bit 1 of `Flags` it multiplies the exposure by `CalculateLocalExposureGain` of the region level's `SampleBaseLayer`, the frame level's single texel, and the log2 of the luminance after the bloom, at least 1e-4, with `LocalStrength`. It then multiplies the scene by the exposure, applies the underwater tint, sanitizes, tone maps with ACES Hill, applies the piecewise sRGB OETF, and adds the TPDF dither at `SV_Position.xy`.

Replace the deviation row

> \| Terrain has no contact shadows and no GTAO. \| Contact shadows arrive with the screen-space passes in P8 and GTAO in P4, and neither has a pass to read from yet. \|

and the GTAO fragment's replacement of it

> \| Terrain has no contact shadows and does not read the ambient occlusion. \| Contact shadows arrive with the screen-space passes in P8, and `SceneRenderer` does not add the depth prepass or the GTAO pass. \|

with

> \| Terrain has no contact shadows. \| Contact shadows arrive with the screen-space passes in P8. \|

Replace the deviation row

> \| `output_ps` has no FXAA, bloom, local exposure, auto-exposure, vignette, chromatic aberration, or AgX and Reinhard tone maps. \| The output pass ports the manual physical-camera exposure and the ACES Hill path only. \|

with

> \| `output_ps` has no FXAA, vignette, chromatic aberration, or AgX and Reinhard tone maps. \| TAA replaces FXAA, and the output pass ports the ACES Hill path only, as the Tone map and display effects decision describes. \|

## Ambient occlusion

Remove this deviation row from the GTAO fragment's `Passes/Gtao.hlsl` table, because the frame constants now carry the jittered view-projection the legacy pass uses.

> \| The positions come from the unjittered `ViewProjection` in the frame constants, where the legacy pass uses the jittered projection. \| The RHI renderer has no TAA jitter yet. \|

## Scene tests

Replace the `SyntheticScene` paragraph under Scene tests with this text.

> `SyntheticScene` builds every frame's context from its `Settings` (`GraphicsSettings`), `PostProcessing` (`PostProcessSettings`), `PointLights`, `SunElevationDegrees` (45 by default), `UseTaa`, and `UseBloom`, all settable between frames. `UseTaa` and `UseBloom` set `Effects.UseTaa` and `Effects.UseBloom` and are on by default, so a default frame adds every post-processing pass. Every frame advances 0.25 seconds. It owns a `ShadowMap`, a `TemporalHistory`, and a `HistogramExposure` for its `SceneRenderer`, and its registry holds a `Transparent | Fluid` block, `SyntheticScene.Water`, that tests place to build water. `AddStaticMesh(vertices, texture)` uploads a `GpuStaticMesh` in a frame of its own, draws it in every later frame, and releases it with the scene. `CaptureFrame()` renders a frame that also copies the scene color before the TAA resolve through `GraphProbe.hlsl`'s `PSSample` into an `Rgba32Float` target, and returns a `SyntheticFrame(Display, SceneColor, PassNames)` with the names of the passes `AddPasses` declared. `ProjectToPixel(world)` returns the top-left pixel position of a world position under the scene's camera, `ToSun` is the unit direction toward the sun, and `SunIlluminance` is the sun's lux before pre-exposure.
>
> `MakeFramesRepeatable()` turns off TAA and the volumetrics and sets `AutoExposureSpeed` to 1000, which makes the time coefficient exactly 1, so the exposure adapts fully within each frame. Two frames of the same scene then display the same image. The TAA history and the volumetric dither change every frame, and the volumetric in-scatter reaches sky rays at the synthetic scene's height, so any test that compares frames calls it first. `RenderUntilConverged()` renders until the chunks are meshed and then until consecutive displays differ by at most 1/255 in every channel, with a 30 second timeout, and returns the last frame.
>
> The scene test classes in `RhiGpu` run on both backends.
>
> | Test class | Proves | Tolerance |
> |---|---|---|
> | `SceneShadowTests` | With an 8-block stone pillar placed 8 meters in front of the camera and the sun at 30, 45, and 70 degrees, the mean scene luminance within 1 pixel of the ground 1.6 meters from the pillar's center away from the sun is less than half that of the ground mirrored across the camera's X, which lies at the same distance in open sun, and the graph declares "Shadow cascade 0" to "Shadow cascade 3". | 2 times |
> | `SceneWaterTests` | With repeatable frames, a 5 by 4 block water pool placed on the ground in front of the camera changes the display texels within 3 pixels of its center by a mean largest-channel difference above 0.02 against the same scene without it, leaves one resident water mesh, adds the "Opaque snapshot" and "Water" passes, and keeps every scene color texel finite. | 0.02 |
> | `ScenePostProcessingTests` | A default frame declares the depth prepass, GTAO, sky, terrain, volumetric, TAA resolve, exposure, log luminance, bloom, and output passes in that order, with the level counts of `LocalExposurePyramid.CalculateLevelSizes` and `BloomPyramid.CalculateLevelSizes`. Turning off SSAO, the volumetrics, the volumetric intensity, TAA, the local exposure strength, bloom, or the bloom intensity drops exactly that effect's passes and keeps another effect's. | exact |
> | `SceneExposureTests` | With TAA and the volumetrics off, once the exposure has converged, the mean display channel within 4 pixels of open ground at (8, 1, -9) lies between the display values `output_ps` gives middle gray one stop darker and one stop brighter, through `OutputTransformProbe`. | 1 stop |
>
> `SceneExposureTests` meters the ground top, which is a uniform middle-gray texture (sRGB 118) with no shading. The histogram is center-weighted and includes the brighter horizon sky, so the ground displays about 0.6 stop below middle gray, at 0.157 against the 0.236 of middle gray, inside the measured bounds of 0.127 to 0.396 on hardware devices and on WARP and lavapipe. One stop holds that offset with margin and fails an exposure that is off by more than a stop. The exposure buffer's seed gain of 1 displays the ground at 0.190, inside the bounds, so the test does not detect metering that never adapts from the seed.
>
> `SceneLightingTests` covers these cases.
>
> | Case | Proves | Tolerance |
> |---|---|---|
> | Point light | With repeatable frames, a white light at a Faker position 0.3 above the ground, with four times the sun's illuminance, a range of 2, and attenuation (1, 0, 1), raises the mean display luminance of the texels within 2 pixels of the ground under it more than 1.5 times, and leaves every scene color texel more than 40 pixels away unchanged. The far texels compare scene color, because the light raises the metered average, which lowers the exposure of the whole display. | 1e-3 per channel for the far texels |
> | IBL | With `UseIbl` on, the mean scene luminance on two pillar faces that face away from the sun, so only the ambient lights them, differs by more than 5% from the fallback ambient, and every scene color texel is finite. | 5% |
> | Static mesh | With repeatable frames, a 1 by 1 quad with a white 1 by 1 texture sampled at v = 1, placed at a Faker position on the ground, displays brighter at its center than every texel of the lower half of the frame without it, and the graph declares the same passes with and without it. | none |

Remove the `ManualExposure.Compute` paragraph that follows the pass constants bullets. The rewritten Frame and pass constants above no longer contain it.

## GPU testing, Renderer GPU tests

Replace the `SyntheticScene` row's contents of the support type table with

> A fixed world from the real `World`, `Chunk`, and `BlockRegistry` types. It holds three by three chunks, a ground layer at Y 0 with a uniform middle-gray top and dirt sides, and five stone pillars, with an atlas of three 4 by 4 textures packed by `AtlasPacker`. The camera sits at (8, 6, -14) looking at (8, 3.5, 0) with a 70 degree reversed-Z infinite projection, and the sun stands at 30 degrees azimuth and `SunElevationDegrees` elevation, 45 by default. It renders through `SceneRenderer` into a 160 by 96 `Rgba8Unorm` target. `RenderUntilMeshed` renders frames until two consecutive frames find no dirty chunk and no pending mesh, and returns the second. `MakeFramesRepeatable` and `RenderUntilConverged` are described in Scene tests.

Add this row to the support type table after the `SyntheticScene` row.

> \| `OutputTransformProbe(device)` \| `Resolve(OutputTransformCase(SceneLuminance, Gain, BloomLuminance, BloomStrength))` resolves a uniform 4x4 `Rgba32Float` scene and bloom through the built `fullscreen_vs` and `output_ps` into a 4x4 `Rgba8Unorm` target, with `Gain` copied into a device-local exposure buffer that the shader reads through `LoadExposure`, a compensation of 1, and the bloom flag set when `BloomStrength` is above 0. It returns every color channel of every texel. \|

Replace the `OutputTransformTests` row with

> \| `OutputTransformTests` \| Through `OutputTransformProbe`, infinity, NaN, 100, 33000, and 65504 at a gain of 1 render white, and negative infinity, -1000, and -0.5 render black. Middle gray metered by `PhysicalCamera.ExposureFromAverageLuminance` renders strictly between black and white. A middle-gray scene under a bloom of 4 renders brighter on average by more than 0.05 at a bloom strength of 0.5 than at 0.02. Every color channel of every texel is checked. \| 2/255 from white or black \|

Replace the `CrossBackendEquivalenceTests` row's "Proves" cell with

> The synthetic scene with repeatable frames on Direct3D 12 and on Vulkan differs by more than 4/255 in some color channel in at most 0.5% of texels. On each backend the top row's mean color is more than 0.1 from the bottom row's, so the image holds both sky and terrain.

Replace the `BlockEditRemeshTests` row's "Proves" cell with

> With repeatable frames, after three stone blocks are set in front of the camera and the chunk is marked dirty, every frame before the chunk's new mesh is resident matches the frame before the edit, the frame whose upload lands changes more than 1% of texels, and the next frame matches it.

In the feature test class table, replace

> \| `SceneLightingTests`, `SceneShadowTests`, `SceneWaterTests` \| Scene tests \|

with

> \| `SceneLightingTests`, `SceneShadowTests`, `SceneWaterTests`, `ScenePostProcessingTests`, `SceneExposureTests` \| Scene tests \|

In the paragraph after the feature test class table, replace

> Its middle-gray case asserts the range between those bounds, so it fails when the metered middle gray clips to either end. The legacy bloom case waits for the bloom port in P4.

with

> Its middle-gray case asserts the range between those bounds, so it fails when the metered middle gray clips to either end. Its bloom case is the legacy bloom-strength case, with the scene and bloom textures uniform so the comparison depends on the composite alone.

In the list of GPU-free tests, replace

> `PipelineLibraryCacheTests`, `ManualExposureTests`, `ChunkResidencyTests`,

with

> `PipelineLibraryCacheTests`, `ChunkResidencyTests`,
