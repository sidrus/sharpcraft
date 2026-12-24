# Rendering Architecture

SharpCraft renders through one backend-neutral render hardware interface (RHI) with two implementations. Direct3D 12 is the primary backend on Windows. Vulkan is the permanent fallback on Windows and the only backend on Linux and Steam Deck. Both backends consume the same HLSL source, compiled by DXC to DXIL for Direct3D 12 and to SPIR-V for Vulkan.

## Decisions

| Topic | Decision | Reason |
|---|---|---|
| Backends | Direct3D 12 primary on Windows, Vulkan fallback everywhere and sole backend on Linux. | Both are explicit APIs with the same execution model, so one RHI shape fits both without emulation. |
| OpenGL | The renderer has no OpenGL backend. | A GL backend would force the RHI down to GL's binding and barrier model and block bindless. |
| Vulkan binding library | Vortice.Vulkan, not Silk.NET.Vulkan. | Current Vulkan 1.4 headers, and VMA plus SPIRV-Reflect bindings versioned together by the same maintainer as the Direct3D 12 bindings. Silk.NET.Vulkan 2.23.0 is on the maintenance 2.x line and has no VMA binding. |
| Vulkan baseline | Vulkan 1.3 with dynamic rendering, synchronization2, descriptor indexing, timeline semaphores, scalar block layout, and `VK_EXT_mutable_descriptor_type`. | This is the minimum that runs the one-heap bindless model from unmodified HLSL. |
| Direct3D 12 baseline | Shader Model 6.6, resource binding tier 3, enhanced barriers, through the Agility SDK runtime. | SM 6.6 `ResourceDescriptorHeap` is the bindless model, and enhanced barriers map 1:1 onto Vulkan synchronization2. |
| Agility SDK | Always shipped, loaded through `ID3D12SDKConfiguration1.CreateDeviceFactory`. | The .NET apphost cannot export `D3D12SDKVersion`. The device factory path needs no export and no Developer Mode, and it pins the runtime and debug layer independently of Windows Update. |
| Bindless on Vulkan | DXC's emulated descriptor heap over `VK_EXT_mutable_descriptor_type`. | Keeps `ResourceDescriptorHeap[i]` as the single shader idiom on both backends with one index space. Explicit `[[vk::binding]]` arrays per type would fork the shader source or the index space. |
| Shader compiler | DXC through Vortice.Dxc with Vortice.Dxc.Native, one package graph for the offline build and Debug hot reload. | Ships `dxcompiler` for win-x64 and linux-x64 in the standard `runtimes/` layout. Microsoft.Direct3D.DXC is Windows-only native layout that needs manual copying. |
| Shader language | HLSL 2021, Shader Model 6.6. Slang is a future option only. | DXC emits both targets from one source today. |
| Render graph | Lambda-based `AddPass(name, declare, execute)` with a pure compile step. No pass class hierarchy. | Barriers are derived in one tested place instead of hand-placed per pass. |
| Texture filtering | Full linear with 16x anisotropic filtering for block materials. | Brandon's call. |
| HDR | HDR output (P9) comes before GPU-driven terrain (P10). | Brandon has an HDR monitor. |
| GPU tests | Every GPU test runs on both backends. Hardware devices by default, WARP and lavapipe as software devices. | Proves backend equivalence continuously and runs on machines without a GPU. |
| Frames in flight | Two frames in flight, three swapchain buffers. | Lowest latency that keeps the GPU fed. |
| Pre-exposure | Shading pre-exposes by the adapted exposure of the latest completed frame, which `HistogramExposure` copies back two frames later, and falls back to `DaylightModel.PreExposure` until that copy exists. | Following the meter keeps the pre-exposed scene near middle gray at any light level, in a cave as well as in daylight. The sun pass caps the disk at `HalfPrecisionSceneCeiling`. |
| Device loss | Logged and the game exits. No recovery. | No current requirement for recovery. |
| RHI namespace | Every RHI type lives in `SharpCraft.Engine.Rhi` in the project root. The RHI defines its own `Rectangle` and `Extent2D`. | The contract carries no Silk.NET, `System.Drawing`, or native type, so backends and tests depend on nothing but the RHI. |
| Descriptor scope | Descriptors carry only the fields a current pass uses. `TextureDimension` with `ArrayLayers`, view dimensions and layer ranges, and the depth attachment layer serve the shadow cascades and IBL cubes. Primitive topology, stencil state, a mip on color attachments, and a full blend description join in the phase that first needs them. An enum with one member is not created. | YAGNI. A one-member enum carries no information. |
| Depth | `D32Float` is the only depth attachment format, with no stencil. `DepthCompare` holds only the reversed-Z comparisons `Greater` and `GreaterEqual`. `DepthTest.Clamp` clamps depth instead of clipping it, for shadow casters. | Reversed-Z with an infinite far plane needs nothing else, and a stencil format has no consumer. Clamping keeps casters in front of the light's near plane in the shadow map without stretching the cascade. |
| Pipeline caching | `PipelineLibrary` caches pipelines by a key that names manifest entries. Passes ask for their pipeline every frame instead of holding the handle. | Hot reload rebuilds pipelines in place, and a key that names shaders stays equal across a replacement. |
| Timestamps | Each frame slot owns `TimestampQueries.Capacity` (256) timestamp queries. The graph executor times up to 128 passes per frame, and the ticks are read two frames later without a stall. | The GPU timings overlay needs per-pass times, and reading them after the frame's fence never waits on the GPU. |
| Terrain vertex pull | `terrain_vs` loads the 32-byte pos(3)/uv(2)/normal(3) vertex from a raw `ByteAddressBuffer` view of the chunk's vertex buffer. | It is the raw-load idiom the ImGui vertex pull already uses, and the P10 layout amendment changes only the shader's byte offsets. |
| Chunk upload cap | `GpuChunkMeshStore` uploads at most 32 MB of chunk mesh data per frame, half of the 64 MB upload slice, and always at least one queued chunk. | The rest of the slice stays free for frame constants, ImGui, and texture uploads, and the queue always advances. |
| Terrain layer index | A chunk vertex carries its block texture array layer in u as `2 * layer + u`, and `terrain_ps` decodes `layer = floor(u / 2 + 0.25)` and the local u as `u - 2 * layer`. A material that does not tile vertically raises v by 2 the same way, and `terrain_ps` decodes that band as `floor(v / 2 + 0.25)`. | The pos(3)/uv(2)/normal(3) layout has no free slot. Every vertex of a face shares its layer, so the derivatives of the local uv equal those of the encoded uv and mip and anisotropy selection see the same footprint. Helper lanes outside a face's triangle extrapolate u past the face's 0 to 1 range, and the 0.25 offset decodes any encoded u in (2 * layer - 0.5, 2 * layer + 1.5) to the face's layer, so the derivatives stay continuous at both u edges. |
| Terrain culling | The terrain pipeline uses `CullMode.None`. | Chunk meshes wind their front faces counterclockwise, while the RHI treats clockwise faces as front-facing. Depth testing hides the back faces of the closed voxel meshes until P10 rebuilds the meshes. |
| Block texture filtering | Terrain samples the block albedo, normal, and specular arrays through `SamplerAnisotropicWrap`, full linear with 16x anisotropic filtering, over their full mip chains. A material that does not tile vertically samples through `SamplerAnisotropicWrapClampV`, which clamps v and still wraps u. | Each material has a layer of its own, so filtering never blends one material into another, and wrapping keeps a parallax shift past a face's edge inside the same material. A grass block's side is grass at the top and dirt at the bottom, so wrapping v would carry the grass rows onto the face's bottom edge, while its u edges continue into the neighboring grass block. |
| Block emission | A LabPBR emission of 1 (specular alpha 254) emits 1000 cd/m² times the albedo, and `terrain_ps` adds it after lighting as `albedo * emission * 1000 * PreExposure`. | LabPBR stores emission only as a fraction of a pack-defined maximum. One luminance constant keeps emissive blocks in the scene's physical units beside the sun's lux and the torch's lumens, and pre-exposing it like every other light keeps it inside the half-precision scene color. |
| Parallax and depth | Parallax occlusion shifts only the uv that the material maps are sampled at. It writes no pixel depth offset, and `terrain_ps` and `depth_prepass_ps` both alpha-test the albedo at the unshifted uv. | A depth offset would disable early depth testing for all terrain, and the 0.25-block depth range is too shallow for the silhouette to matter. Testing at the unshifted uv makes the prepass depth, which cannot trace parallax, cut out exactly the texels the terrain pass cuts out, so GTAO reads the same depth the terrain draws. |
| Material mips | Every texel of block mip `m` is computed from its full `2^m` by `2^m` footprint in mip 0, never from mip `m - 1`, with Toksvig-adjusted smoothness and the per-channel rules of the Block texture mips section. | Building from mip 0 keeps rounding error from accumulating down the chain, and Toksvig keeps distant surfaces from turning glossy as the normal detail averages away. |
| Readback | Readback goes through `MemoryKind.Readback` buffers, `CopyTextureToBuffer`, and the persistent span from `MapBuffer`. | One path serves GPU tests and later CPU-side queries, with no staging API. |
| Copy row pitch | Every buffer-to-texture and texture-to-buffer copy lays rows out at `TextureCopy.RowPitch`, the row bytes rounded up to 256. | Direct3D 12 requires 256-byte row alignment. Vulkan accepts it, so one layout serves both backends and the readback helpers. |
| Texture array upload | `TextureArrayUploader` opens its own frames and copies every layer of every mip separately, ending the frame and opening another whenever the next subresource does not fit in the rest of the upload slice. | A 256 px material costs about 1 MiB across its three arrays, so a content mod with a few dozen materials fills a 64 MiB slice, and only a single subresource larger than a whole slice fails. |
| Device creation | Each backend exposes `static Create(GpuDeviceOptions options, ILoggerFactory loggerFactory)` on its device class. `GpuDeviceOptions` carries the adapter kind, the validation switch, and the optional presentation surface. | The composition root and the GPU test fixture create devices the same way, and the RHI stays free of logging types. |
| lavapipe packaging | `SharpCraft.Rendering.TestSupport` copies the lavapipe natives itself instead of taking NuGet's assets. | The package's `linux-x64-nodmabuf` folder makes NuGet asset resolution raise NETSDK1206, which fails the build under `TreatWarningsAsErrors`. |
| Shadow cascade depth | Cascades use reversed depth, so the light's near plane maps to depth 1 and the far end of the cascade's range to 0. | The RHI then needs no conventional-depth compare or sampler. `DepthCompare` keeps only `Greater` and `GreaterEqual`, the shadow pass clears to 0 like every other depth target, and `ShadowCompare` keeps its single `GREATER` comparison. |
| Shadow casting | The caster pipeline is depth-only (`Format.Unknown` as the color format) with depth clamping, draws both faces, and every resident opaque mesh casts into every cascade with no culling against the cascade. | Clamping keeps casters between the light and the cascade's near plane in the map without stretching the cascade, and a frustum test against the cascade would drop exactly those casters. The chunk meshes keep the counterclockwise winding that Terrain culling describes. |
| Shadow map lifetime | The cascade array is a persistent texture that the graph imports every frame from `Undefined` with no final state. | The frame constants carry its bindless view and are written before the graph executes, so the view must exist before any pass resolves it. Every layer is cleared and redrawn each frame, so the first barrier discards the previous contents instead of waiting on them. |
| Sun shadows | A frame casts sun shadows only when it has a sun whose illuminance is above 0. Otherwise it adds no shadow pass and its frame constants carry `CascadeCount` 0. | Without sunlight the shadowed term is 0 everywhere, so the four cascade passes would draw every chunk for no visible change. |
| Cluster light lists | Each cluster owns a fixed slot of 100 indices at `cluster * 100` beside one count per cluster, filled by one compute pass that computes the cluster's view-space AABB inline. | Fixed slots need no atomic counter, reset pass, or per-cluster offset, and the inline AABB needs no buffer to store, schedule, or invalidate on resize. A shading pass finds a cluster's lights from its index alone, and the AABB costs a few multiplies and two `pow` calls. |
| Frame lights | The frame's point lights live in the upload ring and are read through `UploadAllocation.RawView` as a `ByteAddressBuffer`. | They change every frame, so a persistent buffer would only add a copy. |
| Point lights | A point light is authored in lumens, and its intensity is `flux / (4 * pi)` candela. Its falloff is inverse-square with a smooth window, `saturate(1 - (d / range)^4)^2 / max(d^2, 0.01^2)`, which reaches 0 at the range where the cluster cull sphere ends. `RenderContextBuilder` applies the pre-exposure to the flux. | Lumens put point lights in one physical unit system with the sun's lux and the camera exposure, so a torch and daylight share one exposure without a per-light scale factor. |
| IBL ownership | `EnvironmentLighting` owns the IBL textures outside the render graph and records its own barriers into the command list, as `TextureUploader` does. After every bake the textures rest in `ShaderResource` for pixel and compute shading. | The bake runs only when the sun has moved, and one queue orders it after the previous frames' reads, so it needs no graph layer tracking. Later frames read the maps through their bindless indices with no barrier. |
| DFG table format | The DFG lookup table is `Rgba16Float` with the scale in red and the bias in green. | `Format` needs no two-channel member for one table. |
| Water depth | The water pass binds no depth attachment. It reads the scene depth as a texture and its pixel shader discards a fragment whose `SV_Position.z` is at most the opaque depth. | The pass samples the opaque depth for SSR, the refraction, and the bed distance, and one pass cannot sample a texture it also binds as its depth attachment. Under reversed-Z the discard is a `Greater` depth test with depth writes off. |
| Water reflections | Whenever a water mesh is visible, an "Opaque snapshot" pass copies the scene color through a full-screen `copy_ps` draw. The water pass samples the snapshot for its refraction and its SSR and writes its composited color over the scene with `BlendMode.Opaque`. | A pass cannot sample the color target it draws into, and the RHI has no texture-to-texture copy, so a pixel copy needs no new command on either backend. The water attenuates what lies behind it per channel, which a single blend alpha cannot express, so the shader composites the snapshot itself. |
| Static meshes | The torch and every other static mesh draw inside the terrain pass after the chunks. Its light is a point light in the cluster lists. | The torch is opaque geometry over the same color and depth targets, so a pass of its own would only add a render pass boundary. |
| LabPBR metals | `DecodeLabPbrSpecular` shades the LabPBR predefined metal codes 230 to 254 as albedo metals, the same as code 255. | The predefined metal table covers only codes 230 to 237 and needs complex IOR data that no block uses. |
| Single-channel format | The RHI has three float formats with fewer than four channels. `Format.R16Float` maps to `DXGI_FORMAT_R16_FLOAT` and `VK_FORMAT_R16_SFLOAT` at 2 bytes per texel. `Format.Rg16Float` maps to `DXGI_FORMAT_R16G16_FLOAT` and `VK_FORMAT_R16G16_SFLOAT` at 4 bytes per texel. `Format.R32Float` maps to `DXGI_FORMAT_R32_FLOAT` and `VK_FORMAT_R32_SFLOAT` at 4 bytes per texel. Each works as a render target, a sampled texture, and a storage texture on both backends, and `R32Float` storage textures take typed loads, which both APIs guarantee for that format. | The ambient occlusion and log-luminance targets store one value each, and a 16-bit float holds both ranges at half the bandwidth of a 32-bit channel. The velocity target stores a two-component screen-space motion vector, which `Rg16Float` holds at the same 4 bytes per texel. The Hi-Z depth pyramid stores reversed-Z depth, whose distant values crowd toward 0 and lose their ordering in 16 bits, so it uses `R32Float`. |
| Blend modes | `BlendMode` is a list of named blend states, and `Transmittance` serves the volumetric composite. | `Transmittance` adds the source color to the destination times the source alpha, which scales the scene by the march's transmittance in alpha and adds the in-scattered light. Each named mode maps to one fixed state per backend, and no pass needs a free-form blend description. |
| Post-process settings | One `PostProcessSettings` class in `SharpCraft.Engine.Rendering.Pipeline` holds the HUD-editable atmosphere, volumetric, and bloom values. `RhiGameRenderer` owns one instance and passes it to the HUDs as `HudContext.PostProcessing`. | The scene passes and `AtmosphereControlHud` share the values through one mutable instance. |
| Tone map and display effects | `AtmosphereControlHud` has no tone map choice and no vignette or chromatic aberration controls, and `PostProcessSettings` holds none of them. | The output transform implements only the ACES Hill tone map and has no vignette or chromatic aberration. |
| Depth prepass | `SceneRenderer` adds the depth prepass every frame. It draws the frustum-visible opaque chunk meshes with `terrain_vs` and `depth_prepass_ps` and then the static meshes with `static_mesh_vs` and `static_mesh_prepass_ps` into a transient `D32Float` depth, `Rgba16Float` normal-roughness, and `Rg16Float` velocity of its own, binding the frame constants. Both pixel shaders discard the texels their scene pass cuts out, at the unshifted uv for the chunks, and write the world-space normal and perceptual roughness their scene pass shades with and the velocity. Its pipelines do not clamp depth. Water draws nothing into the prepass. | The velocity, GTAO, contact shadows, and screen-space reflections all read the prepass, so it is the one screen-space input pass rather than an effect of its own. The prepass must hold exactly what the scene passes draw, because the screen-space passes apply by screen texel, and a depth with solid cutout quads, such as leaves, would darken the geometry seen through their holes. Sharing the vertex shaders and the cutoffs makes the prepass rasterize the same positions and drop the same texels. The camera's near plane must clip geometry, because clamping would write geometry in front of it at depth 1. Without water in the prepass, TAA reprojects a water texel with the velocity of the surface behind it, which differs from the water's own only by the parallax between the two depths. |
| Tangent frame | Shaders derive the tangent and bitangent per pixel from the screen derivatives of the world position and uv, through `CalculateCotangentFrame` in `Common/Parallax.hlsli`. | The chunk vertex layout has no tangents, and the P10 greedy meshes will tile uvs across merged quads, which the derivative frame follows without any vertex data. |
| Antialiasing | Temporal antialiasing is the RHI renderer's only antialiasing, with no FXAA. | TAA resolves the edges over frames, so FXAA would only soften the resolved image. |
| TAA history lifetime | `TemporalHistory` owns the two history textures outside the graph, and the graph imports both every frame with fixed states. A frame with TAA off empties the history, so the first resolve after TAA is turned back on passes its frame through. | The history must outlive the frame, and both textures end every frame in the same read state, so the next frame states their layout without asking the executor. A history from before TAA was turned off holds an old frame and an old view-projection, which the resolve would blend into the new frame. |
| Adapted exposure | The adapted absolute exposure lives in a persistent GPU buffer that the auto-exposure passes write and the output pass reads through `LoadExposure` in the same frame. The CPU reads a copy two frames later, through `HistogramExposure.ReadCompletedExposure`, only to choose a later frame's pre-exposure. | The exposure depends on the previous frame's exposure, so keeping it on the GPU puts no frame of latency between metering and display. The device keeps two frames in flight, so the copy from two frames earlier is complete when `BeginFrame` returns and reading it needs no stall. |
| Post-process pyramids | The local exposure and bloom pyramids are chains of separate single-mip transient textures, one per level, each drawn by a full-screen pixel pass from the previous level. | The executor rejects color attachments at a mip other than 0, so each level must be its own texture to be rendered into, and pixel passes between separate textures need no new RHI command on either backend. |
| Log-luminance downsample taps | `log_luminance_ps` and `log_luminance_downsample_ps` average four bilinear taps half a source texel diagonally from the destination texel's center through `SamplerLinearClamp`. | On an even source axis the taps land on the centers of the 2 by 2 source block, which is their box average. On an odd axis the taps blend the neighboring texels in, so the footprint stays centered on the destination texel and the last row or column contributes instead of being dropped. |
| Bloom upsample | Each upsample writes a separate "Bloom up i" texture. Its shader lerps the downsampled level i toward the 3x3 tent of the next smaller level by `BloomPyramid.CalculateUpsampleWeight`, which is accumulated / (accumulated + 1). | `BlendMode` has no constant-alpha member, and the shader lerp needs none. A pass cannot sample the texture it renders into, so the result goes to a new texture instead of back into the downsampled level. |
| Contact shadows | With `Effects.UseContactShadows`, a frame with sun shadows marches contact shadows over the prepass depth, and the chunks multiply their sun light by them. Static meshes cast them but do not receive them. | Static meshes receive no cascade shadows either, so their sun light stays consistent. |
| TAA jitter scope | With TAA on, the frame constants carry the jittered view-projection, so every pass that rasterizes or reconstructs screen positions uses it. Shadow cascades, light clusters, chunk visibility, and the TAA reprojection use the unjittered camera. | The sky, terrain, depth prepass, GTAO, water, and volumetrics must agree on where each texel lies. The TAA reprojection maps a static texel onto the same history texel only with the unjittered matrices. Cascade fitting, cluster bounds, and frustum culling are not drawn to the screen, so the jitter would only move them without antialiasing anything. |
| Frame counter | `SceneRenderer` keeps one frame counter, masked to stay non-negative when it wraps, and passes it to the TAA jitter, GTAO, the volumetrics, and, with TAA on, the sky visibility rays as `FrameIndex`. | One counter keeps the per-frame sequences in step, and the passes stay free of state. |
| Scene preset freeze | A scene preset pauses world time and freezes the player. `Game` skips the player controller's update and fixed update, so input, physics, and gravity never move the camera. | A frame-for-frame comparison across backends needs the pose and the time to stay fixed. The player can still unpause time from the atmosphere HUD. |
| Cave preset chamber | The cave preset clears a sealed chamber of air inside a hill when it is applied. | The default world generator is a heightmap with no caves or overhangs, so no seed holds an enclosed space to stand in. |
| Default renderer | `--renderer auto` is the default. It tries Direct3D 12 and then Vulkan on Windows, and Vulkan on Linux. | Direct3D 12 is the primary backend, and a machine whose adapter lacks a Direct3D 12 capability still starts on Vulkan. |
| Device fallback logging | A candidate backend that cannot create a device logs a warning, and only running out of candidates logs a critical error and exits. | A failed candidate is an expected outcome on hardware without that backend, and the game still starts on the next one. |
| Block materials | Each block material is one LabPBR 1.3 set of PNG files, registered in `ISharpCraftSdk.Materials`. | LabPBR is the format resource packs ship, so packs work unconverted. |
| Game renderer | `Game` takes `RhiGameRenderer` directly, and `AvatarLoader` takes `RhiGuiTextureStore` directly, with no interface over either. | Each has one implementation, so an interface would add a seam with nothing behind it. |
| Synthetic scene presets | The cross-backend equivalence test renders synthetic versions of the five scene presets, built by `SyntheticScene` from the real `World`, `Chunk`, and `BlockRegistry` types, instead of the game's seed 42 world. | The rendering tests cannot load the base game's world generator, which ships in the `SharpCraft.CoreMods` mod. The synthetic presets keep each preset's feature, which is its sun, an enclosure that hides the sky, or a camera in water. |
| Preset sun elevation | A synthetic preset takes its sun elevation from the game's `WorldTime.SetHour` and `Sun` at the game preset's hour, through `GameSun.CalculateElevationDegrees`. | The elevation then follows the game's sun model instead of a copy of it. The model puts the sun 15 degrees from overhead per hour from noon, so noon is 90 degrees, dawn at 5:30 is -7.5, and night at 22:00 is -60. |
| Preset feature checks | The noon, dawn, night, and cave checks read the scene in cd/m², the captured scene color divided by the captured frame's `SyntheticFrame.PreExposure`, rather than display values. | Auto-exposure brings every preset's display toward middle gray, so the night image displays brighter than the noon sky and display brightness cannot tell the presets apart. |
| Occupancy storage | Sky visibility stores its occupancy in a raw buffer with one bit per cell, not in a 3D texture. All three clipmap levels take 96 KB. | The RHI has no 3D texture, and a bit buffer needs no new RHI type on either backend. |
| Whole-level uploads | A dirty occupancy level is uploaded whole, with no toroidal addressing. | One level is 32 KB, so all three cost 96 KB of the 64 MB upload slice, and the 8-cell snap recenters a level only once per 8 cells of travel. |
| Coarse occupancy | A coarse occupancy cell is occupied when any block in it occludes. | Light never leaks through a one-block wall at a distance. Coarse cells over-occlude, so a ray sees them only after leaving the finer levels or when its surface lies outside level 0. |
| Coarse ray origin | A surface outside level 0 starts its rays one cell of its level plus 0.05 blocks off the surface, repeated with the coarser cell size when that origin lands in a coarser level. | The origin's coarse cell then lies wholly in front of the surface, so the surface's own cell never occludes its rays. A 0.05 offset would start a ray inside a 2- or 4-block cell that holds the surface's block, so distant terrain would lose its sky ambient in height bands. Occluders closer than that one cell are missed. |
| Rays below the horizon | Sky visibility counts every ray of the cosine hemisphere, including the rays that hit the ground. | The IBL's lower hemisphere is the atmosphere seen toward the ground, which the ground blocks. Light reflected from the ground is P11's DDGI. |
| Inline tracing | `terrain_ps` and `water_ps` trace sky visibility in their own pixel shaders. | Sky visibility then needs no pass, no target, and no depth prepass, and TAA averages the four rays per pixel over frames. |
| Frame index without TAA | `FrameIndex` is 0 with TAA off. | Frames without TAA are then identical, so repeatable scene tests converge. |
| Background occupancy builds | `ChunkOccupancyStore` builds chunk occupancy as `IJobScheduler` jobs, fed by the chunks whose meshes completed. | A chunk's 65,536 locked block reads take milliseconds, so they run off the render thread as meshing does. |
| Top early-out | An upward ray at or above the last level's top escapes at once. | Most open-sky rays then end in a few steps. |
| Clipmap updates with sky visibility off | `SceneRenderer` updates the occupancy clipmap and adds its upload every frame, and only `FrameConstantsUpload` applies `Effects.UseSkyVisibility`. | Turning the setting on then shades with a current clipmap in the same frame, with no rebuild of every chunk. |

## Projects

References point downward only.

| Project | References | Packages | Holds |
|---|---|---|---|
| `SharpCraft.Sdk` | none | none | The modding contract. |
| `SharpCraft.Engine` | Sdk | ImGui.NET, Microsoft.Extensions.Logging | World, physics, mods. |
| `SharpCraft.Engine.Rhi` | none | none | Handles, descriptor records, enums, `IGpuDevice`, `ICommandList`, `ISwapchain`, `IPresentationSurface`, the shader manifest model, the binding-model validator, `TextureCopy`, and the pure allocators. No native, Silk.NET, or logging types. |
| `SharpCraft.Engine.Rhi.D3D12` | Rhi | Vortice.Direct3D12, Vortice.DXGI, Microsoft.Direct3D.D3D12, Microsoft.Extensions.Logging.Abstractions | The Direct3D 12 device, swapchain, and command list. The Agility runtime is copied to `D3D12\` beside the executable. |
| `SharpCraft.Engine.Rhi.Vulkan` | Rhi | Vortice.Vulkan, Vortice.VulkanMemoryAllocator, Microsoft.Extensions.Logging.Abstractions | The Vulkan device, swapchain, and command list. |
| `SharpCraft.Engine.Rendering` | Sdk, Rhi | ImGui.NET, Microsoft.Extensions.Logging, StbImageSharp | The render graph (`Graph/`), the scene passes (`Frame/`), the pipeline and shader libraries, shader struct mirrors, and ImGui renderer (`Gpu/`), chunk mesh upload (`Chunks/`), the block texture arrays (`Textures/`), the shadow map and cascade math (`Shadows/`), the light clusters and photometry (`Lighting/`), the histogram auto-exposure and the local exposure pyramid (`Exposure/`), the TAA jitter and history (`Temporal/`), the IBL bake (`IBL/`), static meshes (`Meshes/`), the sky visibility occupancy and clipmap (`SkyVisibility/`), the Hi-Z depth pyramid (`ScreenSpace/`), the post-process settings (`Pipeline/PostProcessSettings`), and the HLSL sources under `Assets/Shaders/`. It never references a backend project. |
| `tools/SharpCraft.ShaderCompiler` | Rhi | Vortice.Dxc, Vortice.Dxc.Native, Vortice.SPIRV.Reflect | `DxcShaderCompiler`, `ShaderStructReflector`, `ShaderDependencyIndex`, and the console entry point the build runs. |
| `SharpCraft.CoreMods` | Sdk | none | Base-game content. |
| `SharpCraft.Client` | everything above | Silk.NET.Core, Silk.NET.Windowing.Common, Silk.NET.Input, Silk.NET.Maths, Facepunch.Steamworks, Microsoft.Extensions.Logging, Microsoft.Extensions.Logging.Console | The composition root. It picks the backend, creates the window, and wires hot reload in Debug. |

The backends, the shader compiler, `SharpCraft.Rendering.TestSupport`, and `SharpCraft.Engine.Rhi.Tests` carry native dependencies and build for x64 only, like the client.

`SharpCraft.Engine.Rendering` holds a build-order-only reference to the shader compiler (`ReferenceOutputAssembly="false"`) so the tool exists before the shader build step runs. The client references `SharpCraft.ShaderCompiler` as an assembly only in the Debug configuration.

Test projects:

- `tests/SharpCraft.Engine.Rhi.Tests` holds the pure RHI logic tests and the device-level GPU tests on both backends.
- `tests/SharpCraft.Engine.Rendering.Tests` holds the pure render graph (`Graph/`), frame (`Frame/`), render context (`Pipeline/`), chunk (`Chunks/`), block texture (`Textures/`), shadow (`Shadows/`), lighting and cluster (`Lighting/`), exposure (`Exposure/`), temporal antialiasing (`Temporal/`), IBL (`IBL/`), sky visibility (`SkyVisibility/`), and Hi-Z (`ScreenSpace/`) tests, the shader toolchain and layout reflection tests (`Shaders/`), the GPU-free `ClipRectScissor`, `PassTimings`, and `PipelineLibrary` cache tests (`Gpu/`), and the RHI GPU tests on both backends in `RhiGpu/`. It references `SharpCraft.ShaderCompiler` for DXC and SPIR-V reflection.
- `tests/SharpCraft.Rendering.TestSupport` holds `GpuDeviceFixture`, `GpuProbe` (readback helpers over `IGpuDevice`), and the software-device natives. Both test projects above reference it.

## Backend selection

The client accepts `--renderer`.

| Value | Backends tried |
|---|---|
| `auto`, the default | Direct3D 12 and then Vulkan on Windows, Vulkan on Linux. |
| `d3d12` | Direct3D 12 only. Linux has no candidate. |
| `vulkan` | Vulkan only. |

`RendererArguments.Parse` in the client reads `--renderer` into a `RendererChoice` (`Auto`, `D3D12`, `Vulkan`). With no flag it returns `Auto`. A flag with no value or any other value throws `ArgumentException` whose message lists `auto`, `d3d12`, and `vulkan`, and `Program.cs` logs it through `ProgramLog.InvalidRendererArgument` before exiting.

`RendererSelection.Resolve(RendererRequest, OSPlatform)` in `SharpCraft.Engine.Rhi` is a pure function from the request and the operating system to the ordered list of backends to try, and `RendererSelectionTests` cover every request on both platforms.

| Request | Windows | Linux |
|---|---|---|
| `RendererRequest.Auto` | `[D3D12, Vulkan]` | `[Vulkan]` |
| `RendererRequest.D3D12` | `[D3D12]` | `[]` |
| `RendererRequest.Vulkan` | `[Vulkan]` | `[Vulkan]` |

`Program.cs` creates the window with `GraphicsAPI.None`, initializes it, maps the choice to a `RendererRequest`, and resolves the candidates for the current operating system. An empty list logs `ProgramLog.RendererUnsupportedOnPlatform`. Otherwise it tries each candidate in order with `GpuAdapterKind.Hardware`, validation enabled in Debug builds, and a `SilkPresentationSurface` over the window, and the first device created is the game's device. A candidate that throws `GpuDeviceUnavailableException` logs its backend, reason, and missing capabilities through `ProgramLog.GpuDeviceUnavailable` as a warning, and the next candidate is tried. A failed creation disposes every native object it created, so the next backend starts from the bare window. When no candidate creates a device, `ProgramLog.NoGpuDeviceAvailable` logs the request and the backends tried. In both failure cases the client shuts Steam down and exits.

### Scene presets

The client accepts `--scene noon|dawn|night|cave|underwater`, a debug option that fixes the world seed, the time of day, and the camera pose so that both backends can be compared frame for frame. It combines with any `--renderer` value.

`SceneArguments.Parse` in the client reads `--scene` into a `ScenePreset` from `ScenePresets.All`, or returns null with no flag. A flag with no value or an unknown name throws `ArgumentException` listing the valid names, which `Program.cs` logs through `ProgramLog.InvalidSceneArgument` before exiting.

`ScenePreset(Name, Seed, Hour, Position, Yaw, Pitch)` holds the preset. `Position` is the player entity's position, with the camera 1.6 meters above it. `Yaw` is in degrees with 0 facing north (-Z) and 90 facing east (+X), as `LocalPlayerController` measures it. `Pitch` is the `FirstPersonCamera` pitch in degrees, positive upward. The optional `ClearedRegion` is an `Aabb` with integer corners and an exclusive maximum whose blocks are set to air when the preset is applied.

Every preset uses seed 42, the seed the client uses without a preset, and faces east, where the sun rises.

| Name | Hour | Position | Yaw | Pitch | View |
|---|---|---|---|---|---|
| `noon` | 12:00 | (-23.5, 80, 0.5) | 90 | -15 | From the grass of a hill at y 79, down the slope to a lake that spans x 4 to 50 at z 0, its far shore, and the sky, under the overhead sun. |
| `dawn` | 5:30 | (-23.5, 80, 0.5) | 90 | -15 | The same view in twilight before sunrise, with the brightest sky ahead. |
| `night` | 22:00 | (-23.5, 80, 0.5) | 90 | -15 | The same view at night. |
| `cave` | 12:00 | (-54.5, 64, 0.5) | 90 | -10 | From the west end of a sealed chamber, along its 12-block length to the far wall. `ClearedRegion` is (-56, 64, -4) to (-44, 69, 5), 12 by 5 by 9 blocks of stone under at least 8 blocks of rock, so no sky is visible. |
| `underwater` | 12:00 | (14.5, 58, 0.5) | 90 | 0 | From 3.4 blocks below the lake's surface at y 63, over a bed at y 54 that falls to y 50 ahead, with the underside of the surface above. |

The Dawn and Night hours match the atmosphere HUD's Dawn and Night buttons. The poses come from the default generator's seed 42 heightmap within 64 blocks of the origin. The lake east of the origin is 12 blocks deep at its center, and the hill west of it is high enough to hold a 5-block chamber under 8 blocks of rock.

With a preset, `Program.cs` generates the world with the preset's seed around the preset's position and passes the preset to `Game`. Without one it generates seed 42 around the origin and passes null. `Game` applies a preset on load.

1. Spawn the player entity at `Position` with the rotation `LocalPlayerController` applies for `Yaw`, a rotation of `-Yaw` degrees about +Y, and set the camera's `Pitch`. The entity's previous position and rotation equal the spawn pose, so interpolation never moves the camera.
2. Call `WorldTime.SetHour(Hour)` and pause world time.
3. Set every block in `ClearedRegion` to air.

World streaming follows the player entity's position, so it stays centered on the preset's position. The top Decisions table holds the freeze and the cave chamber.

`WorldTime.SetHour(hour)` sets `Time` so that the clock reads that hour, with 6 AM at the sun angle π. The atmosphere HUD's time buttons call it.

`SceneArgumentsTests` in `tests/SharpCraft.Client.Tests` check that each of the five names returns the preset with that `Name`, that an absent flag returns null, and that a missing or unknown value throws `ArgumentException`. `WorldTimeTests` in `tests/SharpCraft.Engine.Tests/Universe` check that `SetHour` with a Faker hour and minute, at any hour and at hours before 6 AM, under a Faker `DayDurationInMinutes`, gives a `FormattedTime` of that hour and minute and a `NormalizedTime` of the hours since 6 AM over 24.

### Game and its renderer

`Program.cs` builds a `GameSession` (window, world, SDK, mod loader), constructs a `RhiGameRenderer` from the session and the created device, and hands both to `Game` with the scene preset or null. `Game` owns the renderer and disposes it.

| `RhiGameRenderer` member | Purpose |
|---|---|
| `Load(GameRendererSetup)` | Creates every GPU resource on the device it received from `Program.cs`. The setup carries the input context (for the ImGui backend), the `HudManager`, and the `Hotbar`. The renderer registers `HotbarHud`, because the hotbar draws the renderer's block material icons. |
| `Render(GameFrame)` | Draws one frame. `GameFrame` carries the camera, the interpolation alpha between the last two fixed steps, the frame delta time, and the game-owned part of the `HudContext`. |
| `Resize(Vector2D<int>)` | Adapts to the framebuffer size that `Game` receives from `IWindow.FramebufferResize`. |
| `PlaceTorch(Vector3)` | Adds a torch model at a base position. |
| `ReloadContent()` | Rebuilds content-derived GPU resources after the mods re-register. |
| `PendingChunkMeshes` | The chunk count waiting for a mesh build or upload, shown in diagnostics. |
| `Dispose()` | Releases every GPU resource and the device. |

`Game` owns the window events, input, the player and camera, the scene preset, the fixed-step loop, the lifecycle manager, HUD update, world streaming, `WorldTime` and `Sun`, torch light registration and the torch count, mod re-registration and chunk re-marking on reload, and diagnostics.

The renderer owns the graphics device, ImGui frame begin and end, VSync from `GraphicsSettings` applied at the start of each frame, the avatar texture upload (`AvatarLoader`), the block texture arrays and icons, chunk meshing and upload, every pass and resource, the torch model, and resize. Each frame it adds what it owns to the `HudContext` (`MeshManager`, `PostProcessing`, `Avatar`) and calls `HudManager.Draw` inside its own ImGui frame, so every HUD draws exactly once per frame after the scene. `PostProcessing` is the renderer's own `PostProcessSettings`.

### Render context

`GameRenderContextBuilder(World, ISharpCraftSdk)` builds a frame's `RenderContext`. `Build(GameFrame, screenSize, adaptedExposure)` passes `adaptedExposure`, the adapted exposure of the latest completed frame or null, to `RenderContextBuilder.Build`. It takes the camera position from `FirstPersonCamera.GetInterpolatedPosition` at the frame's alpha, or `ICamera.Position` for any other camera. The camera is underwater when the block containing that position is a fluid.

| Field | Value |
|---|---|
| Fog color | The underwater tint (0, 0.4, 0.8) or the sky tint (0.53, 0.81, 0.92), times the luminance of a white Lambertian surface under `DaylightModel.HorizontalIlluminance` at the sun's elevation. |
| View distance | `World.Size * World.ChunkSize`. |
| Camera | The screen size sets the camera's screen width and height and the projection's aspect ratio. |
| Atmosphere | The default (1, 1, 1, 0.8). |

`RenderContextBuilder.Build` takes an optional trailing `adaptedExposure` and pre-exposes the sun's illuminance, the point lights' flux, the fog color, and `SceneLighting.PreExposure` by `PreExposureSelection.Choose(adaptedExposure, Sun.ElevationOf(sun.Direction))`. `Choose` returns a positive finite adapted exposure unchanged and returns `DaylightModel.PreExposure` at the sun's elevation for null, zero, a negative value, NaN, or an infinity. `RhiGameRenderer` and the synthetic scene pass `HistogramExposure.ReadCompletedExposure()`, so every frame from the third on is pre-exposed by the adapted exposure of the frame two before it.

`RhiGameRenderer` passes the framebuffer size and replaces the atmosphere with `PostProcessSettings.Atmosphere`, the (`RayleighScale`, `MieScale`, `OzoneScale`, `MieG`) of the settings that `AtmosphereControlHud` edits.

### Post-process settings

`PostProcessSettings` is a mutable class shared by reference, like `GraphicsSettings`.

| Property | Default | Meaning |
|---|---|---|
| `MieG` | 0.8 | The Mie phase asymmetry, which the atmosphere LUTs, the aerial perspective atlas, and the volumetric march read through `RenderContext.Atmosphere.MieG` |
| `RayleighScale`, `MieScale`, `OzoneScale` | 1 | The scales on Rayleigh scattering, aerosol scattering and extinction, and ozone absorption that the atmosphere LUTs read through `RenderContext.Atmosphere`, as Atmosphere describes |
| `VolumetricEnabled` | true | Whether the volumetrics draw |
| `VolumetricDensity` | 0.012 | The volumetric scattering and extinction coefficient at the fog floor |
| `VolumetricExtinction` | 0.005 | The extra haze extinction |
| `VolumetricSamples` | 48 | The volumetric ray-march step count |
| `VolumetricIntensity` | 0.5 | The scale on the volumetric in-scatter |
| `BloomIntensity` | 0.05 | The bloom composite strength |
| `BloomThreshold` | 1 | The bloom prefilter threshold |
| `BloomMaxLuminance` | 4 | The bloom prefilter's luminance ceiling |

`AtmosphereControlHud` draws while the HUD context carries both `Lighting.WorldTime` and `PostProcessing`. Its sections are Time of Day, Atmospheric Scattering with the Earth, Mars, Hazy, and Clear presets, Volumetrics, and Bloom.

### RHI game renderer

`RhiGameRenderer` takes the session and the created device and owns the device from then on. `Load` runs in this order.

1. Create the swapchain from the framebuffer size and `GraphicsSettings.VSync`.
2. Create a `ShaderLibrary` over the client's compiled `Shaders` directory, create and select the ImGui context with the default font, build `ImGuiRenderer` over the swapchain format, and subscribe `ImGuiInputBridge`.
3. Start the Steam avatar load through `AvatarLoader` over `RhiGuiTextureStore`.
4. Load every `ISharpCraftSdk.Materials` entry through `BlockMaterialLoader.Load`, and in one frame of its own upload the block content and the torch, a `GpuStaticMesh` from `TorchModel.BuildMesh()` and `TorchModel.BuildTexture()` as an `RgbaImage`. An empty material registry throws `InvalidOperationException`, because the scene cannot draw terrain without block textures.
5. Create the `PipelineLibrary` over the same `ShaderLibrary`, the `ChunkMeshManager`, the `GpuChunkMeshStore`, the `SkyVisibilityClipmap` with a logger from `sdk.LoggerFactory.CreateLogger<ChunkOccupancyStore>()`, the `LightClusters` and the `EnvironmentLighting` over the pipeline library, the `ShadowMap`, the `TemporalHistory`, the `HistogramExposure` over the pipeline library, the `HiZBuffer`, the `SceneRenderer`, and the `RenderGraphExecutor`.
6. Register `GpuTimingsHud` over the executor's `LastTimings`.
7. In Debug, create `ShaderHotReloader` for the device's backend with `ShaderSourceRoot.Read()` and start it.

`RhiBlockContent(Layers, Textures, Icons)` holds the resources derived from the registered block materials. The renderer builds the arrays with `BlockTextureArrayBuilder.Build` over the loaded materials in registry order. `Layers` is the `BlockTextureLayers` over the arrays' layers and the block registry, `Textures` is the `GpuBlockTextures` the terrain samples, and `Icons` maps each material to its albedo mip 0 uploaded through `RhiGuiTextureStore` as an `Rgba8Unorm` GUI texture. Everything uploads in one frame, and the renderer then registers a `HotbarHud` over the icons, which replaces the previous one by name. `HotbarHud` draws a block's `MaterialSides ?? MaterialTop` icon over uv (0, 0) to (1, 1), or the block's path as text when it has no icon.

The `ChunkMeshManager`'s UV resolver reads `Layers` from the current content on every call. The renderer swaps the whole record in one reference assignment, so a content reload changes the layers that later meshing uses without recreating the manager, and a meshing thread never sees half-swapped content. `ReloadContent` reloads, rebuilds, and uploads new content in a frame of its own, leaves the torch as it is, releases the previous `GpuBlockTextures` and icons through the device's release queue, and swaps the record. With an empty material registry it keeps the current content. `Game` re-marks every chunk after a reload, so the next frames remesh against the new layers.

`RhiGameRenderer.Render` skips the frame while the framebuffer has a zero width or height. Otherwise it runs in this order.

1. Set `ISwapchain.VSync` from `GraphicsSettings.VSync`.
2. Call `PipelineLibrary.ApplyPendingReplacements`, which swaps in the shaders the Debug hot reloader compiled since the last frame and does nothing when none are pending.
3. `BeginFrame`, then the pending avatar upload and `ImGuiRenderer.PrepareFrame`.
4. `AcquireNextImage`.
5. Build a new `RenderGraph` and import the swapchain image as "Swapchain" with the swapchain's size and format, `RenderTarget` usage, the initial state from `SwapchainImageStates`, and the final state `SwapchainImageStates.Presented`.
6. Read `HistogramExposure.ReadCompletedExposure()`, which is after `BeginFrame` and before this frame's exposure passes, and build the render context through `GameRenderContextBuilder` at the framebuffer size with that adapted exposure, with the atmosphere from the renderer's `PostProcessSettings`.
7. `SceneRenderer.AddPasses` with the context, the block texture array views, the world's loaded chunks, the torch as the only static mesh, the frame's delta time, the renderer's `PostProcessSettings`, and the swapchain image as the output in the swapchain format. This adds the scene passes in the order Scene renderer lists.
8. `ImGuiInputBridge.PrepareFrame`, `ImGui.NewFrame`, `HudManager.Draw`, and `ImGui.Render`. The HUD context carries the chunk mesh manager as `MeshManager`, the renderer's `PostProcessSettings` as `PostProcessing`, and the avatar.
9. Add the "ImGui" pass, which writes the swapchain image with `LoadOp.Load` and records `ImGuiRenderer.Render` with the frame's draw data.
10. `RenderGraphExecutor.Execute`, `EndFrame`, and `Present`.

The ImGui pass writes the imported swapchain image, so it always survives culling and draws over the output pass's tone-mapped scene. The compiler emits the render-target barrier between the two writes and the final barrier to `Present`.

`SwapchainImageStates.ResolveInitialState(image)` returns the state a frame imports its acquired swapchain image in, and records the image as used. The first use of an image starts in `Undefined`, so the compiler discards its contents. Every later use starts in `Present`. Both states start with no stages and no access, because Direct3D 12 rejects a barrier whose `LayoutBefore` is not `Undefined` when it pairs `NoAccess` with any stage. On Vulkan the `None` source stage becomes `ALL_COMMANDS`, which includes the image-acquired semaphore wait, so the first barrier still waits for the presentation engine to release the image. `SwapchainImageStates.Presented` is `Present` with no stages and no access.

`PendingChunkMeshes` is `GpuChunkMeshStore.PendingMeshes`. `PlaceTorch` adds a placement to the torch mesh through `GpuStaticMesh.Place`, and the terrain pass draws every placement from the next frame on. `Game` registers the torch's point light with the `LightingSystem`, so it reaches the light clusters through `RenderContext.Lighting.PointLights`.

`Resize` passes the size to `ISwapchain.Resize`. The swapchain image import takes the swapchain's size after `AcquireNextImage`, and the scene's transient color and depth targets take the camera's screen size. A new size changes their descriptors, so the transient pool creates targets at the new size and destroys the old ones after three idle frames.

`Dispose` stops the Debug hot reloader first, so no compile hands bytecode to the library afterward, then waits for the device to idle. It then disposes or releases, in order, the executor with its pooled transients, the chunk store, the sky visibility clipmap, the light clusters, the environment lighting, the shadow map, the TAA history, the histogram exposure, the torch mesh, the block content's texture arrays and icons, the pipeline library, the avatar, the ImGui renderer and input bridge, the ImGui context, the swapchain, and the device. Every release before the device's disposal goes through the release queue.

### GUI textures

HUDs draw images through `GuiTextureId`, and `RhiGuiTextureStore` in the client uploads an `RgbaImage` into one and releases it. It uploads through `TextureUploader`, wraps the sampled view's `BindlessIndex`, and releases the view and the texture through `IGpuDevice.Release`. It records into the command list in its `Commands` property, which the renderer sets for the duration of each frame, and throws `InvalidOperationException` when no frame is open. The renderer hands its store to `AvatarLoader`, which uploads the Steam avatar through it.

## Window and presentation

`Program.cs` resolves the backend candidates before it creates the one Silk.NET window, at 1920 by 1080 with the title SharpCraft, VSync off, and unlimited update and frame rates. The window uses `GraphicsAPI.DefaultVulkan` when Vulkan is among the candidates and `GraphicsAPI.None` otherwise, because Silk's GLFW window exposes `IVkSurface` only when it is created for Vulkan. Both settings create the window without a GL context, so Direct3D 12 presents to either one.

The native handles exist only once the window is initialized, so `Program.cs` calls `IWindow.Initialize` before creating the device. Initialization raises `Load`, which fires before `Game` subscribes to it, so `Game.Run` calls its load step itself when the window is already initialized. `IWindow.Run` then skips initialization because the window reports it is done.

`IPresentationSurface` is the RHI's seam over the window system. `SilkPresentationSurface` in the client implements it over the initialized Silk window.

- Direct3D 12 reads the `HWND` from `window.Native.Win32`. A window without one throws `PlatformNotSupportedException`.
- Vulkan takes the required instance extensions from `IVkSurface.GetRequiredExtensions` and creates the surface with `IVkSurface.Create` and no allocator, returning the `VkNonDispatchableHandle` value as the `VkSurfaceKHR`.

The surface is passed in `GpuDeviceOptions` because Vulkan must pick a queue family that can present to it. Headless test devices pass no surface.

`ImGuiInputBridge` feeds the RHI renderer's ImGui context. It subscribes to every keyboard and mouse of the window's input context and forwards key events (with the Ctrl, Shift, Alt, and Super modifier state), typed characters, mouse position, the left, right, and middle buttons, and both scroll axes. `ImGuiKeyMap` is the lookup from Silk keys to ImGui keys. Before each `ImGui.NewFrame`, `ImGuiInputBridge.PrepareFrame` sets the display size to the window size, the framebuffer scale to the framebuffer size over the window size, and the delta time, raised to at least 10 microseconds because ImGui rejects a zero delta.

| Concern | Direct3D 12 | Vulkan |
|---|---|---|
| Swapchain | `FLIP_DISCARD`, 3 buffers, `ALLOW_TEARING` when supported. | 3 images. `FIFO` with VSync, `MAILBOX` without, `IMMEDIATE` when mailbox is absent. |
| SDR format | `B8G8R8A8_UNORM`. The output pass encodes sRGB in the shader. | `B8G8R8A8_UNORM` with `SRGB_NONLINEAR`, encoded in the shader the same way. |
| HDR format (P9) | `R16G16B16A16_FLOAT` with scRGB (`RGB_FULL_G10_NONE_P709`), capabilities from `IDXGIOutput6`. | `R16G16B16A16_SFLOAT` with `EXTENDED_SRGB_LINEAR` when the surface offers it, otherwise `A2B10G10R10` with `HDR10_ST2084` and PQ encoding in the output pass. Peak luminance comes from the HDR settings, with `VK_EXT_hdr_metadata` when present. |
| Resize | `ResizeBuffers` after the queue idles. | Recreate on `VK_ERROR_OUT_OF_DATE_KHR` or `VK_SUBOPTIMAL_KHR` and on window resize. |
| Minimize | Rendering pauses while the client area is zero. | Same. |

## RHI

### Handles and descriptors

```csharp
public readonly record struct TextureHandle(uint Index, uint Generation);
public readonly record struct BufferHandle(uint Index, uint Generation);
public readonly record struct PipelineHandle(uint Index, uint Generation);
public readonly record struct BindlessIndex(uint Value);

public readonly record struct Extent2D(int Width, int Height);
public readonly record struct Rectangle(int X, int Y, int Width, int Height);
public readonly record struct Viewport(float X, float Y, float Width, float Height, float MinDepth, float MaxDepth);
public readonly record struct TextureRegion(int MipLevel, int X, int Y, int Width, int Height, int Layer = 0);
public readonly record struct SubresourceRange(int FirstMip, int MipCount, int FirstLayer = 0, int LayerCount = 1);
public readonly record struct UploadAllocation(BufferHandle Buffer, long Offset, int Size, BindlessIndex RawView, nint CpuAddress);

public sealed record TextureDesc(int Width, int Height, int MipLevels, Format Format, TextureUsage Usage, TextureDimension Dimension = TextureDimension.Texture2D, int ArrayLayers = 1);
public sealed record BufferDesc(long Size, int Stride, BufferUsage Usage, MemoryKind Memory);
public sealed record ShaderBytecode(byte[] Code, string EntryPoint);
public sealed record DepthTest(Format Format, DepthCompare Compare, bool Write, bool Clamp = false);
public sealed record GraphicsPipelineDesc(ShaderBytecode Vertex, ShaderBytecode Pixel, IReadOnlyList<Format> ColorFormats, CullMode Cull, BlendMode Blend, DepthTest? Depth = null);
public sealed record ComputePipelineDesc(ShaderBytecode Compute);
public sealed record TextureViewDesc(Format Format, int MostDetailedMip, int MipCount, TextureViewDimension Dimension = TextureViewDimension.Texture2D, int FirstLayer = 0, int LayerCount = 1);
public sealed record BufferViewDesc(BufferViewKind Kind, long Offset, long Size);
public sealed record SwapchainDesc(Extent2D Size, bool VSync);
public sealed record ColorAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, Vector4 ClearColor);
public sealed record DepthAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, float ClearDepth, bool ReadOnly, int Layer = 0);
public sealed record RenderingDesc(IReadOnlyList<ColorAttachment> Colors, Rectangle Area, DepthAttachment? Depth = null);
public sealed record GpuCapabilities(string AdapterName, GpuBackend Backend, bool IsSoftware, int MaxAnisotropy, double TimestampPeriodNanoseconds);
public sealed record GpuDeviceOptions(GpuAdapterKind Adapter, bool EnableValidation, IPresentationSurface? Surface);
public sealed record GpuTimestamps(ulong FrameNumber, IReadOnlyList<ulong> Ticks);
public readonly record struct QueryRange(int First, int Count);
public static class TimestampQueries { public const int Capacity = 256; }
```

| Enum | Members |
|---|---|
| `GpuBackend` | `D3D12`, `Vulkan` |
| `GpuAdapterKind` | `Hardware`, `Software` |
| `Format` | `Unknown`, `Rgba8Unorm`, `Rgba8UnormSrgb`, `Bgra8Unorm`, `Rgba16Float`, `R16Float`, `Rgba32Float`, `D32Float` |
| `TextureUsage` (flags) | `None`, `ShaderResource`, `UnorderedAccess`, `RenderTarget`, `CopySource`, `CopyDest`, `DepthStencil` |
| `TextureDimension` | `Texture2D`, `Cube` |
| `TextureViewDimension` | `Texture2D`, `Texture2DArray`, `Cube` |
| `BufferUsage` (flags) | `None`, `ShaderResource`, `UnorderedAccess`, `Index`, `CopySource`, `CopyDest` |
| `MemoryKind` | `DeviceLocal`, `Upload`, `Readback` |
| `IndexFormat` | `UInt16`, `UInt32` |
| `LoadOp` | `Load`, `Clear`, `DontCare` |
| `StoreOp` | `Store`, `DontCare` |
| `CullMode` | `None`, `Back` |
| `BlendMode` | `Opaque`, `AlphaBlend`, `Transmittance` |
| `DepthCompare` | `Greater`, `GreaterEqual` |
| `BufferViewKind` | `Structured`, `Raw` |
| `GpuDeviceUnavailableReason` | `NoAdapter`, `MissingCapabilities`, `CreationFailed` |

Handles are generation-checked through `HandlePool<T>`, so a released handle is rejected rather than aliasing a new resource. Graphics pipelines are described against formats, not render targets, draw triangle lists, and have no vertex input layout because all geometry is vertex-pulled from structured buffers. `Format` starts with the formats the current renderer uses and grows by need.

`UploadAllocation` exposes its mapped bytes through a `Span` property over `CpuAddress` and `Size`. `RawView` is a `ByteAddressBuffer` view of the whole upload ring, so a shader reads an allocation at `RawView` plus `Offset`.

`TextureCopy.RowPitch(format, width)` is the row width in bytes rounded up to `TextureCopy.RowPitchAlignment` (256). An upload allocation that a copy into a texture starts from is aligned to `TextureCopy.PlacementAlignment` (512), the Direct3D 12 texture placement alignment.

`D32Float` is the depth attachment format, and a `D32Float` texture is also sampled through the `ShadowCompare` sampler. `TextureDescValidator.Validate` runs at the start of `CreateTexture` on both backends. It throws `ArgumentOutOfRangeException` for `ArrayLayers` below 1, and `ArgumentException` for a texture with `DepthStencil` usage in any other format, a `Cube` that is not square or does not have `TextureDescValidator.CubeFaces` (6) layers, and `RenderTarget` usage with more than one layer, because only layer 0 gets a render-target view.

`R16Float` holds one 16-bit float channel. A `Texture2D<float4>` load of an `R16Float` view returns the value in red, 0 in green and blue, and 1 in alpha on both backends, and a render target clear writes the red channel of the clear color.

`BlendMode.Opaque` overwrites the attachment, `AlphaBlend` is straight alpha blending, and `Transmittance` computes the source plus the destination times the source alpha, for color and alpha alike. `D3D12Device` and `VulkanPipelineFactory` each map every mode to its blend factors in one switch, which throws `ArgumentOutOfRangeException` for a mode it does not know.

An array texture is a `Texture2D` with `ArrayLayers` above 1. A cube has six layers in face order +X, -X, +Y, -Y, +Z, -Z on both backends, so layer `i` of a cube is face `i` when it is written through a `Texture2DArray` view or copied with `TextureRegion.Layer`.

`TextureViewDescValidator.ValidateShaderResource` and `ValidateUnorderedAccess` run at the start of the texture overloads of `CreateShaderResourceView` and `CreateUnorderedAccessView` on both backends. They throw `ArgumentOutOfRangeException` when the mip range or the layer range lies outside the texture, and `ArgumentException` for any of these.

- A `Texture2D` view of a texture with more than one layer, or with a `LayerCount` other than 1. Direct3D 12 `TEXTURE2D` views carry no array slice, and a one-slice `TEXTURE2DARRAY` view would need `Texture2DArray` in HLSL while Vulkan's 2D view needs `Texture2D`, so the layers of an array or cube are read through `Texture2DArray` or `Cube` views on both backends.
- A `Cube` view of a texture that is not a `Cube`, or one whose `FirstLayer` is not 0 or whose `LayerCount` is not 6.
- An unordered-access view that is a `Cube` or whose `MipCount` is not 1. A cube is written one mip at a time through a `Texture2DArray` view over its six layers.

- A pipeline whose `Depth` is null has no depth attachment format and no depth testing. A rendering scope whose `Depth` is null binds no depth attachment.
- A graphics pipeline with an empty `ColorFormats` list is depth-only and renders into a scope with no color attachments.
- `DepthCompare` holds only the reversed-Z comparisons. A greater depth is nearer the camera, and depth clears to 0.
- A `DepthTest` with `Clamp` set clamps fragment depth to the viewport's depth range instead of clipping against the near and far planes, which keeps shadow casters behind the light's near plane in the shadow map.
- A `DepthAttachment` with `ReadOnly` set expects the texture in `TextureLayout.DepthStencilRead` and only depth-tests against it. The render graph sets it for `ReadDepth`.
- A `DepthAttachment` binds mip 0 of its `Layer`, and `BeginRendering` throws `ArgumentOutOfRangeException` for a layer outside the texture. A shadow pass renders each cascade into one layer of a `D32Float` array and samples the array through a `Texture2DArray` view.
- A `SubresourceRange` names layers as well as mips, and both backends transition only the layers it names. A barrier over a whole array or cube names every layer.

`GpuDiagnostics` counts validation errors with `Interlocked`, because driver callbacks arrive on other threads. `GpuDeviceUnavailableException` carries `Reason` and `MissingCapabilities`, and its message names both.

### Device, command list, swapchain

```csharp
public interface IGpuDevice : IDisposable
{
    GpuBackend Backend { get; }

    GpuCapabilities Capabilities { get; }

    GpuDiagnostics Diagnostics { get; }

    GpuTimestamps CompletedTimestamps { get; }

    TextureHandle CreateTexture(TextureDesc desc, string debugName);

    BufferHandle CreateBuffer(BufferDesc desc, string debugName);

    PipelineHandle CreateGraphicsPipeline(GraphicsPipelineDesc desc, string debugName);

    PipelineHandle CreateComputePipeline(ComputePipelineDesc desc, string debugName);

    BindlessIndex CreateShaderResourceView(TextureHandle texture, TextureViewDesc view);

    BindlessIndex CreateUnorderedAccessView(TextureHandle texture, TextureViewDesc view);

    BindlessIndex CreateShaderResourceView(BufferHandle buffer, BufferViewDesc view);

    BindlessIndex CreateUnorderedAccessView(BufferHandle buffer, BufferViewDesc view);

    void Release(TextureHandle texture);

    void Release(BufferHandle buffer);

    void Release(BindlessIndex view);

    void Release(PipelineHandle pipeline);

    Span<byte> MapBuffer(BufferHandle buffer);

    ISwapchain CreateSwapchain(SwapchainDesc desc);

    ICommandList BeginFrame();

    void EndFrame(ICommandList commands);

    UploadAllocation AllocateUpload(int size, int alignment);

    long MeasureUploadSpace(int alignment);

    void WaitIdle();
}
```

```csharp
public interface ICommandList
{
    ulong FrameNumber { get; }

    void Barrier(ReadOnlySpan<GlobalBarrier> global, ReadOnlySpan<BufferBarrier> buffers, ReadOnlySpan<TextureBarrier> textures);

    void BeginRendering(RenderingDesc rendering);

    void EndRendering();

    void SetViewport(Viewport viewport);

    void SetScissor(Rectangle scissor);

    void SetPipeline(PipelineHandle pipeline);

    void PushConstants<T>(in T constants) where T : unmanaged;

    void SetConstantBuffer(UploadAllocation constants);

    void SetIndexBuffer(BufferHandle buffer, IndexFormat format, long offset);

    void Draw(int vertexCount, int instanceCount, int firstVertex, int firstInstance);

    void DrawIndexed(int indexCount, int instanceCount, int firstIndex, int vertexOffset, int firstInstance);

    void Dispatch(int groupsX, int groupsY, int groupsZ);

    void CopyBuffer(BufferHandle source, long sourceOffset, BufferHandle destination, long destinationOffset, long size);

    void CopyBufferToTexture(UploadAllocation source, TextureHandle destination, TextureRegion region);

    void CopyTextureToBuffer(TextureHandle source, TextureRegion region, BufferHandle destination);

    void BeginEvent(string name);

    void EndEvent();

    void WriteTimestamp(int index);
}
```

```csharp
public interface ISwapchain : IDisposable
{
    Format Format { get; }

    Extent2D Size { get; }

    bool VSync { get; set; }

    TextureHandle AcquireNextImage();

    void Present();

    void Resize(Extent2D size);
}
```

```csharp
public interface IPresentationSurface
{
    nint Win32Handle { get; }

    IReadOnlyList<string> VulkanInstanceExtensions { get; }

    ulong CreateVulkanSurface(nint instance);
}
```

`AcquireNextImage` returns the back buffer's `TextureHandle`. Vulkan's acquire and present semaphores stay inside the Vulkan swapchain.

`CopyTextureToBuffer` writes the region from offset 0, and the CPU reads the readback buffer once the frame's fence has passed. `MapBuffer` serves `Upload` and `Readback` buffers.

`Release(PipelineHandle)` invalidates the handle at once and destroys the native pipeline through the `ReleaseQueue` at the next fence value, as the texture and buffer overloads do. A pipeline bound before its release keeps drawing in that frame, and any later use of the handle throws `StaleHandleException`.

### Timestamps

- `ICommandList.FrameNumber` is the fence value that the frame's `EndFrame` signals. It increases by 1 per frame on both backends. On Direct3D 12, `WaitIdle` also signals a fence value, so the first frame after a `WaitIdle` skips one number.
- `ICommandList.WriteTimestamp(index)` writes the GPU timestamp at the bottom of the pipe into the frame's slot `index`, and throws `ArgumentOutOfRangeException` for an index outside [0, `TimestampQueries.Capacity`). A frame writes each slot at most once, because Vulkan requires a query to be reset before it is written again.
- `IGpuDevice.CompletedTimestamps` holds the ticks of the frame that the latest `BeginFrame` waited for, which is the frame two back. `BeginFrame` publishes them after its fence wait. `Ticks` always has `Capacity` entries, with 0 for every slot that frame did not write, and `FrameNumber` is that frame's number. Before any frame has completed it holds `FrameNumber` 0 and `Capacity` zeros. A tick converts to nanoseconds through `GpuCapabilities.TimestampPeriodNanoseconds`.
- Each of the two frame slots owns its own queries, so a frame's ticks stay readable until the slot records its next frame.

`TimestampWrites` is the pure bookkeeping each backend shares. `Add` validates the index and is what makes `WriteTimestamp` throw. `FindRuns` returns the written slots as ascending contiguous `QueryRange` runs, which is what each backend resolves or reads, so unwritten queries are never read back. `Collect(values, validBits)` returns `Capacity` ticks from raw values indexed by slot, masked to the low `validBits` bits, with 0 at every unwritten slot. `Clear` runs when the slot's ticks are published.

Commands added by later phases (`DrawIndexedIndirectCount` and `DispatchIndirect` in P10, ray tracing in P12) join `ICommandList` when their phase needs them.

### Frame lifecycle and memory

- `BeginFrame` waits on the fence value of the frame two frames back, resets that frame's command allocator and upload ring, and retires the release queue up to the completed fence value.
- `Release` never destroys immediately. It enqueues the resource with the current fence value, and the `ReleaseQueue` frees it once the GPU has passed that value. `Release(BindlessIndex)` returns the descriptor to the `DescriptorAllocator` through the same queue, so a heap index is never reused while an in-flight frame can still read it.
- Both backends use one graphics queue. Direct3D 12 uses an `ID3D12Fence` and Vulkan uses a timeline semaphore, so fence values mean the same thing on both.
- Each frame owns a 64 MB slice of a persistently mapped upload ring of two slices. `UploadRing` is pure logic that hands out aligned offsets, wraps, and refuses to overwrite a slice whose fence has not completed.
- Direct3D 12 uses committed resources. Vulkan uses VMA. Transient aliasing and placed resources wait until a profile asks for them.

`HandlePool<T>`, `DescriptorAllocator`, `UploadRing`, `ReleaseQueue<T>`, `TimestampWrites`, `TextureDescValidator`, `TextureViewDescValidator`, and `RendererSelection` are the pure pieces, each developed red-first.

```csharp
public readonly record struct PoolSlot(uint Index, uint Generation);

public sealed class HandlePool<T>
{
    public PoolSlot Add(T item);
    public T Get(PoolSlot slot);
    public T Remove(PoolSlot slot);
}

public sealed class DescriptorAllocator(int capacity)
{
    public BindlessIndex Allocate();
    public void Free(BindlessIndex index);
}

public sealed class UploadRing(long sliceSize, int sliceCount)
{
    public void BeginFrame(ulong signalValue, ulong completedValue);
    public long Allocate(int size, int alignment);
}

public sealed class ReleaseQueue<T>
{
    public void Enqueue(T item, ulong fenceValue);
    public IReadOnlyList<T> Retire(ulong completedFenceValue);
}
```

Each device keeps one `HandlePool` per resource kind and converts a slot to its typed handle with `new TextureHandle(slot.Index, slot.Generation)`. Generations start at 1, so a default handle is never valid. `Remove` frees the index and advances its generation, and `Add` reuses freed indices, most recently freed first, before growing. `Get` or `Remove` with a stale generation or an index never handed out throws `StaleHandleException`, which carries the slot's `Index` and `Generation`.

The resource heap's `DescriptorAllocator` has 262,144 entries. `Allocate` reuses freed indices, most recently freed first, before untouched ones, and throws `DescriptorHeapExhaustedException` carrying `Capacity` once every index is taken. `Free` of an index that is not allocated throws `InvalidOperationException`.

`UploadRing.BeginFrame(signalValue, completedValue)` advances to the next slice, and the first call enters slice 0. It throws `UploadSlicePendingException`, carrying `Slice` and `PendingFenceValue`, when the fence value recorded for that slice is greater than `completedValue`, and leaves the ring on its current slice. Otherwise it records `signalValue` for the slice and resets the slice's cursor. `Allocate` returns an absolute offset into the ring, the slice index times the slice size plus the cursor rounded up to `alignment`. It throws `InvalidOperationException` before the first `BeginFrame`, `ArgumentException` for an alignment that is not a power of two, and `UploadRingExhaustedException`, carrying `Requested` and `Available`, when the slice lacks room. `MeasureSpace(alignment)` returns the bytes left in the slice after the cursor is rounded up to `alignment`, or 0 when the rounded cursor passes the slice end, and `IGpuDevice.MeasureUploadSpace` returns it for the device's ring.

Each device owns one `ReleaseQueue`. `Retire(completedFenceValue)` removes and returns, in enqueue order, every item whose fence value is less than or equal to `completedFenceValue`.

### Direct3D 12 backend

`D3D12Device` in `SharpCraft.Engine.Rhi.D3D12` is the only public type of the backend. Everything else in the project is internal.

**Runtime loading.** `Create` gets `ID3D12SDKConfiguration1` through `D3D12GetInterface` and calls `CreateDeviceFactory(619, ".\\D3D12\\")`, a path relative to the executable. The factory carries `DISALLOW_STORING_NEW_DEVICE_AS_SINGLETON`, so every `Create` returns an independent device and the GPU tests can hold several at once. When the configuration interface or the factory is unavailable, the device logs a warning and creates the device through the inbox `D3D12CreateDevice`. The backend's project file copies `D3D12Core.dll` and `d3d12SDKLayers.dll` from the package's `build/native/bin/x64` folder as `Content` into `D3D12\`, and MSBuild carries that content into the output of every project that references the backend, which includes the client and both test projects.

**Adapter and capabilities.** The DXGI factory is created without the DXGI debug flag, because that flag fails on machines without the Graphics Tools feature. `Hardware` takes the first adapter from `EnumAdapterByGpuPreference(HIGH_PERFORMANCE)` that lacks `DXGI_ADAPTER_FLAG_SOFTWARE`, and `Software` takes `EnumWarpAdapter`. The device is created at feature level 11_0 and then checked, so an adapter that falls short reports every missing item instead of a bare creation failure. `D3D12Requirements.FindMissing` is the pure check behind `MissingCapabilities`, and the exception lists the `D3D12Requirement` names `FeatureLevel12_0`, `ShaderModel6_6`, `ResourceBindingTier3`, and `EnhancedBarriers`. A failing native call, which Vortice raises as `SharpGenException`, is logged and thrown as `CreationFailed` with that exception as the inner exception. Every other exception propagates unchanged. The timestamp period is one second divided by the direct queue's timestamp frequency.

**Validation.** With `EnableValidation`, the debug layer is enabled through the device factory's `ID3D12Debug` configuration interface, or through `D3D12GetDebugInterface` on the inbox runtime. When the layer is missing, the device logs a warning and continues. An `ID3D12InfoQueue1` callback logs corruption and error messages at `Error` and counts them in `GpuDiagnostics`, logs warnings at `Warning`, and logs everything else at `Debug`. A storage filter denies `CLEARRENDERTARGETVIEW_MISMATCHINGCLEARVALUE`, because render targets are created without an optimized clear value and every color clear would otherwise log a warning. Depth textures are created with an optimized clear value of `D32_FLOAT` at depth 0, the reversed-Z far plane, so a depth clear to any other value still logs its mismatch warning. Every queue, fence, allocator, list, heap, resource, pipeline, and swapchain buffer gets a debug name.

**Heaps and root signature.**

| Object | Contents |
|---|---|
| Resource heap | Shader-visible CBV/SRV/UAV heap of 262,144 descriptors, indexed by `DescriptorAllocator`. |
| Sampler heap | Shader-visible heap of exactly the six `SamplerSlot` entries. `ShadowCompare` uses `COMPARISON_MIN_MAG_LINEAR_MIP_POINT`. Every sampler has an LOD range of 0 to `FLT_MAX`. |
| RTV heap | Non-shader-visible heap of 1,024 descriptors with its own `DescriptorAllocator`, for render-target textures and swapchain buffers. |
| DSV heap | Non-shader-visible heap of 1,024 descriptors with its own `DescriptorAllocator`. Each layer of a depth-attachment texture takes two, a writable view and a `READ_ONLY_DEPTH` view. |
| Timestamp query heaps | One `D3D12_QUERY_HEAP_TYPE_TIMESTAMP` heap of `TimestampQueries.Capacity` queries per frame slot, with a `Readback` buffer of `Capacity` 8-byte ticks. |
| Root signature | Version 1.1 with `CBV_SRV_UAV_HEAP_DIRECTLY_INDEXED` and `SAMPLER_HEAP_DIRECTLY_INDEXED`. Parameter 0 is 16 root constants at `b0, space0`. Parameter 1 is a root CBV at `b1, space0` with `DATA_STATIC_WHILE_SET_AT_EXECUTE`. No static samplers and no input assembler. |

Graphics pipelines draw triangle lists with no input layout. A pipeline with a depth test enables depth, sets `GREATER` or `GREATER_EQUAL`, writes depth with `D3D12_DEPTH_WRITE_MASK_ALL` when `Write` is set and `ZERO` otherwise, and sets `DSVFormat` to `D32_FLOAT`. Without a depth test, depth is disabled and `DSVFormat` is `UNKNOWN`. `DepthClipEnable` is the negation of `DepthTest.Clamp`, and Direct3D 12 always clamps depth to the viewport range, so a clamped pipeline stores out-of-range depth at the range's end. An empty `ColorFormats` list gives a depth-only pipeline with no render targets, and the debug layer's warning that the pixel shader writes an unbound target is expected for it. `CullMode.Back` is `D3D12_CULL_MODE_BACK` with clockwise front faces. `BlendMode.AlphaBlend` blends color with `SRC_ALPHA` and `INV_SRC_ALPHA` and alpha with `ONE` and `INV_SRC_ALPHA`. `BlendMode.Transmittance` blends both with `ONE` and `SRC_ALPHA`.

**Resources.** Every resource is committed through `ID3D12Device10::CreateCommittedResource3`. Textures start in the `COMMON` layout, which is also `PRESENT`, and buffers start `UNDEFINED`. A texture's `DepthOrArraySize` is its `ArrayLayers`, and a cube is a six-layer array with no flag of its own. A texture with `DepthStencil` usage gets `ALLOW_DEPTH_STENCIL` and, for each layer, a writable and a `READ_ONLY_DEPTH` `D32_FLOAT` DSV with `TEXTURE2DARRAY` dimension over that one slice of mip 0, and frees them when its release retires. `D3D12Formats.ToResource` creates such a texture as `R32_TYPELESS`, so the same resource takes the DSVs and `R32_FLOAT` SRVs, and a `D32Float` array samples as an `R32_FLOAT` `TEXTURE2DARRAY` SRV. `D3D12TextureViews` maps `TextureViewDimension` to the SRV dimensions `TEXTURE2D`, `TEXTURE2DARRAY`, and `TEXTURECUBE` and the UAV dimensions `TEXTURE2D` and `TEXTURE2DARRAY`, with `FirstArraySlice` and `ArraySize` from the view's layers. A `D32Float` texture without `DepthStencil` usage is an `R32_FLOAT` resource. Copy footprints for both use `R32_FLOAT`, and a copy out of a depth-attachment texture covers the whole subresource, because Direct3D 12 does not allow partial copies of depth-stencil resources. Depth textures start in `COMMON` like every other texture, and their first barrier comes from `Undefined` with `Discard`, which initializes the depth compression metadata. Upload and readback buffers stay mapped for their lifetime. A texture with `TextureUsage.RenderTarget` gets its RTV at creation. A buffer's `CreateShaderResourceView` writes an SRV, which shaders load as `StructuredBuffer` or `ByteAddressBuffer`, and its `CreateUnorderedAccessView` writes a UAV, which shaders load as `RWStructuredBuffer` or `RWByteAddressBuffer`. A UAV needs a buffer created with `BufferUsage.UnorderedAccess`, and such a buffer can also carry SRVs. A raw view uses `R32_TYPELESS` elements, and a structured view throws `ArgumentException` for a buffer created with a zero stride. The upload ring is one 128 MB upload buffer of two 64 MB slices, created with `ShaderResource` and `Index` usage, and its raw SRV is `UploadAllocation.RawView`.

**Frames and fences.** The direct queue signals one `ID3D12Fence` with strictly increasing values.

- `Release` enqueues the resource or descriptor at the value the next signal will carry.
- `BeginFrame` waits for the fence value that the frame two back signaled, retires the release queue up to the completed value, enters the frame's upload slice, resets the frame's allocator and the list, and binds the two heaps and then the root signature for graphics and compute. The heaps go first because directly indexed heaps require it.
- `BeginFrame` also publishes the frame slot's resolved timestamps after its fence wait.
- `EndFrame` records one `ResolveQueryData` per written timestamp run into the slot's readback buffer at the run's slot times 8, closes the list, executes it, and signals the next value.
- `WaitIdle` signals a new value and waits for it, which also covers the present operations queued after the last frame's signal. It throws `InvalidOperationException` while a frame is recording, so fence values always follow submission order. Swapchain resize and disposal call it, so they also run between frames.
- `DXGI_ERROR_DEVICE_REMOVED`, `DEVICE_RESET`, or `DEVICE_HUNG` from submission, a fence wait, `Present`, or `ResizeBuffers` logs `GetDeviceRemovedReason` at `Critical` and rethrows.

**Command list.** The list is an `ID3D12GraphicsCommandList7`. `Barrier` records one `Barrier` call with a group for each non-empty span, a texture barrier sets `FirstArraySlice` and `NumArraySlices` from its range's layers, and a buffer barrier always covers the whole buffer. `BeginRendering` binds the attachments' RTVs and the DSV of the depth attachment's layer, the read-only one when `ReadOnly` is set, clears each attachment whose load operation is `Clear` (depth through `ClearDepthStencilView`), and sets the viewport and scissor to the render area. A depth attachment without `DepthStencil` usage throws `InvalidOperationException`. `EndRendering` records nothing, and `StoreOp` and `LoadOp.DontCare` have no Direct3D 12 effect. `SetPipeline` sets the triangle-list topology for graphics pipelines and decides whether `PushConstants` and `SetConstantBuffer` write the graphics or the compute root arguments. `PushConstants` pads the struct to whole dwords and throws `ArgumentException` above 64 bytes. Copies between buffers and textures use placed footprints at `TextureCopy.RowPitch` and address subresource `MipLevel + Layer * MipLevels`. `BeginEvent` and `EndEvent` write PIX-compatible markers. `WriteTimestamp` records `EndQuery` with `D3D12_QUERY_TYPE_TIMESTAMP`, which writes at the bottom of the pipe. Timestamps carry all 64 bits.

**Swapchain.**

| Behavior | Direct3D 12 |
|---|---|
| Creation | `CreateSwapChainForHwnd` on `IPresentationSurface.Win32Handle`, three `B8G8R8A8_UNORM` buffers, `FLIP_DISCARD`, `ALLOW_TEARING` when `IDXGIFactory5` reports tearing support. A device created without a surface throws `InvalidOperationException`. |
| Back buffers | Registered as `TextureHandle`s with `RenderTarget` and `CopySource` usage and an RTV each. `AcquireNextImage` returns the handle at `CurrentBackBufferIndex`. |
| Present | Sync interval 1 with VSync. Sync interval 0 with `ALLOW_TEARING`, when supported, without it. |
| Resize | Waits idle, destroys the buffer handles, calls `ResizeBuffers`, and registers the new buffers. A zero width or height records the size and skips `ResizeBuffers` until a non-zero size arrives. |

### Barriers

The RHI expresses barriers in synchronization, access, and layout terms, which map 1:1 onto Direct3D 12 enhanced barriers and Vulkan synchronization2. The mapping tables are plain lookups and carry no tests of their own. The graph compiler's barrier derivation is where barrier behavior is tested.

A texture barrier with `SyncBefore` `None` is the first use of a texture in a command list, such as a pooled transient that the previous frame still reads. Direct3D 12 finishes the work of earlier `ExecuteCommandLists` calls before a barrier with `SYNC_NONE` runs, so the barrier keeps `NONE`. Vulkan gives no such order between two `vkQueueSubmit2` batches, and the device keeps two frames in flight, so the Vulkan backend records `ALL_COMMANDS_BIT` as the source stage of these barriers. The layout transition and the clear that follows then wait for every earlier submission.

| RHI `BarrierSync` | Direct3D 12 `D3D12_BARRIER_SYNC_` | Vulkan `VK_PIPELINE_STAGE_2_` |
|---|---|---|
| `None` | `NONE` | `NONE` |
| `IndexInput` | `INDEX_INPUT` | `INDEX_INPUT_BIT` |
| `VertexShading` | `VERTEX_SHADING` | `VERTEX_SHADER_BIT` |
| `PixelShading` | `PIXEL_SHADING` | `FRAGMENT_SHADER_BIT` |
| `DepthStencil` | `DEPTH_STENCIL` | `EARLY_FRAGMENT_TESTS_BIT` and `LATE_FRAGMENT_TESTS_BIT` |
| `RenderTarget` | `RENDER_TARGET` | `COLOR_ATTACHMENT_OUTPUT_BIT` |
| `ComputeShading` | `COMPUTE_SHADING` | `COMPUTE_SHADER_BIT` |
| `Copy` | `COPY` | `COPY_BIT` |
| `ExecuteIndirect` | `EXECUTE_INDIRECT` | `DRAW_INDIRECT_BIT` |
| `All` | `ALL` | `ALL_COMMANDS_BIT` |

| RHI `BarrierAccess` | Direct3D 12 `D3D12_BARRIER_ACCESS_` | Vulkan `VK_ACCESS_2_` |
|---|---|---|
| `NoAccess` | `NO_ACCESS` | `NONE` |
| `ConstantBuffer` | `CONSTANT_BUFFER` | `UNIFORM_READ_BIT` |
| `IndexBuffer` | `INDEX_BUFFER` | `INDEX_READ_BIT` |
| `ShaderResource` | `SHADER_RESOURCE` | `SHADER_SAMPLED_READ_BIT` and `SHADER_STORAGE_READ_BIT` |
| `UnorderedAccess` | `UNORDERED_ACCESS` | `SHADER_STORAGE_READ_BIT` and `SHADER_STORAGE_WRITE_BIT` |
| `RenderTarget` | `RENDER_TARGET` | `COLOR_ATTACHMENT_READ_BIT` and `COLOR_ATTACHMENT_WRITE_BIT` |
| `DepthStencilRead` | `DEPTH_STENCIL_READ` | `DEPTH_STENCIL_ATTACHMENT_READ_BIT` |
| `DepthStencilWrite` | `DEPTH_STENCIL_WRITE` | `DEPTH_STENCIL_ATTACHMENT_READ_BIT` and `DEPTH_STENCIL_ATTACHMENT_WRITE_BIT` |
| `CopySource` | `COPY_SOURCE` | `TRANSFER_READ_BIT` |
| `CopyDest` | `COPY_DEST` | `TRANSFER_WRITE_BIT` |
| `IndirectArgument` | `INDIRECT_ARGUMENT` | `INDIRECT_COMMAND_READ_BIT` |

| RHI `TextureLayout` | Direct3D 12 `D3D12_BARRIER_LAYOUT_` | Vulkan `VK_IMAGE_LAYOUT_` |
|---|---|---|
| `Undefined` | `UNDEFINED` | `UNDEFINED` |
| `Present` | `PRESENT` | `PRESENT_SRC_KHR` |
| `RenderTarget` | `RENDER_TARGET` | `COLOR_ATTACHMENT_OPTIMAL` |
| `DepthStencilWrite` | `DEPTH_STENCIL_WRITE` | `DEPTH_ATTACHMENT_OPTIMAL` |
| `DepthStencilRead` | `DEPTH_STENCIL_READ` | `DEPTH_READ_ONLY_OPTIMAL` |
| `ShaderResource` | `SHADER_RESOURCE` | `SHADER_READ_ONLY_OPTIMAL` |
| `UnorderedAccess` | `UNORDERED_ACCESS` | `GENERAL` |
| `CopySource` | `COPY_SOURCE` | `TRANSFER_SRC_OPTIMAL` |
| `CopyDest` | `COPY_DEST` | `TRANSFER_DST_OPTIMAL` |

`TextureBarrier.Discard` maps to `D3D12_TEXTURE_BARRIER_FLAG_DISCARD` and to an `UNDEFINED` old layout on Vulkan. Depth uses `D32_FLOAT` with no stencil, so Vulkan uses the separate depth layouts.

### Vulkan backend

`VulkanDevice` in `SharpCraft.Engine.Rhi.Vulkan` is the only public type of the project. Everything else is internal, and `SharpCraft.Engine.Rhi.Tests` sees it through `InternalsVisibleTo`.

**Instance and validation.** The instance targets Vulkan 1.3 and enables the surface's `VulkanInstanceExtensions` when a surface is given. With `EnableValidation` set and `VK_LAYER_KHRONOS_validation` reported by the loader, the instance enables the layer and `VK_EXT_debug_utils`, and a messenger for warnings and errors routes each message to `[LoggerMessage]` methods in `VulkanDevice.Logging.cs`. Errors also call `GpuDiagnostics.RecordValidationError`. The messenger reaches the device through a `GCHandle` passed as its user data. Without the layer the device logs one warning and runs with neither the layer nor debug utils. With debug utils enabled, every image, buffer, pipeline, and the timeline semaphore get names through `vkSetDebugUtilsObjectNameEXT`, and `BeginEvent` and `EndEvent` record debug utils labels. Otherwise both are no-ops.

**Physical device.** `PhysicalDeviceRanking.Select(types, adapter)` is pure and unit tested. `Hardware` takes the first discrete device, then the first integrated device, then the first CPU device when nothing else exists. `Software` takes the first CPU device. No match throws `GpuDeviceUnavailableException` with `NoAdapter`. The chosen device is then checked against the required capabilities, which are the list in Capabilities plus `shaderStorageImageReadWithoutFormat` and `shaderStorageImageWriteWithoutFormat`, because DXC emits heap-loaded `RWTexture2D` images with an unknown format, and a nonzero `timestampValidBits` on the chosen queue family. `VK_KHR_swapchain` and a queue that can present are required only when a surface is given. Every missing item is collected into one `MissingCapabilities` exception, and a failing Vulkan call during creation is logged with its `VkResult` and thrown as `CreationFailed` with the `VulkanResultException` as the inner exception. The device uses one queue from the first family with graphics and compute that can present to the surface.

**Memory.** VMA backs every image and buffer. `Upload` buffers are host-coherent, sequential-write, and persistently mapped. `Readback` buffers are host-coherent, random-access, and persistently mapped. `MapBuffer` returns the persistent mapping and throws `InvalidOperationException` for a device-local buffer.

**Descriptor layouts.** `VulkanBindingModel` owns the layouts in the Binding model table below.

| Set | Binding | Contents | Flags |
|---|---|---|---|
| 0 | 0 | 262,144 `MUTABLE_EXT` descriptors over `SAMPLED_IMAGE`, `STORAGE_IMAGE`, and `STORAGE_BUFFER` | `PARTIALLY_BOUND`, `UPDATE_AFTER_BIND` |
| 0 | 1 | The six `SamplerSlot` samplers as immutable samplers | none |
| 1 | 0 | One `UNIFORM_BUFFER_DYNAMIC` over the upload ring, 64 KB from the dynamic offset, capped at `maxUniformBufferRange` | none |

Set 0's layout and the shared descriptor pool are created update-after-bind. One pipeline layout holds both sets and a 64-byte push-constant range for all stages, and every pipeline uses it. `CreateShaderResourceView` writes a sampled image in `SHADER_READ_ONLY_OPTIMAL`, `CreateUnorderedAccessView` a storage image in `GENERAL`, and both buffer view methods a storage buffer range, each at the index `DescriptorAllocator` returns, so an index names the same slot as on Direct3D 12. `AnisotropicWrap` uses 16x anisotropy capped at the device limit, and `ShadowCompare` uses point mip filtering.

**Pipelines.** Graphics pipelines have no vertex input, draw triangle lists, take `ColorFormats` through `VkPipelineRenderingCreateInfo`, and set viewport and scissor dynamically. `AlphaBlend` is `SRC_ALPHA, ONE_MINUS_SRC_ALPHA` for color and `ONE, ONE_MINUS_SRC_ALPHA` for alpha, and `Transmittance` is `ONE, SRC_ALPHA` for both. The front face is `VK_FRONT_FACE_CLOCKWISE`, because the negative-height viewport puts framebuffer coordinates in the same top-left orientation as Direct3D, so a triangle that is clockwise on screen is front-facing on both backends. A pipeline with a depth test sets `VkPipelineDepthStencilStateCreateInfo` with depth testing on, `COMPARE_OP_GREATER` or `COMPARE_OP_GREATER_OR_EQUAL`, and `depthWriteEnable` from `Write`, and sets `depthAttachmentFormat` to `VK_FORMAT_D32_SFLOAT`. Without one, the state disables depth testing and the format is `UNDEFINED`. `depthClampEnable` is `DepthTest.Clamp`. An empty `ColorFormats` list gives a depth-only pipeline with no color attachments. The device tracks live pipelines by handle, so disposal destroys only pipelines that were never released.

**Command list.** `BeginRendering` sets the viewport and scissor to the render area, as on Direct3D 12. `SetViewport` sets `y + height` as the origin and a negative height. `PushConstants` pads the struct with zeros to whole dwords, as Vulkan requires a size that is a multiple of 4, and throws `ArgumentException` above 64 bytes. `SetConstantBuffer` rebinds set 1 for graphics and compute with the allocation's offset as the dynamic offset. Copies between buffers and textures set `bufferRowLength` to `TextureCopy.RowPitch` divided by the texel size. Copies set `imageSubresource.baseArrayLayer` to the region's `Layer`, and texture barriers set `baseArrayLayer` and `layerCount` from the range's layers. `D32Float` is `VK_FORMAT_D32_SFLOAT`, and its views, barriers, and copies address the depth aspect while every other format addresses the color aspect. Images take `arrayLayers` from `ArrayLayers`, and a `Cube` adds `VK_IMAGE_CREATE_CUBE_COMPATIBLE_BIT`. Sampled views use the view types `2D`, `2D_ARRAY`, and `CUBE`, and storage views `2D` and `2D_ARRAY`, over the view's mips and layers. Render-target textures carry a mip 0 image view on the color aspect that `BeginRendering` attaches, and `DepthStencil` usage adds `DEPTH_STENCIL_ATTACHMENT` to the image and a 2D attachment view of mip 0 on the depth aspect for each layer. `BeginRendering` fills `pDepthAttachment` with the view of the attachment's layer, the load operation, and the clear depth. A writable attachment is in `DEPTH_ATTACHMENT_OPTIMAL` with its store operation. A read-only attachment is in `DEPTH_READ_ONLY_OPTIMAL` with `VK_ATTACHMENT_STORE_OP_NONE`, matching the layout the graph's `DepthStencilRead` barrier leaves it in. `WriteTimestamp` records `vkCmdWriteTimestamp2` with `VK_PIPELINE_STAGE_2_BOTTOM_OF_PIPE_BIT`.

**Frames and the timeline.** One timeline semaphore is the frame fence, and frame N signals value N. Each of the two frame slots owns a command pool with one command buffer. The upload ring is one persistently mapped buffer of two 64 MB slices plus 64 KB of padding, so the constant buffer descriptor's range never runs past the end. It is usable as an index, storage, and uniform buffer and as a copy source, and its `RawView` covers the two slices. Each frame slot also owns a `VK_QUERY_TYPE_TIMESTAMP` pool of `TimestampQueries.Capacity` queries. `BeginFrame` waits for the value two frames back, resets the slot's command pool, calls `UploadRing.BeginFrame`, and runs every retired `ReleaseQueue` entry (destroying objects and freeing descriptors). It then reads each written timestamp run of the slot with `vkGetQueryPoolResults` using `VK_QUERY_RESULT_64_BIT` and no wait flag, masks the ticks to the queue family's `timestampValidBits`, and publishes them. Last, it begins the command buffer, records `vkCmdResetQueryPool` over the slot's whole query pool, and binds both sets for graphics and compute. The timestamp period is `VkPhysicalDeviceLimits::timestampPeriod`. `Release` removes the handle at once and queues the destruction at the value of the next submission. `EndFrame` records a global barrier from every command's memory writes to host reads, so a `Readback` buffer holds the frame's copies once the timeline passes its value, and then submits with `vkQueueSubmit2`. `VK_ERROR_DEVICE_LOST` from any frame, wait, acquire, or present call logs a critical message and throws.

**Swapchain.** `VulkanSwapchain` creates its swapchain on the device's surface with `B8G8R8A8_UNORM`, `SRGB_NONLINEAR`, three images clamped to the surface's image count limits, color attachment and transfer source usage masked by the surface's supported usage, the surface's current extent, and the present mode from `PresentModeSelection.Select(vsync, available)`, which is pure and unit tested. VSync takes `FIFO`. Without VSync it takes `MAILBOX` when offered, then `IMMEDIATE`, then `FIFO`. Each image becomes a `TextureHandle` with an attachment view, and new images are transitioned to `PRESENT_SRC_KHR` before first use, so every acquired image is in the `Present` layout on both backends. Each frame slot owns an image-acquired semaphore and each image owns a render-finished semaphore. `AcquireNextImage` hands both to the device, and the next `EndFrame` waits on the first and signals the second along with the timeline value. `AcquireNextImage` recreates and retries once on `VK_ERROR_OUT_OF_DATE_KHR`. `Present` recreates on `VK_ERROR_OUT_OF_DATE_KHR` or `VK_SUBOPTIMAL_KHR`. Setting `VSync` or calling `Resize` recreates the swapchain after the device idles. A zero size, requested or reported by the surface, records the size and skips recreation until a non-zero size arrives.

### Binding model

Both backends expose exactly one binding model, and every shader uses it.

| Slot | HLSL | Direct3D 12 | Vulkan |
|---|---|---|---|
| Pass constants, at most 16 dwords | `register(b0, space0)` with `[[vk::push_constant]]` | 16 root constants, root parameter 0 | 64-byte push-constant range, all stages |
| Constant buffer, normally the frame constants | `register(b1, space0)` with `[[vk::binding(0, 1)]]` | Root CBV, root parameter 1, pointing into the upload ring | Set 1, binding 0, `UNIFORM_BUFFER_DYNAMIC` with the ring offset as the dynamic offset |
| Resource heap | `ResourceDescriptorHeap[i]` | Shader-visible CBV/SRV/UAV heap, `CBV_SRV_UAV_HEAP_DIRECTLY_INDEXED` | Set 0, binding 0, `MUTABLE_EXT` over sampled image, storage image, and storage buffer, `PARTIALLY_BOUND` and `UPDATE_AFTER_BIND` |
| Sampler heap | `SamplerDescriptorHeap[i]` | Shader-visible sampler heap, `SAMPLER_HEAP_DIRECTLY_INDEXED` | Set 0, binding 1, `SAMPLER` |

- One root signature serves every graphics and compute pipeline on Direct3D 12. One pipeline layout with two sets serves every pipeline on Vulkan.
- The resource heap holds 262,144 descriptors on both backends. `DescriptorAllocator` hands out indices from a free list, and an index means the same slot on both backends.
- The sampler heap holds a fixed table written at device creation. `SamplerSlot` names the entries and `Samplers.hlsli` mirrors the indices.

  | `SamplerSlot` | Index | Filtering | Addressing |
  |---|---|---|---|
  | `PointClamp` | 0 | Point minification, magnification, and mip | Clamp |
  | `LinearClamp` | 1 | Linear minification and magnification, point mip | Clamp |
  | `LinearWrap` | 2 | Linear minification and magnification, point mip | Wrap |
  | `AnisotropicWrap` | 3 | 16x anisotropic with linear minification, magnification, and mip | Wrap |
  | `ShadowCompare` | 4 | Linear comparison with `GREATER` for reversed-Z shadows | Clamp |
  | `TrilinearClamp` | 5 | Linear minification, magnification, and mip | Clamp |
  | `AnisotropicWrapClampV` | 6 | 16x anisotropic with linear minification, magnification, and mip | Wrap on u, clamp on v |
- The frame constants buffer lives in its own Vulkan set because Vulkan forbids dynamic uniform buffers in an update-after-bind set.

DXC's SPIR-V backend implements `ResourceDescriptorHeap` as one unbounded runtime array per loaded type, all aliased at the same binding, which is legal only with `VK_EXT_mutable_descriptor_type`. The build pins the heaps with `-fvk-bind-resource-heap 0 0` and `-fvk-bind-sampler-heap 1 0`. UAV counters would add a third binding, so `Append`/`Consume` buffers and `IncrementCounter` are not used, and counters are explicit atomics on a `RWByteAddressBuffer`. Buffers in the heap are always `StructuredBuffer` or `ByteAddressBuffer` (and their `RW` forms). Typed `Buffer<T>` and heap-loaded `ConstantBuffer<T>` are not used, because texel and uniform buffers are outside the mutable type list. The shader compiler reflects every SPIR-V module with SPIRV-Reflect into a `ShaderBindingLayout` and fails the build on any binding outside this table. `BindingModelValidator.Validate` in the RHI is pure logic and is unit tested. It accepts set 0 binding 0 as a sampled image, storage image, or storage buffer (DXC's aliased heap arrays), set 0 binding 1 as a sampler, set 1 binding 0 as a uniform buffer, and a push-constant block of at most 64 bytes. DXC names a UAV counter's binding `counter.var.<resource>`, which is `counter.var.ResourceDescriptorHeap` for a buffer loaded from the heap, so the validator reports any binding with the `counter.var.` prefix as a `CounterBinding` wherever it sits. Every other binding is a `StrayBinding`, and a larger push-constant block is `OversizedPushConstants` with the block's name.

`VK_EXT_descriptor_heap` with DXC's `-fspv-use-descriptor-heap` is the native replacement for the emulated heap. It replaces the emulation in P12 once the Steam Deck's stable Mesa enables it by default.

### Capabilities

`GpuCapabilities` reports the adapter name, backend, whether the device is software, maximum anisotropy, timestamp period, and the optional features. Required features are checked at device creation and throw `GpuDeviceUnavailableException` when absent.

| Requirement | Direct3D 12 | Vulkan |
|---|---|---|
| Required | Feature level 12_0, SM 6.6, resource binding tier 3, `EnhancedBarriersSupported`. | Vulkan 1.3, `dynamicRendering`, `synchronization2`, `timelineSemaphore`, `scalarBlockLayout`, `runtimeDescriptorArray`, `descriptorBindingPartiallyBound`, update-after-bind for sampled images, storage images, and storage buffers, non-uniform indexing for those types, `samplerAnisotropy`, `depthClamp`, a nonzero `timestampValidBits` on the graphics and compute queue family, `VK_KHR_swapchain`, `VK_EXT_mutable_descriptor_type`. |
| HDR output (P9) | `IDXGIOutput6` color space support. | `VK_EXT_swapchain_colorspace`, optionally `VK_EXT_hdr_metadata`. |
| Indirect draw count (P10) | `ExecuteIndirect` with a count buffer. | `drawIndirectCount` (core 1.2). |
| Ray query (P12) | DXR tier 1.1. | `VK_KHR_ray_query` and `VK_KHR_acceleration_structure`. |
| Mesh shaders (P12) | Mesh shader tier 1. | `VK_EXT_mesh_shader`. |

### Diagnostics

- In Debug builds and in GPU tests, Direct3D 12 enables the Agility SDK's debug layer and registers an `ID3D12InfoQueue1` message callback. `D3D12MessageCallback` registers an `[UnmanagedCallersOnly]` entry point through the info queue's vtable with a `GCHandle` to the owning device as its context, and the device unregisters it by cookie on dispose. Vortice's managed `RegisterMessageCallback` returns no cookie and stops routing a device's messages to that device once a second device registers. `D3D12ValidationRoutingTests` covers the per-device routing. Vulkan enables `VK_LAYER_KHRONOS_validation` when the loader reports it, with a `VK_EXT_debug_utils` messenger. When the layer is missing, Vulkan logs one warning and continues.
- Messages route to `[LoggerMessage]` methods in `D3D12Device.Logging.cs` and `VulkanDevice.Logging.cs`. Errors also increment `GpuDiagnostics.ValidationErrorCount`, and every GPU test asserts that count stays zero.
- Objects get debug names (`SetName`, `vkSetDebugUtilsObjectNameEXT`). Command lists carry events (`BeginEvent`, `vkCmdBeginDebugUtilsLabelEXT`) and per-pass timestamps, which the GPU Timings HUD shows. Every Direct3D 12 direct queue supports timestamps, so only Vulkan checks for them.
- The Khronos validation layer for Windows ships only in the LunarG Vulkan SDK, so the SDK is a developer prerequisite on Brandon's machine.

## Shader toolchain

### Source layout

HLSL lives in `src/SharpCraft.Engine.Rendering/Assets/Shaders/`.

- `Common/` holds the shared headers listed below.
- `Shared/` holds one `.hlsli` per GPU struct. `Shared/X.hlsli` declares one struct `X`, and `SharpCraft.Engine.Rendering.Gpu.X` is its only C# mirror, declared `[StructLayout(LayoutKind.Sequential, Pack = 4)]`.
- `Passes/` holds the entry-point files.
- `shaders.json` is the manifest, loaded by `ShaderManifest.Load` in the RHI. The runtime loads shaders by manifest name.
- Every header starts with `#pragma once`.
- An `#include` resolves relative to the including file first and then against each include directory. The build passes the source root as its only include directory, so sources include shared headers as `Common/Bindless.hlsli` and `Shared/ImGuiConstants.hlsli`.

```json
{
  "shaders": [
    { "name": "imgui_vs", "source": "Passes/ImGui.hlsl", "entryPoint": "VSMain", "stage": "Vertex", "defines": [] }
  ]
}
```

| Field | Meaning |
|---|---|
| `name` | Output name, used for the `.dxil` and `.spv` files and by `ShaderLibrary.Load`. |
| `source` | Entry-point file relative to the source root. |
| `entryPoint` | Entry function. |
| `stage` | `Vertex`, `Pixel`, or `Compute`. |
| `defines` | Required list of `NAME` or `NAME=VALUE` strings, passed to DXC as `-D`. |

The manifest holds these entries, none with defines.

| Name | Source | Entry | Stage |
|---|---|---|---|
| `imgui_vs`, `imgui_ps` | `Passes/ImGui.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `fullscreen_vs` | `Passes/Fullscreen.hlsl` | `VSMain` | Vertex |
| `sky_ps` | `Passes/Sky.hlsl` | `PSMain` | Pixel |
| `atmosphere_transmittance_ps` | `Passes/AtmosphereLut.hlsl` | `PSTransmittance` | Pixel |
| `atmosphere_multiple_scattering_ps` | `Passes/AtmosphereLut.hlsl` | `PSMultipleScattering` | Pixel |
| `atmosphere_sky_view_ps` | `Passes/AtmosphereLut.hlsl` | `PSSkyView` | Pixel |
| `aerial_perspective_lut_ps` | `Passes/AerialPerspectiveLut.hlsl` | `PSMain` | Pixel |
| `aerial_perspective_ps` | `Passes/AerialPerspective.hlsl` | `PSMain` | Pixel |
| `sun_vs`, `sun_ps` | `Passes/Sun.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `terrain_vs`, `terrain_ps` | `Passes/Terrain.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `depth_prepass_ps` | `Passes/Terrain.hlsl` | `PSDepthPrepass` | Pixel |
| `output_ps` | `Passes/Output.hlsl` | `PSMain` | Pixel |
| `cluster_cull_cs` | `Passes/ClusterCull.hlsl` | `CSMain` | Compute |
| `shadow_vs`, `shadow_ps` | `Passes/Shadow.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `static_mesh_vs`, `static_mesh_ps` | `Passes/StaticMesh.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `ibl_sky_capture_cs` | `Passes/IblSkyCapture.hlsl` | `CSMain` | Compute |
| `ibl_downsample_cs` | `Passes/IblDownsample.hlsl` | `CSMain` | Compute |
| `ibl_irradiance_cs` | `Passes/IblIrradiance.hlsl` | `CSMain` | Compute |
| `ibl_prefilter_cs` | `Passes/IblPrefilter.hlsl` | `CSMain` | Compute |
| `ibl_dfg_cs` | `Passes/IblDfg.hlsl` | `CSMain` | Compute |
| `water_vs`, `water_ps` | `Passes/Water.hlsl` | `VSMain`, `PSMain` | Vertex, Pixel |
| `copy_ps` | `Passes/Copy.hlsl` | `PSMain` | Pixel |
| `gtao_ps` | `Passes/Gtao.hlsl` | `PSMain` | Pixel |
| `volumetric_march_ps` | `Passes/VolumetricMarch.hlsl` | `PSMain` | Pixel |
| `volumetric_composite_ps` | `Passes/VolumetricComposite.hlsl` | `PSMain` | Pixel |
| `taa_resolve_ps` | `Passes/TaaResolve.hlsl` | `PSMain` | Pixel |
| `exposure_histogram_cs` | `Passes/ExposureHistogram.hlsl` | `CSMain` | Compute |
| `exposure_average_cs` | `Passes/ExposureAverage.hlsl` | `CSMain` | Compute |
| `log_luminance_ps`, `log_luminance_downsample_ps` | `Passes/LogLuminance.hlsl` | `PSMain`, `PSDownsample` | Pixel |
| `bloom_down_ps` | `Passes/BloomDown.hlsl` | `PSMain` | Pixel |
| `bloom_up_ps` | `Passes/BloomUp.hlsl` | `PSMain` | Pixel |

`sky_ps`, `output_ps`, `copy_ps`, `gtao_ps`, both volumetric shaders, `taa_resolve_ps`, both log-luminance shaders, both bloom shaders, and both aerial perspective shaders run on `fullscreen_vs`. Every pass that reads the frame declares `CONSTANT_BUFFER(FrameConstants, g_Frame)` at `b1` and its own `PASS_CONSTANTS` at `b0`, which are the sky, sun, terrain, static mesh, water, GTAO, volumetric march, and aerial perspective shaders. `Shadow.hlsl` binds `ShadowViewConstants`, `cluster_cull_cs` binds `ClusterCullConstants`, and `taa_resolve_ps` binds `TaaConstants` at `b1` instead. `output_ps`, `copy_ps`, `volumetric_composite_ps`, the log-luminance and bloom shaders, `imgui_*`, the IBL compute shaders, and the auto-exposure compute shaders read only their pass constants.

| Header | Contents |
|---|---|
| `Common/Bindless.hlsli` | The macros in Binding macros. |
| `Common/Samplers.hlsli` | A `static const uint` per `SamplerSlot`, named `SamplerPointClamp` through `SamplerAnisotropicWrapClampV`. |
| `Common/Math.hlsli` | `PI`, `TWO_PI`, `INV_PI`, and `HalfPrecisionSceneCeiling`, 32752, the twin of `Photometry.HalfPrecisionSceneCeiling`. |
| `Common/Screen.hlsli` | `ScreenUvToNdc` and `NdcToScreenUv` for top-left UVs, so uv (0, 0) is NDC (-1, 1). |
| `Common/Fullscreen.hlsli` | `FullscreenVaryings`, the `fullscreen_vs` output of `SV_Position`, top-left `Uv` at `TEXCOORD0`, and `Ndc` at `TEXCOORD1`. Pixel shaders on `fullscreen_vs` take this struct, so both backends link the same interface. |
| `Common/Atmosphere.hlsli` | The atmosphere constants, density and phase functions, and `NightSkyRadiance(viewDir, nightSkyLuminance)`. The Hillaire model: `SampleAtmosphereMedium`, the LUT parameterizations, `SampleTransmittanceLut`, `SampleMultipleScatteringLut`, `IntegrateTransmittance`, `IntegrateScatteredLuminance`, `IntegrateIsotropicScattering`, and `SampleSkyViewLut`, described in Atmosphere. |
| `Common/Brdf.hlsli` | `DistributionGgx`, `VisibilitySmithGgxCorrelated`, `FresnelSchlick`. |
| `Common/Lighting.hlsli` | `CalcPbrLighting` and `SpecularAntiAliasing`. |
| `Common/Clusters.hlsli` | The cluster grid constants, `ClusterSlice`, `ClusterIndex`, `ClusterBounds`, `SphereIntersectsAabb`, `LoadPointLight`, and `PointLightRadiance`, described in Clustered lights. |
| `Common/Shadows.hlsli` | `FibonacciDisk`, `ShadowNoise`, `PenumbraRadiusTexels`, `BlockerDepth`, and `CalcShadowCsm`, described in Shadows. |
| `Common/Ibl.hlsli` | `CubeDirection`, `RadicalInverseVdc`, `Hammersley`, `ImportanceSampleGgx`, `GeometrySchlickGgxIbl`, `GeometrySmithIbl`, `FresnelSchlickRoughness`, `SpecularOcclusion`, `CaptureSkyRadiance`, and `EvaluateIbl`, described in Image-based lighting. |
| `Common/Exposure.hlsli` | `LoadExposure(exposureIndex)`, which returns the adapted gain at byte 0 of the `ByteAddressBuffer` at `exposureIndex`, described in Auto-exposure. |
| `Common/LocalExposure.hlsli` | `LocalExposureMinGain`, `LocalExposureMaxGain`, `LocalExposureEdgeStop`, `SampleBaseLayer`, and `CalculateLocalExposureGain`, described in Local exposure. |
| `Common/SkyVisibility.hlsli` | The `OccupancyClipmap` struct, `CreateOccupancyClipmap`, `TraceOccupancy`, and `EvaluateSkyVisibility`, described in Sky visibility. |
| `Common/WaterMedium.hlsli` | The water medium's coefficients, `CalculateWaterTransmittance`, `CalculateWaterInScatter`, `CalculateWaterAmbient`, and `FresnelDielectric`, described in Water. |

HLSL functions use PascalCase.

### Shared structs

No member of a shared struct straddles a 16-byte boundary, so Direct3D constant-buffer packing and C# `Pack = 4` give the same offsets with no padding.

`ImGuiConstants`, 28 bytes, pass constants of `imgui_vs` and `imgui_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `Scale` | `float2` |
| 8 | `Translate` | `float2` |
| 16 | `VertexBufferIndex` | `uint` |
| 20 | `VertexByteOffset` | `uint` |
| 24 | `TextureIndex` | `uint` |

`FrameConstants`, 612 bytes, the constant buffer at `b1`.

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
| 256 | `ShadowMatrix0` | `float4x4` |
| 320 | `ShadowMatrix1` | `float4x4` |
| 384 | `ShadowMatrix2` | `float4x4` |
| 448 | `ShadowMatrix3` | `float4x4` |
| 512 | `CascadeSplits` | `float4` |
| 528 | `PenumbraScales` | `float4` |
| 544 | `DepthRanges` | `float4` |
| 560 | `ShadowMapIndex` | `uint` |
| 564 | `CascadeCount` | `uint` |
| 568 | `ShadowMapTexelSize` | `float` |
| 572 | `LightingFlags` | `uint` |
| 576 | `IrradianceIndex` | `uint` |
| 580 | `PrefilterIndex` | `uint` |
| 584 | `DfgIndex` | `uint` |
| 588 | `PrefilterMaxMip` | `float` |
| 592 | `ClusterLightsIndex` | `uint` |
| 596 | `ClusterLightsByteOffset` | `uint` |
| 600 | `ClusterCountsIndex` | `uint` |
| 604 | `ClusterIndicesIndex` | `uint` |
| 608 | `IblExposureScale` | `float` |

`SunDirection` is the direction sunlight travels, as `DirectionalLightData.Direction`. `SunIlluminance` is pre-exposed lux, so the terrain's sun radiance is `SunColor * SunIlluminance`. The members from offset 256 carry every frame-wide lighting resource, because a pass's push constants hold at most 64 bytes and `TerrainConstants` already uses 52. The shadow matrices are the reversed-depth cascades from `ShadowCascades.ComputeReversedDepth`, and the `float4` members hold one value per cascade. `CascadeCount` 0 means the frame has no shadow map and receivers are fully lit. Bit 0 of `LightingFlags` means the IBL maps are valid and enabled, and `IblExposureScale` takes the baked maps from their bake's pre-exposure to the frame's. The cluster members are the views from `ClusterLightViews`, read as Clustered lights describes.

`SkyConstants`, 36 bytes, pass constants of `sky_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `MoonDirection` | `float3` |
| 12 | `MoonLuminance` | `float` |
| 16 | `MoonColor` | `float3` |
| 28 | `NightSkyLuminance` | `float` |
| 32 | `SkyViewIndex` | `uint` |

`MoonDirection` is the direction moonlight travels. `SkyViewIndex` is the bindless index of the sky-view LUT. The sky takes the sun's direction from `FrameConstants`.

`AtmosphereConstants`, 48 bytes, pass constants of the three atmosphere LUT shaders and `aerial_perspective_lut_ps`, described in Atmosphere.

| Offset | Member | Type |
|---|---|---|
| 0 | `ToSun` | `float3` |
| 12 | `MieG` | `float` |
| 16 | `SunIlluminance` | `float3` |
| 28 | `RayleighScale` | `float` |
| 32 | `MieScale` | `float` |
| 36 | `OzoneScale` | `float` |
| 40 | `TransmittanceIndex` | `uint` |
| 44 | `MultipleScatteringIndex` | `uint` |

`AerialPerspectiveConstants`, 8 bytes, pass constants of `aerial_perspective_ps`, described in Atmosphere.

| Offset | Member | Type |
|---|---|---|
| 0 | `AtlasIndex` | `uint` |
| 4 | `DepthIndex` | `uint` |

`SunConstants`, 40 bytes, pass constants of `sun_vs` and `sun_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ToSun` | `float3` |
| 12 | `Luminance` | `float` |
| 16 | `Color` | `float3` |
| 28 | `Elevation` | `float` |
| 32 | `ElevationFade` | `float` |
| 36 | `Size` | `float` |

`Elevation` is the sine of the elevation. `Size` is the billboard's half extent at distance 100, `100 * tan(SunAngularRadiusRadians)`.

`TerrainConstants`, 52 bytes, pass constants of `terrain_vs`, `terrain_ps`, and `depth_prepass_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ChunkOrigin` | `float3` |
| 12 | `VertexBufferIndex` | `uint` |
| 16 | `AlbedoIndex` | `uint` |
| 20 | `NormalIndex` | `uint` |
| 24 | `SpecularIndex` | `uint` |
| 28 | `MaterialFlags` | `uint` |
| 32 | `NormalStrength` | `float` |
| 36 | `AmbientOcclusionStrength` | `float` |
| 40 | `ParallaxDepth` | `float` |
| 44 | `ScreenOcclusionIndex` | `uint` |
| 48 | `ContactShadowIndex` | `uint` |

`MaterialFlags` enables the normal map with bit 0, the ambient occlusion in the normal map's blue channel with bit 1, the specular map with bit 2, parallax occlusion with bit 3, the screen-space ambient occlusion with bit 4, and the contact shadows with bit 5. `ParallaxDepth` is 0.25, LabPBR's full height range in blocks.

`OutputConstants`, 52 bytes, pass constants of `output_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SceneTextureIndex` | `uint` |
| 4 | `Exposure` | `float` |
| 8 | `Underwater` | `uint` |
| 12 | `Time` | `float` |
| 16 | `InverseScreenSize` | `float2` |
| 24 | `ExposureIndex` | `uint` |
| 28 | `BloomIndex` | `uint` |
| 32 | `BloomStrength` | `float` |
| 36 | `LocalRegionIndex` | `uint` |
| 40 | `LocalFrameIndex` | `uint` |
| 44 | `LocalStrength` | `float` |
| 48 | `Flags` | `uint` |

`Flags` enables the bloom composite with bit 0, local exposure with bit 1, and bilinear upscaling of the scene with bit 2.

`ShadowCasterConstants`, 16 bytes, pass constants of `shadow_vs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ChunkOrigin` | `float3` |
| 12 | `VertexBufferIndex` | `uint` |

`ShadowViewConstants`, 64 bytes, the constant buffer of `shadow_vs` at `b1`, bound from one upload allocation per cascade, so shadow casting does not depend on `FrameConstants`. `ViewProjection` is the cascade's matrix from `ShadowCascades.ComputeReversedDepth`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ViewProjection` | `float4x4` |

`StaticMeshConstants`, 20 bytes, pass constants of `static_mesh_vs` and `static_mesh_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `Position` | `float3` |
| 12 | `VertexBufferIndex` | `uint` |
| 16 | `TextureIndex` | `uint` |

`PointLight`, 32 bytes, one light in the frame's light list, packed at a 32-byte stride. `Intensity` is the pre-exposed luminous intensity in candela, and `Range` is the distance in meters where the falloff reaches 0.

| Offset | Member | Type |
|---|---|---|
| 0 | `Position` | `float3` |
| 12 | `Range` | `float` |
| 16 | `Color` | `float3` |
| 28 | `Intensity` | `float` |

`ClusterCullConstants`, 92 bytes, the constant buffer of `cluster_cull_cs` at `b1`, written into a 256-byte-aligned upload allocation.

| Offset | Member | Type |
|---|---|---|
| 0 | `View` | `float4x4` |
| 64 | `TanHalfFov` | `float2` |
| 72 | `LightsIndex` | `uint` |
| 76 | `LightsByteOffset` | `uint` |
| 80 | `LightCount` | `uint` |
| 84 | `CountsIndex` | `uint` |
| 88 | `IndicesIndex` | `uint` |

`IblSkyCaptureConstants`, 28 bytes, pass constants of `ibl_sky_capture_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ToSun` | `float3` |
| 12 | `OutputIndex` | `uint` |
| 16 | `SkyViewIndex` | `uint` |
| 20 | `NightSkyLuminance` | `float` |
| 24 | `Size` | `uint` |

`IblDownsampleConstants`, 12 bytes, pass constants of `ibl_downsample_cs`. `Size` is the face size of the mip being written.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `OutputIndex` | `uint` |
| 8 | `Size` | `uint` |

`IblIrradianceConstants`, 16 bytes, pass constants of `ibl_irradiance_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `OutputIndex` | `uint` |
| 8 | `Size` | `uint` |
| 12 | `SourceMip` | `float` |

`IblPrefilterConstants`, 20 bytes, pass constants of `ibl_prefilter_cs`. `SourceResolution` is the environment's face size, 128.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `OutputIndex` | `uint` |
| 8 | `Size` | `uint` |
| 12 | `Roughness` | `float` |
| 16 | `SourceResolution` | `float` |

`IblDfgConstants`, 8 bytes, pass constants of `ibl_dfg_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `OutputIndex` | `uint` |
| 4 | `Size` | `uint` |

`WaterConstants`, 44 bytes, pass constants of `water_vs` and `water_ps`. `SceneColorIndex` is the opaque snapshot's view. Bit 0 of `Flags` enables SSR, and `HiZIndex` and `HiZMipCount` are then the Hi-Z pyramid's view and mip count, or 0 without it. Bit 1 enables aerial perspective, and `AerialPerspectiveIndex` is then the aerial perspective atlas's view, or 0 without it.

| Offset | Member | Type |
|---|---|---|
| 0 | `ChunkOrigin` | `float3` |
| 12 | `VertexBufferIndex` | `uint` |
| 16 | `SceneColorIndex` | `uint` |
| 20 | `SceneDepthIndex` | `uint` |
| 24 | `NormalStrength` | `float` |
| 28 | `Flags` | `uint` |
| 32 | `AerialPerspectiveIndex` | `uint` |
| 36 | `HiZIndex` | `uint` |
| 40 | `HiZMipCount` | `uint` |

`UnderwaterMediumConstants`, 16 bytes, pass constants of `underwater_medium_ps`. Bit 0 of `Flags` means `WaterDistanceIndex` is the "Water distance" view.

| Offset | Member | Type |
|---|---|---|
| 0 | `SnapshotIndex` | `uint` |
| 4 | `SceneDepthIndex` | `uint` |
| 8 | `WaterDistanceIndex` | `uint` |
| 12 | `Flags` | `uint` |

`CopyConstants`, 4 bytes, pass constants of `copy_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |

`GtaoConstants`, 36 bytes, pass constants of `gtao_ps`. `ProjectionScale` holds the projection's `M11` and `M22`, and `TexelSize` is the reciprocal of the screen size.

| Offset | Member | Type |
|---|---|---|
| 0 | `DepthIndex` | `uint` |
| 4 | `Radius` | `float` |
| 8 | `Intensity` | `float` |
| 12 | `FrameJitter` | `float` |
| 16 | `ProjectionScale` | `float2` |
| 24 | `TexelSize` | `float2` |
| 32 | `NormalRoughnessIndex` | `uint` |

`VolumetricMarchConstants`, 44 bytes, pass constants of `volumetric_march_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `DepthIndex` | `uint` |
| 4 | `Steps` | `uint` |
| 8 | `FrameJitter` | `float` |
| 12 | `Density` | `float` |
| 16 | `Extinction` | `float` |
| 20 | `Intensity` | `float` |
| 24 | `MieG` | `float` |
| 28 | `MaxDistance` | `float` |
| 32 | `FogColor` | `float3` |

`VolumetricCompositeConstants`, 12 bytes, pass constants of `volumetric_composite_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `ScatterIndex` | `uint` |
| 4 | `DepthIndex` | `uint` |
| 8 | `Near` | `float` |

`TaaConstants`, 160 bytes, the constant buffer of `taa_resolve_ps` at `b1`, written into a 256-byte-aligned upload allocation. `InverseViewProjection` inverts the camera's current unjittered view-projection, `PreviousViewProjection` is the camera's unjittered view-projection in the frame that wrote the history, and `HistoryScale` is the current frame's pre-exposure divided by the one the history was shaded with.

| Offset | Member | Type |
|---|---|---|
| 0 | `InverseViewProjection` | `float4x4` |
| 64 | `PreviousViewProjection` | `float4x4` |
| 128 | `CurrentIndex` | `uint` |
| 132 | `HistoryIndex` | `uint` |
| 136 | `DepthIndex` | `uint` |
| 140 | `HistoryValid` | `uint` |
| 144 | `TexelSize` | `float2` |
| 152 | `BlendFactor` | `float` |
| 156 | `HistoryScale` | `float` |

`ExposureHistogramConstants`, 24 bytes, pass constants of `exposure_histogram_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SceneIndex` | `uint` |
| 4 | `HistogramIndex` | `uint` |
| 8 | `MinLogLuminance` | `float` |
| 12 | `InverseLogLuminanceRange` | `float` |
| 16 | `Width` | `uint` |
| 20 | `Height` | `uint` |

`ExposureAverageConstants`, 40 bytes, pass constants of `exposure_average_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `HistogramIndex` | `uint` |
| 4 | `ExposureIndex` | `uint` |
| 8 | `MinLogLuminance` | `float` |
| 12 | `LogLuminanceRange` | `float` |
| 16 | `TimeCoefficient` | `float` |
| 20 | `InversePreExposure` | `float` |
| 24 | `MinEv100` | `float` |
| 28 | `MaxEv100` | `float` |
| 32 | `LowPercentile` | `float` |
| 36 | `HighPercentile` | `float` |

`LogLuminanceConstants`, 12 bytes, pass constants of `log_luminance_ps` and `log_luminance_downsample_ps`. `SourceTexelSize` is the reciprocal of the source texture's size.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `SourceTexelSize` | `float2` |

`BloomDownConstants`, 24 bytes, pass constants of `bloom_down_ps`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `FirstPass` | `uint` |
| 8 | `Threshold` | `float` |
| 12 | `MaxLuminance` | `float` |
| 16 | `SourceTexelSize` | `float2` |

`BloomUpConstants`, 20 bytes, pass constants of `bloom_up_ps`. `SourceTexelSize` comes first, because after three 4-byte members a `float2` would straddle a 16-byte boundary.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceTexelSize` | `float2` |
| 8 | `SourceIndex` | `uint` |
| 12 | `BaseIndex` | `uint` |
| 16 | `Weight` | `float` |

### Passes

- `imgui_vs` pulls the 20-byte `ImDrawVert` (position `float2`, uv `float2`, RGBA8 color with red in the low byte) from the `ByteAddressBuffer` at `VertexBufferIndex`, at `VertexByteOffset + SV_VertexID * 20`, and outputs `position * Scale + Translate`. `imgui_ps` multiplies the vertex color by the `Texture2D<float4>` at `TextureIndex`, sampled with `SamplerLinearClamp`.
- `fullscreen_vs` emits one triangle from `SV_VertexID` with uv (0, 0), (2, 0), and (0, 2), at clip depth 0, the reversed-Z far plane.
- `sky_ps` reconstructs the view ray as `mul(float4(Ndc, 0.5, 1), InverseViewProjection)` minus `CameraPosition`, then adds `SampleSkyViewLut` along the view ray toward the negated `SunDirection`, the night sky, the stars scaled by `NightSkyLuminance`, and the moon, and returns the sum clamped per channel at `HalfPrecisionSceneCeiling` from `Common/Math.hlsli`, the HLSL twin of `Photometry.HalfPrecisionSceneCeiling`.
- `sun_vs` builds the six billboard corners (-1, 1), (-1, -1), (1, -1), (-1, 1), (1, -1), (1, 1) from `SV_VertexID`, places the billboard at `ToSun * 100` around `CameraPosition`, and writes clip depth 0. `sun_ps` clips at the horizon, discards outside the disk, softens the edge, tints toward orange near the horizon, and outputs alpha for `AlphaBlend`. The billboard has no consistent winding, so its pipeline uses `CullMode.None`.
- `terrain_vs` pulls the 32-byte vertex from the `ByteAddressBuffer` at `VertexBufferIndex`, at `SV_VertexID * 32`, with position at byte 0, uv at 12, and normal at 20. The world position is the vertex position plus `ChunkOrigin`. It passes the world position, the normal, and the encoded uv as interpolants.
- `terrain_ps` decodes the layer as `floor(u / 2)` and the local u as `u - 2 * layer`, and the vertical band as `floor(v / 2)` and the local v as `v - 2 * band`. It samples the `Texture2DArray` views at `AlbedoIndex`, `NormalIndex`, and `SpecularIndex` with `SampleGrad` and the screen derivatives of the unshifted local uv, through `SamplerAnisotropicWrap` for band 0 and `SamplerAnisotropicWrapClampV` for band 1. The albedo array uses an sRGB format, so sampling decodes it and the shader applies no conversion. The shading runs in this order.
  - The albedo alpha at the unshifted uv decides the cutout, and a texel below 0.1 is discarded after shading.
  - `CalculateCotangentFrame` builds T and B from the interpolated normal, the world position, and the local uv.
  - With bit 3 of `MaterialFlags`, `TraceParallaxOcclusion` traces the normal array's height from the unshifted uv with the view direction in (T, B, N), `ParallaxDepth`, 8 to 32 steps, and the face's sampler, and every map is sampled at the shifted uv. Otherwise every map is sampled at the unshifted uv. The trace scales the depth by `saturate((|N.v| - 0.2) / 0.3)`, so a view within 60 degrees of the normal keeps the full depth and a view more than about 78 degrees off the normal returns the unshifted uv. The shift grows as `tan` of the view angle, and at grazing views it runs past what 32 steps resolve and smears the face.
  - With bit 0 or bit 1, `DecodeLabPbrNormal` decodes the normal texel. Bit 0 scales the normal's x and y by `NormalStrength`, renormalizes it, and takes it from (T, B, N) to world space. Bit 1 sets the material occlusion to `saturate(lerp(1, ao, AmbientOcclusionStrength))`.
  - With bit 2, `DecodeLabPbrSpecular` gives the roughness, `F0`, metallic, and emission. Without it the roughness is 0.7, `F0` is 0.04, metallic is 0, and there is no emission. The roughness is clamped to [0.05, 1] and widened by `SpecularAntiAliasing`.
  - It sums the three lighting terms below with the decoded `F0` and adds the emission, `albedo * emission * 1000 * PreExposure`, as the Block emission decision describes.
  - The sun through `CalcPbrLighting`. When `CascadeCount` is above 0, `SelectShadowCascade` picks the first cascade whose `CascadeSplits` entry exceeds the view depth, or the last one. The receiver moves `CascadeSplits[layer] * 0.0016` along the shading normal, is transformed by that cascade's shadow matrix, and the sun term is scaled by `1 - CalcShadowCsm` on the `Texture2DArray<float>` at `ShadowMapIndex` with the cascade's `PenumbraScales` and `DepthRanges` entries and `ShadowMapTexelSize`. With `CascadeCount` 0 the sun is unshadowed. When bit 5 of `MaterialFlags` is set, the sun term is also multiplied by the `Texture2D<float>` at `ContactShadowIndex`, loaded at `SV_Position.xy`.
  - The clustered point lights. The cluster is `ClusterIndex` of `SV_Position.xy`, the view-space Z from `View`, and `ScreenSize`. The count comes from the raw buffer at `ClusterCountsIndex` and each index from the one at `ClusterIndicesIndex`, and each light loads through `LoadPointLight` at `ClusterLightsIndex` and `ClusterLightsByteOffset` and adds `CalcPbrLighting` with `PointLightRadiance`.
  - The ambient, `EvaluateIbl` with the interpolated normal as the geometric normal times `IblExposureScale` when bit 0 of `LightingFlags` is set. Otherwise it is `AmbientFallback`, which is 0.15 times the albedo and the material occlusion, tinted from orange to blue as the sun rises and faded out as the sun sinks below the horizon. When bit 4 of `MaterialFlags` is set, the ambient is multiplied by the `Texture2D<float>` at `ScreenOcclusionIndex`, loaded at `SV_Position.xy`.
  - It returns the sum clamped per channel at `HalfPrecisionSceneCeiling`.
- `output_ps` composites in this order. It samples the scene with `SamplerPointClamp` through `SampleLevel`, or `SamplerLinearClamp` with bit 2 of `Flags`, at the wobbled uv when `Underwater` is nonzero. The wobble converts the top-left uv to a bottom-up uv, offsets each axis by 0.001 of a sine of the other, and converts back. With bit 0 of `Flags` it lerps the scene toward the bloom, sampled with `SamplerLinearClamp`, by `BloomStrength`. The exposure is `LoadExposure(ExposureIndex)` times `Exposure`. With bit 1 of `Flags` it multiplies the exposure by `CalculateLocalExposureGain` of the region level's `SampleBaseLayer`, the frame level's single texel, and the log2 of the luminance after the bloom, at least 1e-4, with `LocalStrength`. It then multiplies the scene by the exposure, applies the underwater tint, sanitizes, tone maps with ACES Hill, applies the piecewise sRGB OETF, and adds the TPDF dither at `SV_Position.xy`.
- `depth_prepass_ps` samples the block arrays through `SamplerAnisotropicWrap` with `SampleGrad` at the decoded layer and unshifted local uv, and never traces parallax. It shares `EvaluateTerrainSurface` with `terrain_ps`, which takes the cotangent frame and applies the normal map with `NormalStrength` under bit 0 and the specular map's perceptual roughness under bit 2, or 0.7 without it, clamped to [0.05, 1] and widened by `SpecularAntiAliasing`, so the prepass writes the normal and roughness `terrain_ps` shades with whenever parallax is off. It discards albedo alpha below 0.1 as `terrain_ps` does and returns `PrepassOutput` from `Common/Prepass.hlsli`, with `SV_Target0` the world-space normal and perceptual roughness and `SV_Target1` the `CalculateVelocity` of the world position.
- `shadow_vs` and `shadow_ps` render the casters into one cascade layer, as Shadow caster pass describes.
- `static_mesh_vs` and `static_mesh_ps` draw the torch and every other static mesh, as Static meshes describes. `static_mesh_vs` also passes the world position. `static_mesh_prepass_ps` discards the texels `static_mesh_ps` discards, below base color alpha 0.5, and returns `PrepassOutput` with the normalized interpolated normal, a perceptual roughness of 0.7, and the `CalculateVelocity` of the world position. `static_mesh_ps` shades without a roughness, so 0.7 matches the terrain's default for a block without a specular map.
- `cluster_cull_cs` fills the per-cluster light lists, as Clustered lights describes.
- `ibl_sky_capture_cs`, `ibl_downsample_cs`, `ibl_irradiance_cs`, `ibl_prefilter_cs`, and `ibl_dfg_cs` bake the IBL maps, as the Image-based lighting section's Compute passes describes.
- `water_vs` and `water_ps` draw the water, and `copy_ps` copies the opaque snapshot, as Water describes.
- `gtao_ps` computes the ambient occlusion from the prepass depth and normal, as Ambient occlusion describes.
- `volumetric_march_ps` and `volumetric_composite_ps` march and blend the height fog, as Volumetrics describes.
- `taa_resolve_ps` resolves the jittered scene color against the reprojected history, as Temporal antialiasing describes.
- `exposure_histogram_cs` and `exposure_average_cs` meter the scene and adapt the exposure, as Auto-exposure describes.
- `log_luminance_ps` and `log_luminance_downsample_ps` build the local exposure pyramid, as Local exposure describes.
- `bloom_down_ps` and `bloom_up_ps` build the bloom pyramid, as Bloom describes.

| Behavior | Reason |
|---|---|
| The star twinkle is the static `0.9 + 0.1 * sin(starNoise1 * 1000)`. | `SkyConstants` carry no time. |
| `sky_ps` draws no sun disk. | The sun pass draws the disk. |
| `Brdf.hlsli` holds no Smith geometry function. `FresnelSchlickRoughness`, `SpecularOcclusion`, and `EvaluateIbl` live in `Common/Ibl.hlsli` with the DFG bake's `GeometrySmithIbl`, as described under Image-based lighting, and the direct-lighting Smith geometry lives in `Water.hlsl`. | Only the IBL bake, IBL evaluation, and water use them. |
| `output_ps` has no FXAA, vignette, chromatic aberration, or AgX and Reinhard tone maps. | TAA replaces FXAA, and the output pass implements the ACES Hill path only, as the Tone map and display effects decision describes. |
| The NaN test uses `isnan` rather than `color == color`. | DXC may fold a self-comparison under its default floating-point rules, while `isnan` compiles to a dedicated instruction on both targets. |

### Binding macros

`Bindless.hlsli` is the only file with Vulkan attributes. It keys them on `__spirv__`, which DXC defines when targeting SPIR-V, because DXIL compilation with `-WX` rejects ignored `vk::` attributes.

```hlsl
#ifdef __spirv__
#define SC_PUSH_CONSTANTS [[vk::push_constant]]
#define SC_CONSTANT_BUFFER_BINDING [[vk::binding(0, 1)]]
#else
#define SC_PUSH_CONSTANTS
#define SC_CONSTANT_BUFFER_BINDING
#endif

#define PASS_CONSTANTS(Type, name) SC_PUSH_CONSTANTS ConstantBuffer<Type> name : register(b0, space0)
#define CONSTANT_BUFFER(Type, name) SC_CONSTANT_BUFFER_BINDING ConstantBuffer<Type> name : register(b1, space0)
```

### Compiler flags

| Purpose | Flags |
|---|---|
| Both targets | `-HV 2021 -Zpr -WX`, targets `vs_6_6`, `ps_6_6`, `cs_6_6` |
| SPIR-V only | `-spirv -fspv-target-env=vulkan1.3 -fvk-use-dx-layout -fvk-bind-resource-heap 0 0 -fvk-bind-sampler-heap 1 0 -fvk-support-nonzero-base-instance -fvk-use-dx-position-w` |
| Release | `-O3` |
| Debug | `-Zi -Qembed_debug` for DXIL, `-fspv-debug=vulkan-with-source` for SPIR-V |

DXC validates SPIR-V with SPIRV-Tools as part of every compile, and DXIL is validated and signed through `dxil.dll`.

### Conventions that keep both outputs identical

- **Matrices.** Row-major packing (`-Zpr`) and `mul(v, M)`, so `System.Numerics` matrices upload unchanged on both backends.
- **Memory layout.** `-fvk-use-dx-layout` gives SPIR-V the Direct3D packing rules for constant and structured buffers, which needs `scalarBlockLayout`. The struct layout reflection test below checks every shared struct on both targets.
- **Y direction.** NDC +Y points up and texture and framebuffer origins are top-left on both backends. The Vulkan backend flips its viewport with a negative height (core since Vulkan 1.1), so shaders never branch on backend and `-fvk-invert-y` is not used. `Common/Screen.hlsli` holds `ScreenUvToNdc` and `NdcToScreenUv`, which convert between top-left screen uvs and NDC.
- **Winding.** Front faces are clockwise in the RHI's Direct3D terms. A GPU winding probe on both backends pins the Vulkan front-face mapping under the flipped viewport.
- **Depth.** `[0, 1]` depth on both, reversed-Z with an infinite far plane, `D32_FLOAT`, clear to 0, compare `GREATER`.
- **System values.** `-fvk-support-nonzero-base-instance` makes `SV_InstanceID` exclude the first instance as on Direct3D. `-fvk-use-dx-position-w` makes `SV_Position.w` in pixel shaders match Direct3D.
- **Control flow.** Only `SampleLevel`, `SampleCmpLevelZero`, and `Load` inside non-uniform control flow. Divergent heap indices are wrapped in `NonUniformResourceIndex`.
- **Vertex data.** All geometry is vertex-pulled through the resource heap, so pipelines have no input layout. ImGui and terrain vertices load from raw `ByteAddressBuffer` views. The terrain vertex stays pos(3)/uv(2)/normal(3) at a 32-byte stride until the P10 amendment.

### Struct layout reflection

`ShaderStructReflector` in `tools/SharpCraft.ShaderCompiler` reads the struct members of a `ConstantBuffer<T>` from compiled bytecode and returns them in declaration order as `ReflectedMember(Name, Offset, Size)`.

| Call | Source |
|---|---|
| `ReflectDxil(dxil, bufferName)` | Creates an `ID3D12ShaderReflection` from the DXIL container with `IDxcUtils.CreateReflection`, takes the constant buffer named `bufferName`, and reads the members of its single struct variable from the variable's type. |
| `ReflectSpirv(spirv, bufferName)` | Finds the descriptor binding named `bufferName` with SPIRV-Reflect and reads its block's members. |

- Both targets keep every member of the struct under `-O3`, even when the shader reads only one, because DXIL reflection comes from the struct type and the SPIR-V block's struct type declares every member.
- Offsets are bytes from the start of the struct under Direct3D constant-buffer packing on both targets.
- A scalar or vector member's size is its component count times 4 bytes, or 8 for `double`. Every array element and every matrix row (column for a column-major matrix) occupies a whole 16-byte register, so `float Weights[3]` and a row-major `float3x2` are each 48 bytes. This matches SPIRV-Reflect and `Marshal.SizeOf` of a C# mirror built from 16-byte elements.
- A member whose type is a struct, or a component type other than 32-bit float, int, uint, bool, or `double`, throws `NotSupportedException` naming the member. A missing SPIR-V binding, or a DXIL constant buffer that does not hold exactly one variable, throws `InvalidOperationException`.

`SharedStructLayoutTests` in `tests/SharpCraft.Engine.Rendering.Tests/Shaders` needs no GPU. It is a theory over every `Shared/*.hlsli` in the test output's `RenderingShaders/Shared` and over `ShaderTarget.Dxil` and `ShaderTarget.Spirv`, so a new shared header is checked with no test change.

- The C# mirror of `Shared/X.hlsli` is the value type named `X` in the `SharpCraft.Engine.Rendering` assembly. A header with no mirror fails with an `InvalidOperationException` naming the header and the expected struct.
- For each case the test writes a compute probe into a temporary directory. The probe includes `Common/Bindless.hlsli` and the header, binds the struct with `CONSTANT_BUFFER(X, g_Probe)`, and stores only the mirror's first field to a `RWByteAddressBuffer` from the resource heap. Reading one member proves the reflection keeps the rest.
- `DxcShaderCompiler` compiles the probe in Release with `RenderingShaders` as the include directory. The test asserts that compilation reports no diagnostics, then that the reflected members equal the mirror's instance fields in declaration order, with `Marshal.OffsetOf` as each offset and `Marshal.SizeOf` of the field type as each size. A renamed, reordered, missing, extra, or resized field fails the sequence equality and prints both lists.

`ShaderStructReflectorTests` covers the sizing rules with a probe struct holding a `float4x4`, a `float3`, a `float`, a `float4[4]`, a `float[3]`, and a `float3x2`, with the same expected offsets and sizes on both targets.

### Offline build

`SharpCraft.ShaderCompiler` is a console tool over `DxcShaderCompiler`, which compiles through Vortice.Dxc.

```
dotnet SharpCraft.ShaderCompiler.dll <manifest> <sourceRoot> <outputDir> <Debug|Release>
```

- It compiles every manifest entry for both targets into `<outputDir>/Dxil/<name>.dxil` and `<outputDir>/Spirv/<name>.spv`.
- For SPIR-V it reflects the module, runs `BindingModelValidator`, and turns each violation into an error at the entry's source file.
- `DxcDiagnosticParser` turns DXC's `path:line:col: error: message` and `warning:` lines into `ShaderDiagnostic` records. `MsBuildDiagnosticFormatter` writes each one to standard output as `file(line,col): error SC0001: message` or `file(line,col): warning SC0002: message`. A message with no location points at the entry's source file with line and column 0.
- It writes `<outputDir>/shaders.stamp` only when every entry compiled, and exits with 1 on any error.

`SharpCraft.Engine.Rendering` references the tool with `ReferenceOutputAssembly="false"` for build order. Its `CompileShaders` target has `Inputs` (every `.hlsl`, every `.hlsli`, `shaders.json`, and the compiler assembly) and `Outputs` (the stamp), so a build with no shader change skips the tool. The target runs the tool with `dotnet` into `obj/<Configuration>/net10.0/Shaders`. MSBuild reads the tool's canonical lines, so a shader error fails the build at the file and line. The generated files and the manifest are linked as content with `PreserveNewest`, so every project that references `SharpCraft.Engine.Rendering` gets them.

| Output path | Contents |
|---|---|
| `Shaders/shaders.json` | The manifest. |
| `Shaders/Dxil/<name>.dxil` | Signed DXIL. |
| `Shaders/Spirv/<name>.spv` | Validated SPIR-V. |

`ShaderLibrary(shaderRoot, backend)` in `SharpCraft.Engine.Rendering.Gpu` reads the manifest from that `Shaders` directory, and `Load(name)` returns the backend's bytecode with the entry's entry point. GPU probe shaders are not in the manifest. GPU tests compile them at test time through `DxcShaderCompiler`, passing the shader source root and any probe header directories as include directories.

### Debug hot reload

#### Pipeline library

`PipelineLibrary(IGpuDevice, ShaderLibrary)` in `SharpCraft.Engine.Rendering.Gpu` owns every pipeline the renderer draws with. Keys name manifest entries rather than holding bytecode, so a key stays equal across a shader replacement.

| Key | Pipeline it creates |
|---|---|
| `GraphicsPipelineKey(VertexShader, PixelShader, ColorFormat, Cull, Blend, Depth)` | `GraphicsPipelineDesc` with the two shaders, the single color format, the cull mode, the blend mode, and the optional `DepthTest`. A `ColorFormat` of `Format.Unknown` gives an empty `ColorFormats` list, which is a depth-only pipeline. The debug name is `vertex + pixel`. |
| `ComputePipelineKey(ComputeShader)` | `ComputePipelineDesc` with the shader. The debug name is the shader name. |

- `Get(key)` creates the pipeline on the first request and returns the cached handle for every later equal key. Keys are records, so equality is by value, and the graphics and compute caches share one dictionary.
- A shader loads from the latest applied replacement when one exists, and from `ShaderLibrary.Load` otherwise.
- `Replace(shaderName, bytecode)` queues bytecode under a lock and is safe from any thread. A second replacement of the same shader before the next apply overwrites the first.
- `ApplyPendingReplacements()` runs on the render thread at a frame boundary. It makes the queued replacements the shaders' current bytecode and rebuilds every cached pipeline whose key names a replaced shader. Each rebuilt pipeline is created before the old one is released through `IGpuDevice.Release`, so a creation failure leaves the old pipeline cached and propagates the exception. Pipelines that use no replaced shader keep their handles, and with nothing queued the call does nothing.
- A rebuilt pipeline draws from the next frame on, because callers ask for their pipeline every frame. A frame already recording keeps drawing with the released pipeline, which the release queue destroys after that frame's fence.
- `Dispose` releases every cached pipeline.

`Format.Unknown` marks a depth-only key because no color attachment has that format, so the key needs no second field and every existing key keeps its meaning. `PipelineLibraryCacheTests` covers both arms.

#### Shader hot reloader

The client references `SharpCraft.ShaderCompiler` as an assembly only in the Debug configuration. In every other configuration `SharpCraft.Client.csproj` removes `Shaders/**` from compilation, so Release builds contain neither the reloader, the compiler assembly, nor `dxcompiler`. Debug builds stamp the full path of `src/SharpCraft.Engine.Rendering/Assets/Shaders` into the client assembly as the `ShaderSourceRoot` `AssemblyMetadata` item, and `ShaderSourceRoot.Read()` in `SharpCraft.Client.Shaders` returns it.

`ShaderHotReloader(PipelineLibrary, GpuBackend, sourceRoot, ILogger<ShaderHotReloader>)` in `SharpCraft.Client.Shaders` drives reloads.

- `Start()` creates a `FileSystemWatcher` over the source root and its subdirectories for `*.hlsl`, `*.hlsli`, and `shaders.json`, listening to `Changed`, `Created`, and `Renamed`. It then starts one background task that loads the manifest and compiles every entry once to seed a `ShaderDependencyIndex`. Seeding hands no bytecode to the library, because the build already compiled the same sources.
- Watcher events queue the full path on an unbounded channel. The background task reads the queue one batch at a time. It waits 100 ms after the first path so an editor's burst of events for one save lands in one batch, then drains the queue.
- A batch that contains `shaders.json` reloads the manifest and recompiles every entry. Any other batch recompiles the union of `ShaderDependencyIndex.EntriesAffectedBy` over its paths. Names that the current manifest no longer lists are skipped.
- Compiles target only the active backend, DXIL for Direct3D 12 and SPIR-V for Vulkan, through `DxcShaderCompiler` with the source root as the only include directory and Debug settings. Every compile records the entry's source and includes in the index, including a failed one, so editing the file that broke the compile triggers the next attempt.
- A successful compile goes to `PipelineLibrary.Replace` and is logged at Information. A failed compile logs each diagnostic at Error with the entry name, file, line, column, and message, and the previous pipeline stays in use.
- An `IOException` while reading a source, such as an editor still holding the file, is logged at Error and the entry keeps its previous pipeline until the next change. Any other exception in a batch is logged at Error and the reloader keeps running. Watcher errors, including a buffer overflow that drops events, are logged at Error.
- `Dispose` stops the watcher, completes the queue, cancels the background task, and waits for an in-flight compile to finish before returning.

`ShaderDependencyIndex` in `SharpCraft.ShaderCompiler` records, for each manifest entry, its source file and the files DXC's include handler loaded while compiling it. `Record` replaces everything previously recorded for the entry, so an include removed from the source stops triggering recompiles. `EntriesAffectedBy` returns every entry whose source or includes contain the path, sorted ordinally, and an empty list for an unrelated path. Paths are normalized with `Path.GetFullPath` and compared with `OrdinalIgnoreCase` on every platform. On Linux two shader files whose names differ only in case would trigger each other's recompiles, which costs a redundant compile and nothing else.

## Render graph

The graph lives in `SharpCraft.Engine.Rendering/Graph`. It is rebuilt every frame from lambdas. There is no pass class hierarchy.

```csharp
var targets = default(SceneTargets);

graph.AddPass(
    "Sky",
    pass =>
    {
        targets = new SceneTargets(pass.CreateTexture("Scene color", colorDesc), pass.CreateTexture("Scene depth", depthDesc));
        pass.WriteColor(targets.Color, LoadOp.Clear, black);
        pass.WriteDepth(targets.Depth, LoadOp.Clear);
    },
    context =>
    {
        context.Commands.SetPipeline(pipelines.Get(skyPipeline));
        context.Commands.SetConstantBuffer(frameConstants);
        context.Commands.PushConstants(skyConstants);
        context.Commands.Draw(3, 1, 0, 0);
    });
```

- `AddPass(name, declare, execute)` runs the declare lambda immediately, so a reference captured in one pass is set before the next `AddPass` reads it. The execute lambda runs later inside the executor.
- Graphics passes need no rendering boilerplate. The executor opens `BeginRendering` with the declared color and depth attachments, their load operations, and clear values, which sets the full-target viewport and scissor before execute runs.

| Decision | Reason |
|---|---|
| The compiler tracks state, writers, and dependencies per subresource, one mip of one layer. | Shadow cascades render into separate layers of one array in separate passes, so a barrier, a culling dependency, or an unwritten-read check on the whole texture would wait on, keep alive, or reject the wrong pass. |
| A read that covers an unwritten transient layer throws `UnwrittenResourceException`, while an unwritten layer of an import is moved from the import's initial state, with `Discard` when that layout is `Undefined`. | A transient has no contents until a pass writes it, so such a read is a declaration mistake. An import's contents belong to the caller, who states them through the initial state. |
| Barriers merge mips within a layer first, then identical mip runs across adjacent layers. | `SubresourceRange` is a rectangle of mips by layers, and this order yields one barrier for the common cases of a whole mip chain and of every layer of a single-mip array. |
| Depth attachments take any layer of mip 0, and color attachments stay at mip 0 of layer 0. | `DepthAttachment.Layer` exists for cascades. `ColorAttachment` has neither a mip nor a layer, so the executor rejects other color subresources rather than render into the wrong one. |
| The whole-texture view's dimension follows the texture: `Cube`, `Texture2DArray` for a multi-layer `Texture2D`, or `Texture2D`. | `ResolveBindless` returns one view per texture, and a `Texture2D` view would expose only layer 0 of an array. |

### Declaration

`RenderGraph` owns the texture, buffer, and pass lists. `ImportTexture(name, texture, desc, initial, final)`, `ImportBuffer(name, buffer, desc, initial, final)`, and `PassBuilder.CreateTexture` and `CreateBuffer` append to them, and the returned `TextureRef` or `BufferRef` holds the index into that list. A null final state leaves the import in whatever state the graph ends it in, which the executor reports for the next frame. A `TextureRef(Index, MipLevel, Layer)` from either call covers every mip and every layer (`MipLevel` is `TextureRef.AllMips` and `Layer` is `TextureRef.AllLayers`, both -1). `SelectMip(level)` narrows it to one mip and `SelectLayer(layer)` to one layer, and the two combine. `Describe()` copies the lists into a `GraphDescription(Textures, Buffers, Passes)`, which is everything the compiler reads.

| Description type | Contents |
|---|---|
| `GraphTexture(Name, Desc, Import)` | `Import` is a `TextureImport(Texture, Initial, Final)`, or null for a transient. |
| `GraphBuffer(Name, Desc, Import)` | `Import` is a `BufferImport(Buffer, Initial, Final)`, or null for a transient. |
| `GraphPass(Name, Textures, Buffers, Colors, Depth, HasSideEffects, Execute)` | `Textures` and `Buffers` are `GraphTextureUse(TextureRef, TextureAccess)` and `GraphBufferUse(BufferRef, BufferAccess)` in declaration order. |

`TextureAccess(Sync, Access, Layout)` and `BufferAccess(Sync, Access)` are the states. `PassBuilder` maps each call to one.

| Call | Sync | Access | Layout | Attachment |
|---|---|---|---|---|
| `ReadTexture(texture, stages)` | `stages`, `PixelShading` by default | `ShaderResource` | `ShaderResource` | none |
| `WriteColor(texture, load, clearColor)` | `RenderTarget` | `RenderTarget` | `RenderTarget` | color, one mip of one layer |
| `WriteDepth(texture, load, clearDepth)` | `DepthStencil` | `DepthStencilWrite` | `DepthStencilWrite` | depth, mip 0 of one layer, with a clear depth of 0 by default |
| `ReadDepth(texture)` | `DepthStencil` | `DepthStencilRead` | `DepthStencilRead` | read-only depth, mip 0 of one layer, with `LoadOp.Load` |
| `ReadWriteStorage(texture)` | `ComputeShading` | `UnorderedAccess` | `UnorderedAccess` | none |
| `CopySource(texture)` | `Copy` | `CopySource` | `CopySource` | none |
| `CopyDest(texture)` | `Copy` | `CopyDest` | `CopyDest` | none |
| `ReadBuffer(buffer, stages)` | `stages` | `ShaderResource` | | none |
| `ReadIndexBuffer(buffer)` | `IndexInput` | `IndexBuffer` | | none |
| `WriteBuffer(buffer)` | `ComputeShading` | `UnorderedAccess` | | none |
| `CopySource(buffer)` | `Copy` | `CopySource` | | none |
| `CopyDest(buffer)` | `Copy` | `CopyDest` | | none |

`MarkSideEffects()` marks the pass as never culled. Attachment calls bind one mip of one layer, and their use and barrier cover only that subresource. A reference covering every mip attaches mip 0, and one covering every layer attaches layer 0. `WriteColor` records the attached mip and layer in `GraphColorAttachment(Texture, MipLevel, Layer, Load, ClearColor)`. `WriteDepth` and `ReadDepth` record the attached layer in `GraphDepthAttachment(Texture, Layer, Load, ClearDepth, ReadOnly)` and throw `ArgumentOutOfRangeException` for a reference narrowed to a mip other than 0. A second depth call in one pass replaces the first attachment.

### Compile

`RenderGraphCompiler.Compile(GraphDescription)` is a static pure function with no GPU dependency. It returns `CompiledGraph(Passes, FinalBarriers, TransientTextures, TransientBuffers, TextureEndStates, BufferEndStates)`, where each `CompiledPass(Name, Barriers, Attachments, Execute)` is a surviving pass in declaration order. It validates and culls in one walk over the passes in declaration order, then walks the survivors to derive barriers, attachments, and transient lifetimes. Declaration order is execution order, and reordering waits until a profile asks for it.

**Reads and writes.** A use writes when its access includes `RenderTarget`, `DepthStencilWrite`, `UnorderedAccess`, or `CopyDest`. Every other use reads. `ReadWriteStorage` therefore counts as a write, so a compute pass may start a fresh storage texture.

**Subresources.** A texture subresource is one mip of one layer, with the flat index `layer * MipLevels + mip`. A use covers the subresources its reference covers, visited layer by layer and mip by mip within each layer. Every rule below applies per subresource, and each buffer is one subresource.

**Validation.** Writers are tracked per subresource. A read of a transient subresource that no earlier pass writes throws `UnwrittenResourceException` with `Pass` and `Resource`, whether or not the reading pass survives culling, so a whole-texture read of a transient array throws when any layer is unwritten. An import's subresources hold whatever the caller left in them, so reading an unwritten layer of an import is valid. A pass that uses the same subresource, or the same buffer, more than once throws `InvalidOperationException`, because one barrier batch cannot move a subresource into two states. Different layers of one texture in one pass are separate subresources, so a pass may sample one layer while it renders into another.

**Culling.** A pass depends on the last earlier writer of every subresource it uses, so a write to one layer never keeps alive the writer of another layer. The exception is a color or depth attachment write with `LoadOp.Clear` or `LoadOp.DontCare`, which replaces the contents and so depends on nothing. The roots are passes with side effects and passes that write an imported resource. Every pass reachable from a root through its dependencies survives, and the rest are culled.

**Subresource state.** The compiler tracks each texture subresource and each buffer as a producer state and a reader state. The producer is the last write, the last layout transition, or the import's initial state. The readers are the union of the read stages and accesses made visible since the producer, and they are empty when both are none. A transient starts with both in `Undefined` with no stages. Every subresource of an import starts with its initial state as the producer, and also as the readers when the initial access is a read.

| Next use | Barrier | New state |
|---|---|---|
| Read in the current layout, stages and accesses already among the readers | none | unchanged |
| Read in the current layout, otherwise | from the producer | readers gain the use |
| Read in another layout | from the readers, or the producer when there are none | producer and readers become the use |
| Write | from the readers, or the producer when there are none | producer becomes the use, readers empty |

A layout transition counts as the producer, so a later read in the same layout waits on the stage that performed the transition rather than on the original writer. That keeps an unbroken execution dependency chain on Vulkan, where a barrier whose source stage is the writer's stage does not wait for a transition that a later barrier performed. Every write after a write emits a barrier, which covers storage after storage, render target after render target, and copy after copy.

**Barrier batches.** Each surviving pass gets one `GraphBarriers` batch, ordered by the pass's declared uses. Within one layer, adjacent mips that make the same transition merge into one run. Then a run merges into the run of the previous layer when both make the same transition over the same mips, so one `GraphTextureBarrier` carries a `SubresourceRange` over a run of mips across a run of layers. Merging stops at the first layer whose runs differ, because a `SubresourceRange` is a rectangle of mips by layers. `Discard` is set whenever the layout before is `Undefined`, which is every transient subresource's first use and every unwritten layer of an import whose initial layout is `Undefined`. A depth write to layer 2 of an `Undefined` four-layer import followed by a whole-texture read therefore emits three barriers: layers 0 and 1 discarded from `Undefined`, layer 2 from the depth write, and layer 3 discarded from `Undefined`. Buffer barriers whose before state has no stages and no access are dropped, so a transient buffer's first use emits nothing.

**Final barriers.** After the last pass, an import with a final state moves every subresource into it, emitting nothing for a subresource already in exactly that state or in a read state its readers cover. An import with a null final state whose subresources all end in one state reports that state in `TextureEndStates` or `BufferEndStates` and emits nothing. That state is the readers when there are any, so a texture read at pixel and compute stages reports both. When its subresources end in different states, the compiler moves every subresource into the state of the texture's last declared use in the last surviving pass that uses it, and reports that state. Final barriers merge mips and layers the same way as a pass's batch, and they list textures, then buffers, in graph order.

**Attachments.** A surviving pass with color or depth attachments gets `PassAttachments(Colors, Depth, Size)` with the colors in declaration order, the depth attachment with its layer, and the size of the attached mip of the first color, or of mip 0 of the depth texture when there is no color. Any other pass has null attachments.

**Transients.** `TransientTextures` and `TransientBuffers` list every transient that a surviving pass uses, in graph order, with its name, descriptor, and the compiled indices of the first and last pass that use it. Transients used only by culled passes are left out.

### Execution inputs

`PassContext` hands the execute lambda the command list as `Commands`, and its `ResolveTexture`, `ResolveBuffer`, and `ResolveBindless` methods read the frame's `GraphResourceTable`, which only the executor reads directly. The executor builds the table from the description and fills it with `SetTexture(index, texture, shaderResourceView)` and `SetBuffer(index, buffer)`. The three resolve methods throw `InvalidOperationException` naming the resource when the entry or the whole-texture view was never set. `ResolveBindless` returns the whole-texture view even for a reference narrowed to one mip or one layer.

### Transient pool

`TransientPool<TDesc, TResource>(create, destroy, maxIdleFrames)` is pure and owns no GPU code. `Acquire(desc)` returns an idle resource whose descriptor is equal under default equality, or calls `create`. A resource acquired in a frame is in use until the next `BeginFrame`, so two acquires of one descriptor in one frame return two resources. `BeginFrame` returns the previous frame's resources to idle and calls `destroy` on every idle resource last acquired more than `maxIdleFrames` frames before the frame it starts, so a resource survives `maxIdleFrames` unused frames and is destroyed at the start of the next one. `DestroyAll` destroys every idle and in-use resource and empties the pool, so a second call destroys nothing.

### Execute

`RenderGraphExecutor(IGpuDevice device)` keeps one pool of textures and one of buffers, each with three idle frames. The pool key is `TransientKey<TDesc>(Name, Desc)`, so a reused resource always carries the debug name it was created with. `Execute(graph, commands)` runs once per device frame, between `BeginFrame` and `EndFrame`.

1. It compiles `graph.Describe()`.
2. It throws `NotSupportedException` when any surviving pass attaches a color mip or color layer other than 0, because `ColorAttachment` has neither a mip nor a layer. The check runs before any resource is acquired or command recorded.
3. It reads the completed timestamps, which Per-pass timings describes.
4. It starts a frame on both pools, which destroys transients idle for more than three frames through `IGpuDevice.Release`.
5. It fills a `GraphResourceTable` with every import's handle and with a pooled resource for every transient in `TransientTextures` and `TransientBuffers`.
6. Each texture that any pass of the description uses in the `ShaderResource` layout gets a whole-texture shader resource view over every mip and every layer in the texture's format. The view is `TextureViewDimension.Cube` for a `Cube` texture, `Texture2DArray` for a `Texture2D` texture with more than one layer, and `Texture2D` otherwise, so a shader declares an array as `Texture2DArray` even when it reads one layer. Transient views are cached per `TextureHandle` and released with their texture when the pool destroys it. Import views are cached per `TextureHandle` and released once that handle has gone more than three executions without being imported.
7. For each compiled pass, it records one `ICommandList.Barrier` call for the pass's batch, skipped when the batch is empty, then `BeginEvent` with the pass name and the pass's first timestamp. A pass with attachments opens `BeginRendering` with a `ColorAttachment` per compiled color and a `DepthAttachment` for the compiled depth, all with `StoreOp.Store`, their load operations and clear values, and `ReadOnly` and `Layer` from the graph's depth attachment, over the render area from `(0, 0)` at `PassAttachments.Size`. The execute lambda then runs with the `PassContext`, followed by `EndRendering` for a graphics pass, the second timestamp, and `EndEvent`.
8. After the last pass it records the final barriers in one more `Barrier` call.
9. It records the end state of every import listed in `TextureEndStates` and `BufferEndStates`, keyed by the imported handle.

`FindEndState(TextureHandle)` and `FindEndState(BufferHandle)` return the state the last `Execute` left an import with a null final state in, and null for any other handle. Each `Execute` replaces the whole set. Callers pass `FindEndState(handle)` as the next frame's initial state for history and other persistent resources.

`Dispose` destroys every pooled transient with its cached view and releases every cached import view. Releases go through the device's release queue, so disposing while a frame is in flight is safe.

Transient memory aliasing and async compute are not part of the graph until a profile asks for them.

### Per-pass timings

The executor times the first `TimestampQueries.Capacity / 2` surviving passes of each `Execute`, which is 128 passes. Pass `i` writes `WriteTimestamp(2i)` right after its `BeginEvent` and `WriteTimestamp(2i + 1)` right before its `EndEvent`, so the pair encloses the pass's `BeginRendering`, execute lambda, and `EndRendering`, and excludes its barrier batch. Passes past the limit run untimed. A second `Execute` in one device frame would write the same timestamp slots again, which `WriteTimestamp` forbids.

Each `Execute` records the timed pass names under `commands.FrameNumber` in a `PendingPassNames`. At the start of the next `Execute` it reads `IGpuDevice.CompletedTimestamps`. When names exist for that `FrameNumber`, it sets `LastTimings` through `PassTimings.FromTimestamps`, and otherwise `LastTimings` keeps its previous value. `LastTimings` is empty until a frame that ran `Execute` has completed, and it lags the current frame by two device frames. Pairing names with ticks by frame number keeps a device frame without an `Execute`, such as an atlas upload frame, from shifting the pairing. The skipped fence value that `WaitIdle` causes on Direct3D 12 has the same effect.

- `PendingPassNames` is pure. `Record(frameNumber, names)` appends a frame's names in ascending frame number order. `Take(frameNumber)` returns the names recorded for that frame, or null when none were, and forgets that frame and every older one, which bounds the queue at the frames in flight.
- `PassTimings.FromTimestamps(passNames, ticks, periodNanoseconds)` in `SharpCraft.Engine.Rendering.Gpu` returns one `PassTiming(Name, Milliseconds)` per pass, `(end - begin) * periodNanoseconds / 1e6` from ticks `2i` and `2i + 1`. An end tick below its begin tick reports 0 ms, because some GPUs resolve timestamps slightly out of order. Fewer than `2 * passNames.Count` ticks throws `ArgumentException`, and extra ticks are ignored.
- `GpuTimingsHud` in `SharpCraft.Client.UI` is an `IHud` named "GPU Timings" over a `Func<IReadOnlyList<PassTiming>>`, which the renderer binds to `LastTimings`. Each draw shows one row per pass with its name and milliseconds to two decimals, then a separator and the total. It draws through `IGui` only, in a window first placed below the diagnostics HUD.

## Atmosphere

`AtmosphereLutGraphPass` in `SharpCraft.Engine.Rendering.Frame` renders the three lookup tables of Hillaire's sky and atmosphere model (Hillaire, "A Scalable and Production Ready Sky and Atmosphere Rendering Technique", EGSR 2020). The transmittance LUT holds the transmittance from a point to the top of the atmosphere. The multiple-scattering LUT holds the luminance that all scattering orders above the first add at a point, per unit of sun illuminance. The sky-view LUT holds the pre-exposed sky luminance around the viewer. `SceneRenderer` adds the LUT passes right after it creates the `ScenePass`. The IBL bake follows them and captures the sky-view LUT into the environment cube, so the reflected sky is the drawn sky, as described in Image-based lighting. The sky pass reads the sky-view LUT and clamps every channel at `HalfPrecisionSceneCeiling`. The aerial perspective passes run after the terrain and its static meshes and before the sun.

| Decision | Reason |
|---|---|
| The transmittance LUT is 256 by 64, the multiple-scattering LUT 32 by 32, and the sky-view LUT 192 by 108, all `Rgba16Float`. | These are Hillaire's sizes. Half precision keeps the transmittance within 1/2048 relative and the pre-exposed luminance within the half-precision range, at half the bandwidth of `Rgba32Float`. |
| The LUTs are pixel passes on `fullscreen_vs` rather than compute passes. | The executor creates only sampled views for transients and attaches only mip 0 of layer 0, so pixel passes into single-mip transients need no graph change, as the local exposure pyramid already does. |
| All three LUTs are recomputed every frame. | They cost little, the sky view follows the sun every frame anyway, and edits to the HUD's scales apply at once with no change schedule. |
| The viewer sits at the fixed altitude `VIEWER_ALTITUDE`, 1 m above `PLANET_RADIUS`. | World heights span 256 m, under a quarter of the 1,200 m aerosol scale height. |
| The ground albedo is 0. | The ground under the sky is the world's terrain, which the scene draws and lights itself. |
| The sky view stores luminance times the pre-exposure. | Every texel then stays in the half-precision display range at any sun elevation. |
| The aerosol scattering coefficient is `BETA_AEROSOL`, 4.996e-5 per meter. | `BETA_AEROSOL` makes the vertical optical depth in green 0.21, the `DaylightModel.ClearSkyOpticalDepth` that sets the sun's direct illuminance, so the sky and the sun describe one atmosphere. The zenith ratio is then 7.3, inside conformance test T7. |
| Every march places its samples at the midpoints of segments whose ends lie at `rayLength * (i / n)^2`. | Short segments near the start resolve the 1,200 m aerosol scale height. |
| Each march segment integrates the in-scattering analytically, `S * (1 - exp(-extinction * length)) / extinction`, with the series `S * length * (1 - x / 2)` below an optical depth of 1e-4. | The analytic form conserves energy at any step length, and the series keeps a vacuum finite. |
| Ray geometry works on the radius, the zenith cosine, and the altitude, with `r^2 - R^2` computed as `(r - R)(r + R)`. | Squared radii near 4e13 m^2 carry an absolute float error of about 4e6 m^2, a third of `r^2 - R^2` for a viewer 1 m up. |

### The model

`SampleAtmosphereMedium(altitude, constants)` returns the medium at an altitude, clamped at 0, from the existing profiles. Rayleigh scattering is `BETA_RAYLEIGH * DensityRayleigh * RayleighScale`. Aerosol scattering is `BETA_AEROSOL * DensityMie * MieScale`, and its extinction is that times `MIE_ABSORPTION_RATIO`. Ozone absorbs `BETA_OZONE * DensityOzone * OzoneScale` and does not scatter. The extinction is the sum of the three.

`IntegrateScatteredLuminance(origin, direction, toSun, maxDistance, sampleCount, constants)` returns `ScatteredLuminance(Luminance, Transmittance)`, the in-scattered luminance per unit of sun illuminance and the transmittance of the marched segment. The march ends at the planet or the top of the atmosphere, whichever is nearer, capped at `maxDistance`. Each sample adds the sun's light through `SampleTransmittanceLut` toward the sun times the Rayleigh scattering with `PhaseRayleigh` and the aerosol scattering with `PhaseMie` at `MieG`, plus `SampleMultipleScatteringLut` times the total scattering. `IntegrateIsotropicScattering` is the variant the multiple-scattering pass uses, as in Hillaire's section 5.5. It replaces both phase functions with the isotropic `1 / (4 PI)`, drops the multiple-scattering term, marches to the end of the atmosphere, and also returns the transfer, the integral of the scattering coefficient times the transmittance. `IntegrateTransmittance(radius, cosZenith, sampleCount, constants)` returns the transmittance from a point to the top of the atmosphere. `UNBOUNDED_DISTANCE`, 1e9 m, leaves a march uncapped.

### LUT parameterizations

Each LUT maps its parameters to `[0, 1]` and then to texel centers, `0.5 / size + x * (1 - 1 / size)`, so a parameter at either end of its range lands on the center of an edge texel.

| LUT | u | v | Sampling |
|---|---|---|---|
| Transmittance | `(d - dMin) / (dMax - dMin)`, where `d` is the distance to the top of the atmosphere, `dMin = Rt - r`, and `dMax = rho + H` | `rho / H`, where `rho = sqrt(r^2 - R^2)` and `H = sqrt(Rt^2 - R^2)` | `SampleTransmittanceLut(index, radius, cosZenith)` returns 0 for a ray that hits the planet. |
| Multiple scattering | `sunCosZenith * 0.5 + 0.5` | `(r - R) / ATMOSPHERE_HEIGHT` | `SampleMultipleScatteringLut(index, radius, sunCosZenith)`. |
| Sky view | The view azimuth relative to the sun's azimuth over `[0, PI]`, or 0 when either direction is vertical | `0.5 - 0.5 * sign(a) * sqrt(abs(a) / (PI / 2))`, where `a` is the angle above the viewer's horizon, the tangent to the planet at 1 m, so the horizon is `v = 0.5` and the zenith `v = 0` | `SampleSkyViewLut(index, direction, toSun)`. v is not remapped to texel centers. |

`R` is `PLANET_RADIUS`, `Rt` is `ATMOSPHERE_RADIUS`, and `r` is the radius of the point. The transmittance mapping is the one of Bruneton and Hillaire. It covers only rays that miss the planet and gives the horizon more texels than the zenith. All three samplers use `SamplerLinearClamp` with `SampleLevel` 0, and the shader holds the LUT sizes as constants.

### Atmosphere LUT passes

`AtmosphereLutGraphPass.Add(ScenePass scene)` returns `AtmosphereLuts(Transmittance, MultipleScattering, SkyView)`. Each pass creates its transient with `RenderTarget` and `ShaderResource` usage, declares `ReadTexture` on the earlier LUTs it samples, writes its LUT with `LoadOp.DontCare`, resolves those LUTs' bindless indices into `AtmosphereConstants` in the execute lambda, and draws 3 vertices with `fullscreen_vs`, the pass's pixel shader, `Rgba16Float`, `CullMode.None`, `BlendMode.Opaque`, and no depth. The LUTs are transients, so the passes are culled unless a later pass reads them.

| Pass | Texture | Reads | Pixel shader |
|---|---|---|---|
| Atmosphere transmittance | "Transmittance LUT", 256 by 64 | none | `atmosphere_transmittance_ps` integrates the transmittance in 40 steps. |
| Atmosphere multiple scattering | "Multiple scattering LUT", 32 by 32 | transmittance | `atmosphere_multiple_scattering_ps` runs `IntegrateIsotropicScattering` in 20 steps along 64 directions on a fixed 8 by 8 grid of the sphere, uniform in azimuth and in the cosine of the zenith angle, and stores `L2 / (1 - fms)`, where `L2` and `fms` are the mean luminance and transfer. |
| Atmosphere sky view | "Sky view LUT", 192 by 108 | transmittance, multiple scattering | `atmosphere_sky_view_ps` runs `IntegrateScatteredLuminance` in 32 steps from the viewer and stores the luminance times `SunIlluminance`, with no sun disk. |

`AtmosphereLutGraphPass.CreateConstants(context)` fills `AtmosphereConstants` with both LUT indices at 0. `ToSun` is the negated normalized `FrameConstantsUpload.ResolveSunDirection`, which falls back to a straight-down sun. `SunIlluminance` is the sun's color times `DaylightModel.ExtraterrestrialIlluminanceLux` times `Lighting.PreExposure`, or 0 without a sun. `MieG` and the three scales come from `RenderContext.Atmosphere`. `AtmosphereLutRecorder` adds each pass with the indices of the LUTs it reads.

### Atmosphere tests

`AtmosphereLutRig` in `RhiGpu` runs one frame whose graph holds `AtmosphereLutGraphPass` over a context from `RenderContextBuilder` with a white sun in the XY plane at a given elevation, the pre-exposure the builder derives from it, and given atmosphere settings. A compute pass then runs the `AtmosphereLutProbe.hlsl` entry of each query, with `AtmosphereConstants` and the resolved LUT indices bound at `b1`, and stores each `float4` at its own offset of an imported raw buffer, which a last pass copies to a `Readback` buffer. `CSTransmittance` samples the transmittance at a radius and zenith cosine, `CSSkyView` the sky view along a direction, `CSIntegration` runs `IntegrateScatteredLuminance` in 32 steps along a direction times `SunIlluminance`, `CSIlluminance` integrates `SampleSkyViewLut` over 4096 cosine-weighted Hammersley directions of the upper hemisphere into `PI` times the mean, and `CSCapture` stores `CaptureSkyRadiance` along a direction with a night sky luminance. The mirror is `AtmosphereLutProbeConstants(Direction, OutputIndex, Radius, CosZenith, SkyViewIndex, OutputOffset, NightSkyLuminance)`. `RecordWithSkyView(context, record)` renders the LUTs the same way and calls `record` with the command list and the sky-view LUT's heap index in a compute pass that reads it, which is how `EnvironmentLightingTests` bakes over a real sky view.

| Test class | Proves | Tolerance |
|---|---|---|
| `AtmosphereLutTests` | From the ground toward the zenith, the transmittance equals `exp(-(betaR * HR * (1 - exp(-100000 / HR)) + betaA * 1.11 * HM * (1 - exp(-100000 / HM)) + betaO * 15000))` per channel, the closed form of the exponential and tent profiles. Toward the horizon every channel is lower than toward the zenith and blue is lower than red. With all three scales at 0, the transmittance is 1 at Faker radii and zenith cosines and the sky view is 0 in Faker directions. At 8 Faker directions 5 to 85 degrees above the horizon, under a Faker sun 5 to 80 degrees up, the sky view matches `CSIntegration` per channel. | 1%, strict, 1e-3 and 1e-6, 3% |
| `SkyViewLutTests` | Every case measures the sky view with the pre-exposure divided out. The zenith sun outshines the sky's illuminance 3 to 11 times, conformance test T7 in `docs/rendering/physical-units-spec.md`, and the sky matches `DaylightModel.DiffuseHorizontalIlluminance` within a factor of 2. At the horizon the sky outshines the direct beam, and the sky's illuminance falls from 60 to 10 degrees. Looking at the sun, the pre-exposed sky stays within half precision at 0.5, 5, 20, 45, and 90 degrees and is dimmer than the pre-exposed solar disk at 5, 20, 45, and 90 degrees. The zenith stays blue dominant at 0, -3, and -6 degrees, and its luminance never rises as the sun sets from 10 to -12 degrees. | The stated ranges, strict ordering |
| `SkyPassTests` | Rendered through `AtmosphereLutGraphPass` and `SkyGraphPass` into an imported 33 by 33 `Rgba16Float` target, with a camera at the origin and a white sun in the XY plane. With all three scales at 0, a Faker sun 10 to 80 degrees up, and a Faker adapted exposure of 1 to 100, every texel equals `NightSkyRadiance` along its view ray. With the sun at the zenith, the camera looking at it, and an adapted exposure 1e4 times `DaylightModel.PreExposure`, every channel of every texel lies in [0, `HalfPrecisionSceneCeiling`]. Looking along a Faker direction 5 to 85 degrees up under a Faker sun 10 to 80 degrees up, the center texel equals `AtmosphereLutRig`'s sky view along that direction plus `NightSkyRadiance`. | 1e-3 relative, the stated range, 2% |

The integration matches the pass's 32 steps, so the 3% bound measures the sky view's parameterization and filtering, whose largest deviation over 200 directions is 1.4%. The measured zenith ratio is 7.3, and the zenith sky illuminance is 14.2 klx against the model's 12.1 klx.

### Aerial perspective

`AerialPerspectiveGraphPass` in `SharpCraft.Engine.Rendering.Frame` hazes the scene with Hillaire's aerial perspective volume, stored as a 2D atlas. The atlas is a 1024 by 32 `Rgba16Float` transient named "Aerial perspective" that holds 32 depth slices of 32 by 32 texels side by side. Texel (x, y) belongs to slice `s = x / 32` and to the screen uv `((x % 32 + 0.5) / 32, (y + 0.5) / 32)`. Slice `s` stores the in-scattered luminance, single plus multiple scattering, times `AtmosphereConstants.SunIlluminance` in rgb and the mean of the rgb transmittance in alpha, both from the camera to `(s + 1) * 128` m along the view ray through that uv. `SceneRenderer` adds it after the terrain and its static meshes and before the sun, the opaque snapshot, and the water, and hands the atlas to the water through `WaterDraw.AerialPerspective`.

The view ray points from `CameraPosition` to the point that `FrameConstants.InverseViewProjection` maps the uv's NDC at depth 0.5 to, as the volumetric march builds it. The march starts at the viewer origin `(0, VIEWER_RADIUS, 0)` and runs `IntegrateScatteredLuminance` in 32 steps with the slice distance as its maximum distance. A ray below the horizon has its y component clamped to 0 and is renormalized, and a ray straight down marches along +X.

| Decision | Reason |
|---|---|
| The volume is a 2D atlas rather than a 3D texture or a texture array. | The RHI has no 3D textures, and the executor attaches only layer 0 of an array as a color target. |
| 32 slices of 128 m reach 4096 m. | The render distance slider tops out at 32 chunks, 512 m, so every visible surface lies inside the volume. |
| One full-screen composite hazes the scene instead of code in every opaque shader. | It hazes terrain, static meshes, and anything else in the scene depth in one pass. |
| `water_ps` applies aerial perspective to its own color. | The water binds no depth and blends over a scene whose opaque texels the composite has already hazed, so the composite cannot reach the water. |
| Each atlas texel integrates from the camera to its slice distance on its own. | Every slice then equals the direct integration over its distance, at 32 steps for each of the 32,768 texels. |
| A ray below the horizon marches horizontally. | The viewer sits 1 m above the planet, so a downward ray hits the planet within meters and would leave every surface below the camera unhazed. |
| The atlas pass and the composite are separate sources, `Passes/AerialPerspectiveLut.hlsl` and `Passes/AerialPerspective.hlsl`. | SPIR-V allows one push-constant block per module, and the two passes push different constants. |

`Common/AerialPerspective.hlsli` reads the atlas.

- `SampleAerialPerspective(atlasIndex, uv, distance)` takes `w = distance / 128 - 1`. A `w` below 0 lerps from `(0, 0, 0, 1)` at `w = -1` to slice 0. Otherwise it lerps slices `floor(w)` and `floor(w) + 1`, both clamped to slice 31, so any distance past 4096 m reads slice 31. Inside a slice the uv is clamped half a texel from the slice's edges, so bilinear filtering never reads the neighboring slice, and the sample goes through `SamplerLinearClamp` with `SampleLevel` 0.
- `ApplyAerialPerspective(color, sample)` returns `color * sample.a + sample.rgb`.

`AerialPerspectiveDraw(Targets, Luts)` holds the scene targets and the frame's `AtmosphereLuts`. `AerialPerspectiveGraphPass.Add(scene, draw)` adds two passes and returns the atlas, which `WaterDraw` takes.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Aerial perspective LUT | Creates the atlas with `RenderTarget` and `ShaderResource` usage, `ReadTexture` on the transmittance and multiple-scattering LUTs, and `WriteColor` on the atlas with `DontCare`. | `fullscreen_vs`, `aerial_perspective_lut_ps`, `Rgba16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with the frame constants at `b1` and `AtmosphereLutGraphPass.CreateConstants` with both LUT indices resolved. |
| Aerial perspective | `ReadTexture` on the atlas and the scene depth, and `WriteColor` on the scene color with `Load`. | `fullscreen_vs`, `aerial_perspective_ps`, `Rgba16Float`, `CullMode.None`, `Transmittance`, no depth | One full-screen triangle with the frame constants at `b1` and `AerialPerspectiveConstants` with the atlas and depth views. |

`aerial_perspective_lut_ps` derives its slice and uv from `SV_Position`. `aerial_perspective_ps` loads the scene depth at `SV_Position` and returns `(0, 0, 0, 1)` for a sky texel at depth 0. Otherwise it reconstructs the world position from the pixel's NDC and depth through `InverseViewProjection`, takes its distance from `CameraPosition`, and returns `SampleAerialPerspective` at the pixel's uv with `S` capped per channel at `HalfPrecisionSceneCeiling * (1 - T)`, which the `Transmittance` blend turns into `scene * T + S`. The opaque passes clamp the scene color at the ceiling, so the cap keeps the blended sum at or below it.

#### Aerial perspective tests

`AerialPerspectiveRig` in `RhiGpu` runs one frame over an `AerialPerspectiveScene(Context, ClearColor, ClearDepth, Queries)`. A "Scene" pass clears an imported `Rgba16Float` scene color at the camera's screen size and a `D32Float` depth with `ShaderResource` usage, then the frame adds `AtmosphereLutGraphPass` and `AerialPerspectiveGraphPass`. A compute pass runs the `AerialPerspectiveProbe.hlsl` entry of each query with `AtmosphereConstants` and the resolved LUT indices bound at `b1`, and the rig returns the scene texels and the probe values. `CSSample` stores `SampleAerialPerspective` at a uv and distance. `CSIntegration` stores `IntegrateScatteredLuminance` in 32 steps from the viewer along a direction over a distance, times `SunIlluminance`, with the mean transmittance in alpha. The mirror is `AerialPerspectiveProbeConstants(Direction, OutputIndex, Uv, Distance, AtlasIndex, OutputOffset)`.

`AerialPerspectiveTests` uses a 64 by 64 reversed-Z camera at a Faker position 60 to 70 m up with a Faker heading and a pitch of -20 to 20 degrees, a Faker sun 10 to 60 degrees up, and a Faker pre-exposure of 2e-5 to 5e-5. The test computes each expected ray direction in C# from the camera's inverse view-projection with the same horizon clamp.

| Case | Proves | Tolerance |
|---|---|---|
| A sample at distance 0 at a Faker uv | It returns `(0, 0, 0, 1)`. | 1e-3 |
| A sample at `(s + 1) * 128` m for a Faker slice and a Faker texel-center uv | Its rgb matches `CSIntegration` along the texel's ray over that distance, and its alpha matches the mean transmittance. | 3% per channel, 1e-3 |
| Samples along one ray from 0 to 4096 m in 64 m steps | The in-scatter never decreases in any channel and the transmittance never increases. | Non-strict ordering |
| A scene color cleared to a Faker color `c` over a depth cleared to a Faker depth 200 to 3000 m away | Every texel's color equals `c * T + S`, with `S` and `T` sampled through the probe at that texel's uv and distance. | 3e-3 |
| The same scene over a depth cleared to 0 | Every texel keeps `c`. | 1e-3 |
| The scene over depth with the Rayleigh, Mie, and ozone scales at 0 | Every texel keeps `c`. | 1e-3 |

The composite cases compare color only, because the `Transmittance` blend also applies to the scene color's alpha.

## Shadows

The RHI renderer shadows the sun with cascaded shadow maps filtered by PCSS. The cascades render into one `D32Float` texture array with a layer per cascade, sampled through `SamplerShadowCompare`.

The top Decisions table holds the cascade depth convention, the caster pipeline, the shadow map's lifetime, and when a frame casts sun shadows.

| Decision | Reason |
|---|---|
| `ShadowMap.WriteViewConstants` allocates the cascade's view constants. | The execute lambda has no device, and the shadow map already holds the device that owns it. |
| `Common/Shadows.hlsli` biases the receiver by `max(0.0006 * (1 - cos), 0.0001)`, and the caller offsets the receiver along its normal by `CascadeSplits[layer] * 0.0016` meters before the light-space transform. | With the normal offset, that bias keeps flat ground at most 0.0011 shadowed between 30 and 80 degrees of sun elevation while ground under a block reads 1. |
| `SelectShadowCascade` compares the receiver's view depth, not its camera distance, with `CascadeSplits`. | `ShadowCascades.Compute` fits each cascade to a slice bounded by view depths, so the split basis must match. With the camera distance, a receiver near a screen corner, whose distance exceeds its depth by up to about 1.7 times at a 70 degree field of view and a 16:9 aspect, falls to the next, coarser cascade. |

### Cascades

`ShadowMapSettings` in `SharpCraft.Engine.Rendering.Shadows` holds the renderer's values, which are `CascadeCount` 4, `MapSize` 2048 texels, and `ShadowDistance` 300 meters.

`ShadowCascades.Compute(view, projection, lightDir, shadowDistance, shadowMapSize, cascadeCount, lambda = 0.6)` returns a `Result(LightSpaceMatrices, SplitDepths, PenumbraScales, DepthRanges)` with one entry per cascade.

- It recovers the camera's near plane, vertical field of view, and aspect from the reversed-Z infinite projection. Split `i` of `n` lies at `lambda * near * (far / near)^p + (1 - lambda) * (near + (far - near) * p)` with `p = (i + 1) / n` and `far = shadowDistance`, so the last split is the shadow distance.
- Each cascade fits a bounding sphere around its view-frustum slice, with the radius `r` rounded up to a sixteenth of a meter. The light camera looks at the sphere's center from `center - lightDir * 2r` through an orthographic box of half extent `r` and depth range `[0, 4r]`, so every slice corner projects inside [-1, 1] in X and Y.
- The matrix is translated so the projected world origin lands on the texel grid of a `shadowMapSize` map, which keeps the shadows still while the camera moves.
- `DepthRanges` holds `4r`, the meters the cascade's depth spans, and `PenumbraScales` holds `PenumbraScale(r)`.

`Compute` gives conventional depth. `ComputeReversedDepth(camera, lightDir)` returns `Compute`'s result for the camera's view and projection at the `ShadowMapSettings` distance, map size, and cascade count, with every light-space matrix post-multiplied by the depth flip `z' = w - z`. A point on the light's near plane maps to depth 1, the cascade center to 0.5, and the far end of the range to 0, while X and Y equal `Compute`'s.

### Common/Shadows.hlsli

`Common/Shadows.hlsli` filters the cascades in reversed depth with 16 blocker search samples, 32 filter samples, an 8-texel search radius, a penumbra clamp of 1 to 8 texels, and the slope-scaled bias `max(0.0006 * (1 - cos), 0.0001)`.

| Function | Contents |
|---|---|
| `FibonacciDisk(index, count)` | The golden-angle spiral sample `index` of `count` on the unit disk. |
| `ShadowNoise(seed, index)` | A sine hash of the seed and the index, in [0, 1). |
| `PenumbraRadiusTexels(depthDelta, depthRange, penumbraScale, texelSize)` | Half the sun's penumbra in texels for a blocker `depthDelta` of depth ahead of the receiver, `0.5 * penumbraScale * depthDelta * depthRange / texelSize`. |
| `BlockerDepth(map, uv, layer, receiverDepth, searchTexels, texelSize)` | Reads raw depth through `SamplerPointClamp` with `SampleLevel` over the search disk and returns the mean depth of the texels whose depth is greater than `receiverDepth`, or -1 when none are. |
| `SelectShadowCascade(worldPosition, view, splits, cascadeCount)` | Returns the first cascade whose split exceeds the view depth `-mul(float4(worldPosition, 1), view).z`, or the last cascade. |
| `CalcShadowCsm(map, lightSpacePosition, layer, normal, lightDir, penumbraScale, depthRange, texelSize)` | Returns 0 for lit and 1 for fully shadowed. `lightDir` points toward the light. |

`CalcShadowCsm` follows these reversed-depth rules.

- It converts the light-space NDC to a top-left uv with `NdcToScreenUv`, matching the top-left texel origin on both backends. A uv outside [0, 1] or a depth below 0 is outside the cascade and returns 0.
- The reference depth is the receiver depth plus the bias, which moves it toward the light. A texel whose depth is greater than the reference is a blocker.
- The blocker distance is `blockerDepth - receiverDepth`. With no blocker the result is 0.
- The filter rotates the 32-sample Fibonacci disk by `ShadowNoise` of the uv and depth and averages `SampleCmpLevelZero` through `SamplerShadowCompare` at the reference depth. A sample is lit where the reference is strictly greater than the stored depth.
- The caller picks the cascade with `SelectShadowCascade` and offsets the world position along the surface normal by `CascadeSplits[layer] * 0.0016` meters before multiplying by the cascade's matrix.

### Shadow map

`ShadowMap(IGpuDevice)` in `SharpCraft.Engine.Rendering.Shadows` owns the sun's cascade array for the renderer's lifetime.

| Member | Contents |
|---|---|
| `Texture` | A `D32Float` `Texture2D` of `ShadowMapSettings.MapSize` squared with `ShadowMapSettings.CascadeCount` layers, one mip, and `DepthStencil` and `ShaderResource` usage, named "Shadow map". |
| `Desc` | The description `Texture` was created from, which the graph import takes. |
| `View` | A `Texture2DArray` shader resource view over every layer, which `ShadowLighting.Map` carries into `FrameConstants.ShadowMapIndex`. |
| `WriteViewConstants(viewProjection)` | Writes one cascade's `ShadowViewConstants` into a 256-byte-aligned upload allocation of the current frame. |
| `Dispose()` | Releases the view and the texture through the device's release queue. |

### Shadow graph pass

`ShadowGraphPass.Add(ScenePass scene, ShadowDraw draw)` in `SharpCraft.Engine.Rendering.Frame` returns the imported shadow map's `TextureRef`, which the shading passes declare with `ReadTexture`. `ShadowDraw(Map, Cascades, Meshes, Uploads)` holds the `ShadowMap`, the `ShadowCascades.Result` from `ComputeReversedDepth`, the resident opaque `GpuChunkMesh` collection, and this frame's `ChunkUploadBuffers`.

`Add` imports `Map.Texture` as "Shadow map" with `Map.Desc`, the initial state `Undefined` with no stages and no access, and a null final state. It then adds one pass per cascade, named "Shadow cascade {i}".

- The declaration reads every uploaded vertex buffer with `ReadBuffer` at `VertexShading` and every uploaded index buffer with `ReadIndexBuffer`, so the passes wait on this frame's chunk upload, and writes `SelectLayer(i)` with `WriteDepth` and `LoadOp.Clear` to 0.
- The execute lambda sets the pipeline, binds `Map.WriteViewConstants` of cascade `i`'s matrix with `SetConstantBuffer`, and for every mesh in `Meshes` pushes `ShadowCasterConstants` with the mesh's `Origin` and `VertexView`, binds the index buffer as `UInt32`, and draws it indexed.

The pipeline is `shadow_vs` and `shadow_ps` with `Format.Unknown`, which makes it depth-only, `CullMode.None`, `BlendMode.Opaque`, and `DepthTest(D32Float, Greater, true, Clamp: true)`. Each pass writes an imported texture, so every cascade survives culling, and each layer's first barrier discards from `Undefined`. The executor ends every layer in `DepthStencilWrite`, and a later `ReadTexture` of the whole map moves all four layers to `ShaderResource` in one barrier.

### Shadow caster pass

`Passes/Shadow.hlsl` renders the casters into one cascade layer. `VSMain` pulls the 32-byte terrain vertex's position from the `ByteAddressBuffer` at `VertexBufferIndex` at `SV_VertexID * 32`, adds `ChunkOrigin`, and outputs `mul(float4(world, 1), ViewProjection)`. `PSMain` has no outputs, so the pass writes depth only. Its constants are `ShadowCasterConstants` and `ShadowViewConstants` in Shared structs.

### Shadow tests

`ShadowCascadesTests` in `tests/SharpCraft.Engine.Rendering.Tests/Shadows` run on a Faker camera and sun, with a Faker shadow distance for `Compute`. For `ComputeReversedDepth` they check that the cascade center maps to depth 0.5, a point moved toward the sun maps to a greater depth than the center, `center - lightDir * 2r` maps to 1 and `center + lightDir * 2r` to 0 within 1e-5, and X and Y equal `Compute`'s. For `Compute` they check that the splits ascend to the shadow distance and follow the split formula for a Faker lambda, every slice corner projects inside [-1, 1], and the world origin lies on the texel grid within 1e-3 texels.

`ShadowPenumbraShaderTests` in `RhiGpu` run on both backends. The compute probe `Penumbra.hlsl` includes `Common/Shadows.hlsli` and stores `PenumbraRadiusTexels` through `StorageReadback`, with the mirror `PenumbraConstants(DepthDelta, DepthRange, PenumbraScale, TexelSize, OutputIndex)`. For a cascade radius of 50 meters, a depth range of 200 meters, and a 2048-texel map, blockers at 0.25, 1, 8, and 30 meters give half of `Photometry.SunPenumbraWidth` in texels within 1%, and a blocker touching the receiver gives exactly 0.

`CascadeSelectionTests` in `RhiGpu` run on both backends. The compute probe `CascadeSelection.hlsl` binds `FrameConstants` at `b1` and stores `SelectShadowCascade` for the world position in its pass constants, `CascadeSelectionConstants(WorldPosition, OutputIndex)`. For a Faker camera and the `ComputeReversedDepth` splits, a receiver at 85 to 97 percent of the first split's view depth near a Faker screen corner selects cascade 0, although its camera distance exceeds that split.

`ShadowScene` in `RhiGpu` holds the scene the next two classes render. It is a 32 by 32 meter ground quad at Y 0 centered on the origin and a unit cube standing on it over the origin, uploaded as two chunk meshes through `ChunkUpload` and `ChunkUploadGraphPass`. The camera sits at (0, 6, 14) looking at the origin with a 70 degree reversed-Z infinite projection at a 16:9 aspect, the sun stands at a 30 degree azimuth, and the cascades come from `ComputeReversedDepth` with the `ShadowMapSettings` values. `AddPasses` adds the upload pass, writes the frame constants with the shadow lighting, and calls `ShadowGraphPass.Add` over a `ShadowMap`.

| Test class | Proves | Tolerance |
|---|---|---|
| `ShadowPassTests` | Under a Faker sun elevation between 30 and 80 degrees, every layer is read back with `TextureRegion.Layer`. In each layer that contains both points, the texel under the block top's center holds the depth the cascade's matrix gives where that texel's light ray meets Y 1, the texel under a ground point 3 meters to the side of the sun's azimuth holds the depth at Y 0, and the block top is the greater. At least one layer contains both. The first and last texels of every layer, which no caster covers, hold the cleared 0. | 1e-4 for depths, exact for the clear |
| `ShadowSamplingTests` | After the shadow pass, the compute probe `ShadowSample.hlsl` calls `CalcShadowCsm` over a square grid of ground points against the cascade the points' view depth selects, with the caller's normal offset, and stores the lowest, highest, and mean result. Under a Faker sun between 30 and 80 degrees, a 3 by 3 grid under the block reads at least 0.95 everywhere, and a 12 by 12 grid 8 meters to the side reads at most 0.05. Under a 45 degree sun, a 24 by 24 grid of flat ground 8 meters to the side reads at most 0.05, which is the acne check. A point 1,000 to 2,000 meters away, outside every cascade, reads exactly 0. | 0.05 of full shadow |

`ShadowSample.hlsl` reads its `ShadowSampleConstants` (light-space matrix, grid center, layer, normal, penumbra scale, direction to the sun, depth range, texel size, grid spacing, grid count, and map view) from the constant buffer at `b1` and its output buffer index from the pass constants.

## Contact shadows

`ContactShadowGraphPass` in `SharpCraft.Engine.Rendering.Frame` marches a short ray from every pixel toward the sun over the scene depth and writes 0 where a nearby surface blocks it and 1 elsewhere. It catches the contact shadows under small details that the cascades are too coarse to resolve. The scene renderer adds the pass only in a frame with sun shadows, so the pass assumes a sun. `terrain_ps` multiplies its sun light by the texel at `SV_Position` on top of the cascade shadow.

| Type | Contents |
|---|---|
| `ContactShadowDraw(Depth, FrameIndex)` | The scene depth the rays are marched over, which needs `ShaderResource` usage, and the frame counter that shifts the start dither. |
| `ContactShadowConstants(DepthIndex, StepCount, RayLength, Thickness, FrameJitter)` | The pass constants, 20 bytes, in Shared structs. |

`ContactShadowGraphPass.Add(scene, draw)` returns the contact shadow texture.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Contact shadows | Creates "Contact shadows", an `R16Float` texture at the camera's screen size with `RenderTarget` and `ShaderResource` usage. `ReadTexture` on the depth and `WriteColor` on the contact shadows with `DontCare`. | `fullscreen_vs`, `contact_shadows_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | The frame constants at `b1` and one full-screen triangle with `ContactShadowConstants`, where `StepCount` is 16, `RayLength` 0.4, `Thickness` 0.1, and `FrameJitter` `(FrameIndex % 8) / 8`. |

`Passes/ContactShadows.hlsl`'s `PSMain` takes `FullscreenVaryings` and returns one float.

- It `Load`s the depth at `SV_Position`. A depth of 0 or less is the sky and returns exactly 1.
- The origin is `mul(float4(Ndc, depth, 1), InverseViewProjection)` divided by w, as the volumetric march reconstructs the opaque surface.
- The dither is `frac(CalculateInterleavedGradientNoise(SV_Position.xy) + FrameJitter)`, with the noise from `Common/Math.hlsli`.
- Step `s` from 1 to `StepCount` lies at `(s + dither) * RayLength / (StepCount + 1)` meters from the origin toward `-SunDirection`.
- Each step projects through `ViewProjection`. A step with a clip w of 0 or less or a `NdcToScreenUv` uv outside [0, 1] ends the march. The depth at the uv is sampled through `SamplerPointClamp` with `SampleLevel`, and a sampled depth of 0 or less is sky and skips the step.
- The view distances are `Near / depth` for the step's NDC depth and for the sampled depth. The first step whose scene surface lies in front of it by more than `0.01 * stepDistance` and by at most `Thickness` returns 0. A march that finds none returns 1.

| Decision | Reason |
|---|---|
| The ray is 0.4 meters long. | It covers the contact region under blocks, torches, and small props, which the 2048-texel cascades blur over, and stays short enough that the cascades own every longer shadow. |
| The march takes 16 steps of 0.4 / 17 meters, and the first step lies at least one step from the surface. | A step of about 2.4 centimeters is a quarter of the thickness, so the march cannot step across an occluder's 0.1 meter band. Starting a full step out lifts the first sample off the receiver, so point sampling the receiver's own depth cannot shadow it. |
| A surface occludes a step only when it lies at most 0.1 meters in front of it in view distance. | The depth buffer holds only front surfaces, so a thicker test would treat the space behind every silhouette as solid and cast long false shadows behind thin objects. |
| The bias is 1% of the step's view distance. | Point sampling returns the depth at the nearest texel center, which differs from the step's own depth by up to half a texel's footprint along the surface's slope. That footprint grows linearly with distance, so the bias does too. |
| The start is dithered by interleaved gradient noise of the pixel plus `(FrameIndex % 8) / 8`. | The noise spreads the step positions between neighboring pixels, and the frame offset moves them each frame, so TAA averages the banding of 16 steps away. |
| The march reads the full-resolution depth linearly, with no Hi-Z. | A 0.4 meter ray crosses only a few dozen texels on screen, so 16 linear samples cover it, and a hierarchical traversal saves nothing over so short a ray. |

`ContactShadowScene` in `RhiGpu` draws, in an "Opaque" pass, a 5 by 5 meter ground quad at Y 0 centered on the origin and a 0.2 meter cube standing on it over the origin as one `GpuStaticMesh` through the `static_mesh_vs` and `static_mesh_ps` pipeline, into an `Rgba16Float` color and a `D32Float` depth with `ShaderResource` usage. The camera sits at (0, 1.2, 1) looking at the origin with a 70 degree reversed-Z infinite projection at 256 by 144, and the frame constants come from `FrameConstantsUpload.Create` with a sun shining along +X at a Faker elevation of 20 to 40 degrees, so the cube's shadow falls toward +X. `Render(frameIndex)` adds `ContactShadowGraphPass` and reads the depth and the contact shadows back through `GraphProbe.hlsl`'s `PSSample`.

`ContactShadowTests` run on both backends with a Faker frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Shadow side | Ground 0.01 to 0.05 meters from the cube's +X face, at a Faker Z of 0.05 to 0.08, reads 0. | exact |
| Far ground | Ground 2 meters behind the cube's -Z face reads 1. | exact |
| Sun side | Ground 0.01 to 0.05 meters from the cube's -X face, at a Faker Z of 0.05 to 0.08, reads 1. | exact |
| Sky | Every texel whose depth is 0 reads 1. | exact |

## Scene renderer

`SceneRenderer(device, pipelines, chunks, clusters, environment, shadowMap, history, exposure, skyVisibility, hiZ)` in `SharpCraft.Engine.Rendering.Frame` adds the scene to a frame's graph through `AddPasses(graph, frame, output, outputFormat)`, called between `BeginFrame` and `EndFrame`. `clusters` is the `LightClusters` that culls the frame's point lights, `environment` is the `EnvironmentLighting` that bakes the IBL maps, `shadowMap` is the `ShadowMap` the sun's cascades render into, `history` is the `TemporalHistory` the TAA resolve reads and writes, `exposure` is the `HistogramExposure` that meters the scene, `skyVisibility` is the `SkyVisibilityClipmap` the terrain and water trace, and `hiZ` is the `HiZBuffer` the water's reflections trace. The caller creates and disposes all of them. The caller imports the output, which is the swapchain image in the game and an offscreen texture in tests, at the camera's screen size. `AddPasses` returns the `SceneTargets`, so a caller can add passes that read the scene color or depth after the scene, as the GPU tests do to read back the scene radiance. Every pass before the output pass renders at the scene size, which `RenderResolution.Apply` sets on the camera from `Effects.RenderScale`, and the output pass upscales to the caller's size. The returned color is the scene before the TAA resolve.

| Decision | Reason |
|---|---|
| `AddPasses` calls `EnvironmentLighting.ScheduleBake` while it declares the frame, before the frame constants, and the IBL bake is a side-effect pass of its own directly after the atmosphere LUT passes. It reads the sky-view LUT at `ComputeShading` and calls `EnvironmentLighting.Record` with the LUT's view, resolved in its execute lambda. | The frame constants are written at declare time and carry the bake's pre-exposure, so the bake decision has to be made before them. The capture samples this frame's sky-view LUT, so the pass has to follow the LUT passes, and its read places the barrier from the LUT's render-target write. The bake records its own barriers and owns its textures, as Image-based lighting describes, so the graph only has to order it before the shading passes. Declaration order does that, and `MarkSideEffects` keeps the pass from being culled. |
| The aerial perspective composite runs after the terrain and its static meshes and before the sun, the opaque snapshot, and the water. | The composite hazes every texel with depth, so it has to follow every opaque draw. The sun disk sits at the far plane, where the composite leaves the color alone, and the water applies the atlas to its own color, so neither may be hazed twice. The snapshot then copies a hazed opaque scene, so the water's reflections and refractions show the haze. |
| The frame constants always carry the IBL maps, built each frame after `ScheduleBake` with its `BakedPreExposure`, and `FrameConstantsUpload` sets the IBL flag whenever `Effects.UseIbl` is set. | No bake has been recorded when the first frame is declared, but `IblBakeSchedule.FindBakeDirection` returns a direction on its first call, so the first `ScheduleBake` schedules a bake and sets `BakedPreExposure`. The bake pass runs before the terrain in the same command list, so the maps are valid in every frame that reads them. `IblBakeScheduleTests` cover the first-call bake. |
| The terrain and water passes read the shadow map through an optional graph reference, null in a frame without sun shadows. | Both shaders take every shadow input from the frame constants, and `CascadeCount` 0 leaves the sun unshadowed, so a frame without shadows needs no other change. |
| The depth prepass is added every frame, binds the frame constants, samples the frame's block texture arrays at the unshifted uv, and draws the frame's static meshes after the chunks. The graph culls it in a frame where no pass reads its targets. | The velocity, GTAO, contact shadows, and screen-space reflections read the prepass, so no single effect owns it. The frame constants carry the jittered view-projection the terrain and static meshes draw with, so the prepass lands on the same texels as the scene passes that read it. |
| Each optional pass is added only when its effect is enabled, and a pass that is not added leaves its reader's optional input null. | The terrain, output, and resolve read their optional inputs through null graph references and flag bits, as the shadow map already is, so a disabled effect costs no pass and no barrier. |
| The previous view-projection is the camera's unjittered view-projection from the previous frame, kept by `SceneRenderer`. | Reprojection into the previous frame has to measure camera motion only, so the jitter, which changes every frame, stays out of it. The renderer already owns the frame counter that drives the jitter, so the matrix lives beside it rather than in the render context. |

| Type | Contents |
|---|---|
| `SceneFrame(Context, Materials, LoadedChunks, StaticMeshes, DeltaSeconds, PostProcessing)` | One frame's `RenderContext`, the `TerrainMaterials` views of the block texture arrays, the world's loaded chunks, the `GpuStaticMesh` list drawn in the terrain pass, the seconds since the previous frame, which pace the exposure adaptation, and the `PostProcessSettings` the volumetrics and bloom draw with. |
| `ScenePass(Graph, Pipelines, FrameConstants, Context)` | What every scene pass reads, which is the graph, the `PipelineLibrary`, the frame constants allocation, and the render context. |
| `SceneTargets(Color, Depth)` | The `Rgba16Float` scene color and the `D32Float` depth. |
| `TerrainDraw(Targets, Materials, Meshes, Uploads, Clusters, ShadowMap, StaticMeshes, AmbientOcclusion, ContactShadows, Occupancy)` | The terrain pass's targets, `TerrainMaterials(Albedo, Normal, Specular)` array views, resident chunk meshes, this frame's uploaded buffers, the `ClusterLightViews` it reads, the graph reference of the cascade texture array or null, the static meshes, the graph references of the GTAO occlusion and of the contact shadows, each or null, and the occupancy clipmap buffer this frame's occupancy upload writes, null by default and in a frame without an upload. |
| `ShadowDraw(Map, Cascades, Meshes, Uploads)` | The shadow passes' inputs, described in Shadow graph pass. |
| `DepthPrepassDraw(Meshes, Uploads, Materials, StaticMeshes)` | The depth prepass's inputs, described in Ambient occlusion. |
| `PrepassTargets(Depth, NormalRoughness, Velocity)` | The depth prepass's targets, described in Ambient occlusion. |
| `GtaoDraw(Depth, NormalRoughness, FrameIndex)` | The GTAO pass's inputs, described in Ambient occlusion. |
| `AerialPerspectiveDraw(Targets, Luts)` | The aerial perspective passes' inputs, described in Aerial perspective. |
| `ContactShadowDraw(Depth, FrameIndex)` | The contact shadow pass's inputs, described in Contact shadows. |
| `WaterDraw(Targets, Meshes, Uploads, Clusters, ShadowMap, AerialPerspective, Occupancy, HiZ)` | The water pass's inputs, described in the Water section's Graph passes. |
| `VolumetricDraw(Targets, ShadowMap, Density, Extinction, Intensity, Samples, FrameIndex)` | The volumetric passes' inputs, described in Volumetrics. |
| `TaaDraw(SceneColor, SceneDepth, History)` | The resolve's inputs, described in TAA graph pass. |
| `ExposureFrame(SceneColor, Width, Height, MinEv100, MaxEv100, InversePreExposure, TimeCoefficient)` | The metering passes' inputs, described in Auto-exposure. |
| `BloomDraw(Source, Width, Height, Threshold, MaxLuminance)` | The bloom pyramid's inputs, described in Bloom. |
| `OutputDraw(SceneColor, Target, TargetSize, TargetFormat, Exposure, Bloom, BloomStrength, LocalExposure)` | The resolved scene color the output pass reads, the display target it writes with its size and format, the `ExposureViews` of the adapted gain, the bloom result or null, the lerp weight toward the bloom, and the `LocalExposureLevels` or null. |
| `ChunkUploadBuffers(Vertices, Indices)` | The graph references of one uploaded chunk mesh's buffers. |
| `FrameLighting(Shadows, Ibl, Clusters, Occupancy, FrameIndex)` | The frame-wide lighting resources `FrameConstantsUpload` writes into the frame constants, described in Frame and pass constants. |

`AddPasses` takes the frame counter's value for this frame and advances it. It builds the frame's `FrameCamera` through `FrameCamera.Create` with the camera, the frame counter, `Effects.UseTaa`, and the previous frame's unjittered view-projection, which is null on the first frame, so that frame uses the current one. After it creates the frame constants, it keeps the camera's unjittered `ViewProjection` for the next frame.

`AddPasses` first calls `ScheduleBake` with `IblBakeInputs.FromContext(context)`. It then calls `GpuChunkMeshStore.Update(LoadedChunks)` and `PrepareUploads()` and adds the chunk upload pass. Right after it, every frame, it calls `SkyVisibilityClipmap.AddUpload` with the camera position, `GpuChunkMeshStore.MeshedChunks`, and `LoadedChunks`, which adds the occupancy upload pass in a frame whose clipmap changed. It adds the light clusters pass through `LightClusters.AddPass` with the camera's `View` and unjittered `Projection` and `Lighting.PointLights`, or an empty list when that is null. `LightClusterFrame` takes no screen size, because the cluster bounds do not depend on it. `SunShadowCascades.Compute(context)` returns the cascades from `ShadowCascades.ComputeReversedDepth` with the camera and the sun's direction, or null when the context has no sun or the sun's illuminance is at most 0. `AddPasses` creates the frame constants through `FrameConstantsUpload.Create` with `FrameLighting(shadows, ibl, clusterViews, occupancy, frameIndex)` and the frame camera, where `shadows` is `ShadowLighting(cascades, shadowMap.View)` or null, `ibl` is the `IblMaps` of the environment's `Irradiance`, `Prefilter`, `Dfg`, `PrefilterMipCount`, and `BakedPreExposure`, `occupancy` is the `OccupancyLighting` that `AddUpload` returned, and `frameIndex` is the frame counter. It writes the constants through `FrameConstantsUpload.Write`. It adds the atmosphere LUT passes and then the IBL bake pass over the sky-view LUT. With cascades it adds the shadow passes through `ShadowGraphPass.Add` over a snapshot of `GpuChunkMeshStore.Meshes` taken after `PrepareUploads`, the same snapshot the terrain and depth prepass draw.

Every frame it adds the depth prepass with the frame's `Materials` and `StaticMeshes`. With `Effects.UseSsao` it adds the GTAO pass over the prepass depth and normal-roughness with the frame index. With `Effects.UseContactShadows` and cascades it adds the contact shadows over the prepass depth, with the frame index under TAA and 0 without it. It then adds the sky, the terrain with the frame's static meshes and the occlusion and contact shadows or null, the aerial perspective passes over the scene targets and the atmosphere LUTs, the sun, and the water through `WaterGraphPass.Add` with `GpuChunkMeshStore.WaterMeshes` and the aerial perspective atlas. When `PostProcessing.VolumetricEnabled` is set and `VolumetricIntensity` is above 0, it adds the volumetrics with the settings' density, extinction, intensity, and samples and the frame index. With `Effects.UseTaa` it adds the TAA resolve over the scene color and depth with the history, and the resolved texture replaces the scene color for every later pass. Without TAA it calls `TemporalHistory.Invalidate`.

It adds the auto-exposure passes through `HistogramExposure.AddPasses` with the resolved color, the camera's screen size, `Exposure.MinEv100` and `MaxEv100`, `1 / Lighting.PreExposure`, and `ExposureAdaptation.CalculateTimeCoefficient(DeltaSeconds, Exposure.AutoExposureSpeed)`. When `Exposure.LocalExposureStrength` is above 0 it adds the local exposure pyramid over the resolved color. With `Effects.UseBloom` and `PostProcessing.BloomIntensity` above 0 it adds the bloom pyramid over the resolved color with `BloomThreshold` and `BloomMaxLuminance`. Last it adds the output with the exposure views, the bloom or null with `BloomIntensity` as its strength, and the local exposure levels or null. The terrain, water, and volumetric passes take the shadow map reference `ShadowGraphPass.Add` returned, or null, and the terrain and water passes take the clipmap buffer reference `AddUpload` returned, or null in a frame without an occupancy upload. Every drawing pass that reads the frame binds the frame constants with `SetConstantBuffer` after `SetPipeline`. `SunShadowCascadesTests` cover the frame without a sun and the sun without light.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Chunk upload | Imports every buffer `PrepareUploads` returned, with no access and no stages as the initial state and a null final state, and declares each `CopyDest`. | none | `ChunkUpload.Record` for each upload. |
| Occupancy upload | As GPU buffer and upload pass describes, only in a frame whose clipmap has a dirty level. | none | `OccupancyUpload.Record`, one copy per staged level. |
| Light clusters | Imports the cluster count and index buffers and declares `WriteBuffer` on both, as described in LightClusters. | `cluster_cull_cs` | 54 thread groups with `ClusterCullConstants`. |
| Atmosphere transmittance, Atmosphere multiple scattering, and Atmosphere sky view | As Atmosphere LUT passes describes. | `fullscreen_vs`, `atmosphere_transmittance_ps`, `atmosphere_multiple_scattering_ps`, then `atmosphere_sky_view_ps`, no depth | One full-screen triangle into each LUT with `AtmosphereConstants`. |
| IBL bake | `ReadTexture` at `ComputeShading` on the sky-view LUT, with `MarkSideEffects`. | Set by `EnvironmentLighting.Record` | `EnvironmentLighting.Record` with the sky-view LUT's view, which bakes the DFG table on its first call and the cubes when `ScheduleBake` scheduled a bake this frame, which it does whenever the sun has moved about 1 degree. |
| Shadow cascade 0 to 3 | As Shadow graph pass describes, only in a frame with sun shadows. | `shadow_vs`, `shadow_ps`, depth-only | Every resident opaque mesh into the cascade's layer. |
| Depth prepass and GTAO | As Ambient occlusion describes, the prepass every frame and GTAO only with `Effects.UseSsao`. | `terrain_vs`, `depth_prepass_ps`, then `static_mesh_vs`, `static_mesh_prepass_ps`, both into `Rgba16Float` and `Rg16Float` over `D32Float`, then `fullscreen_vs`, `gtao_ps` | Every visible opaque chunk mesh and every static mesh placement into the prepass targets, then the occlusion. |
| Contact shadows | As Contact shadows describes, only with `Effects.UseContactShadows` in a frame with sun shadows. | `fullscreen_vs`, `contact_shadows_ps` | One full-screen triangle with `ContactShadowConstants`. |
| Sky | Creates the scene color (`RenderTarget` and `ShaderResource` usage) and the depth (`DepthStencil` and `ShaderResource` usage, because the water, volumetric, and resolve passes sample it). `ReadTexture` on the sky-view LUT, `WriteColor` with `Clear` to (0, 0, 0, 1), and `WriteDepth` with `Clear` to 0. | `fullscreen_vs`, `sky_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, GreaterEqual, false)` | One full-screen triangle with `SkyConstants`, whose `SkyViewIndex` is the sky-view LUT's view, resolved in the execute lambda. |
| Terrain | `ReadBuffer` at `VertexShading` on each uploaded vertex buffer and `ReadIndexBuffer` on each uploaded index buffer, `ReadBuffer` at `PixelShading` on the cluster count and index buffers, `ReadTexture` at `PixelShading` on `ShadowMap`, on `AmbientOcclusion`, and on `ContactShadows` when each is set, `ReadBuffer` at `PixelShading` on `Occupancy` when it is set, then `WriteColor` and `WriteDepth` with `Load`. | `terrain_vs`, `terrain_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, Greater, true)`, then `static_mesh_vs`, `static_mesh_ps` with the same target, cull, blend, and depth state | Per visible chunk, `TerrainConstants`, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. Then the static mesh pipeline, the frame constants again, and `GpuStaticMesh.Record` for each static mesh. |
| Aerial perspective LUT and Aerial perspective | As Aerial perspective describes. | `fullscreen_vs`, `aerial_perspective_lut_ps`, then `fullscreen_vs`, `aerial_perspective_ps` | The atlas, then its composite into the scene color. |
| Sun | `WriteColor` with `Load` and `ReadDepth`. | `sun_vs`, `sun_ps`, `CullMode.None`, `AlphaBlend`, `DepthTest(D32Float, GreaterEqual, false)` | Six billboard vertices with `SunConstants`, or nothing when `SunDiskConstants.Compute` returns null. |
| Opaque snapshot, Hi-Z build, and Water, then Underwater snapshot and Underwater medium | As the Water section's Graph passes describes. The snapshot and the water need a water mesh in the frustum, the Hi-Z build also needs `Effects.UseSsr`, and the underwater passes need `IsUnderwater`. | `fullscreen_vs`, `copy_ps`, then `hiz_copy_cs`, `hiz_reduce_cs`, then `water_vs`, `water_ps`, then `fullscreen_vs`, `copy_ps`, then `fullscreen_vs`, `underwater_medium_ps` | The scene color copy, then the depth pyramid, then every visible water mesh with its distances, then a second copy and the medium over every texel. |
| Volumetric march and Volumetric composite | As Volumetrics describes, only when the volumetrics are enabled with an intensity above 0. | `fullscreen_vs`, `volumetric_march_ps`, then `fullscreen_vs`, `volumetric_composite_ps` | The half-resolution in-scatter, then its composite into the scene color. |
| TAA resolve | As TAA graph pass describes, only with `Effects.UseTaa`. | `fullscreen_vs`, `taa_resolve_ps` | The resolved scene into the history's write texture. |
| Exposure histogram and Exposure average | As Auto-exposure describes. | `exposure_histogram_cs`, then `exposure_average_cs` | The histogram of the resolved color, then the adapted gain. |
| Log luminance and Log luminance level 1 to n | As Local exposure describes, only with a local exposure strength above 0. | `fullscreen_vs`, `log_luminance_ps`, then `log_luminance_downsample_ps` | The log-luminance pyramid of the resolved color. |
| Bloom down 0 to n and Bloom up n - 1 to 0 | As Bloom describes, only with `Effects.UseBloom` and a bloom intensity above 0. | `fullscreen_vs`, `bloom_down_ps`, then `bloom_up_ps` | The bloom pyramid of the resolved color. |
| Output | `ReadTexture` on the resolved color, `ReadBuffer` at `PixelShading` on the exposure buffer, `ReadTexture` on the bloom result and on both local exposure levels when each is set, and `WriteColor` on the output with `DontCare`. | `fullscreen_vs`, `output_ps`, the output format, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `OutputConstants`. |

The terrain's buffer reads tie the upload pass to the terrain pass, so the upload pass survives culling whenever it uploads anything, and the compiler places the `CopyDest` to `ShaderResource` and `IndexBuffer` barriers between them. An edited chunk's new buffers are copied and drawn in the same frame, and the replaced buffers stay alive through the release queue until that frame's fence passes. A frame therefore draws either the whole old mesh or the whole new mesh of a chunk, never a mix of the two. Chunks without an upload this frame are not imported, because their buffers are already in their read state from the frame that uploaded them. The occupancy upload pass relates to the terrain and water passes the same way through the clipmap buffer. The light clusters pass writes imported buffers that the terrain pass reads, so the compiler places the barrier from the cull's writes to the terrain's pixel-shader reads between them. The shadow passes read the same uploaded buffers as the terrain and write the imported shadow map, which the terrain, water, and volumetric passes read, so the compiler moves every layer from `DepthStencilWrite` to `ShaderResource` in one barrier before the terrain. The terrain's read of the occlusion places the barrier from the GTAO write before the terrain. The resolve, metering, local exposure, bloom, and output passes declare their reads of the scene color, the resolved color, the exposure buffer, the bloom, and the local exposure levels, so the compiler places a barrier between each writer and its first reader and none between passes that only read.

The passes run in declaration order.

1. Chunk upload.
2. Occupancy upload, in a frame whose clipmap has a dirty level.
3. Light clusters.
4. Atmosphere transmittance, Atmosphere multiple scattering, and Atmosphere sky view.
5. IBL bake.
6. Shadow cascades 0 to 3, in a frame with sun shadows.
7. Depth prepass, and GTAO with SSAO.
8. Contact shadows, with contact shadows and sun shadows.
9. Sky.
10. Terrain, with the static meshes after the chunks.
11. Aerial perspective LUT and Aerial perspective.
12. Sun.
13. Opaque snapshot, Hi-Z build with SSR, and Water, with a visible water mesh.
14. Underwater snapshot and Underwater medium, with the camera in water.
15. Volumetric march and Volumetric composite, with the volumetrics enabled and an intensity above 0.
16. TAA resolve, with TAA.
17. Exposure histogram and Exposure average.
18. Log luminance and its levels, with a local exposure strength above 0.
19. Bloom down and Bloom up, with bloom and a bloom intensity above 0.
20. Output.
21. ImGui, added by the caller in the game.

### Frame and pass constants

`FrameConstantsUpload.Create(context, lighting, frameCamera)` fills the frame constants, and `FrameConstantsUpload.Write(device, constants)` writes them into an 816-byte upload allocation aligned to 256. `ViewProjection` is the frame camera's `ViewProjection` and `InverseViewProjection` its inverse. `UnjitteredViewProjection`, `PreviousViewProjection`, `Jitter`, and `TextureGradientScale` follow `OccupancyLevel2` and come from the frame camera of the same names. `Near` is the near distance, which the reversed-Z infinite projection stores in `context.Camera.Projection.M43`. `SunDirection`, `SunColor`, and `SunIlluminance` come from the pre-exposed sun. A context without a sun gets a straight-down direction, a white color, and 0 lux.

`FrameCamera(ViewProjection, UnjitteredViewProjection, PreviousViewProjection, Jitter, TextureGradientScale)` in `SharpCraft.Engine.Rendering.Frame` holds the matrices and jitter a frame draws and reprojects with. `FrameCamera.Create(camera, frameIndex, useTaa, previousViewProjection)` builds it by these rules.

- With `useTaa`, `Jitter` is `TemporalJitter.CalculateOffset(frameIndex, ScreenWidth, ScreenHeight)` and `ViewProjection` is the camera's `View` times `TemporalJitter.Apply(Projection, Jitter)`. Without it, `Jitter` is zero and `ViewProjection` is the camera's `ViewProjection`.
- `UnjitteredViewProjection` is the camera's `ViewProjection`.
- `PreviousViewProjection` is the given matrix, or `UnjitteredViewProjection` when it is null.
- `TextureGradientScale` is 1.

`FrameCameraTests` cover the previous view-projection's fallback to the unjittered one, the unjittered draw with TAA off, and with TAA on a Faker view-space point inside the frustum moving by exactly `Jitter` in NDC within 1e-5.

`FrameLighting(Shadows, Ibl, Clusters, Occupancy, FrameIndex)` in `SharpCraft.Engine.Rendering.Frame` carries the frame-wide lighting resources, each null when the frame lacks it, and the scene frame counter. `ShadowLighting(Cascades, Map)` holds a `ShadowCascades.Result` and the cascade array's sampled view. `IblMaps(Irradiance, Prefilter, Dfg, PrefilterMipCount, BakedPreExposure)` holds the three sampled views, the prefiltered cube's mip count, and the pre-exposure the cubes hold this frame. `Clusters` is the `ClusterLightViews` that `LightClusters.AddPass` returns, and `Occupancy` is the `OccupancyLighting` that `SkyVisibilityClipmap.AddUpload` returns. `Create` fills the lighting members by these rules, and every member a rule does not set stays 0.

- With `Shadows`, the four shadow matrices, `CascadeSplits`, `PenumbraScales`, and `DepthRanges` take the cascades in order, `ShadowMapIndex` is the map's view, `CascadeCount` is the number of cascades, and `ShadowMapTexelSize` is `1 / ShadowMapSettings.MapSize`. A cascade past the result's count is 0 in every member.
- With `Ibl` and `Effects.UseIbl`, `LightingFlags` sets bit 0, the three IBL indices take the views, and `PrefilterMaxMip` is `PrefilterMipCount - 1`. `IblExposureScale` is `Lighting.PreExposure / BakedPreExposure` when `BakedPreExposure` is above 0, and 0 otherwise. Either one missing leaves the flag, the indices, and the scale at 0, so the shading passes test one bit.
- With `Clusters`, the four cluster members take the light list's view and byte offset and the count and index SRVs.
- With `Occupancy` and `Effects.UseSkyVisibility`, `OccupancyIndex` is the clipmap buffer's raw view, `OccupancyLevelCount` is the number of levels capped at 3, and `OccupancyLevel0` to `OccupancyLevel2` take the levels in order, each a float4 of the level's minimum corner in world blocks and the world Y above which it holds nothing. A level past the count is 0. Either one missing leaves the index and the count at 0, and the shading passes then use a sky visibility of 1. `OccupancyLighting(View, Levels)` carries the view and the levels, and `UseSkyVisibility` comes from the `GraphicsSettings` member of the same name, which defaults to true.
- `FrameIndex` seeds the per-pixel rotation of the sky visibility rays. It is the lighting's `FrameIndex` with `Effects.UseTaa` and 0 without it.

`Create` is public rather than internal, because `SharpCraft.Engine.Rendering` grants no `InternalsVisibleTo`, and it matches the other tested pure frame functions, `SunDiskConstants.Compute` and `ChunkVisibility.SelectVisible`. `FrameConstantsUploadTests` cover only its decisions, which are a frame without shadows leaving receivers fully lit, the IBL flag with the maps and the effect, without the effect, and without the maps, the IBL exposure scale as the ratio of Faker pre-exposures within 1e-6 relative and as 0 without the effect, without the maps, and before the first bake, the occupancy view and three Faker levels with sky visibility on and a count and index of 0 with it off or without the clipmap, and a jittered view-projection written with its inverse.

- In `SkyConstants`, `MoonDirection` is the negated sun direction, `MoonColor` is (0.5, 0.6, 1.0), and `MoonLuminance` and `NightSkyLuminance` are `Photometry.FullMoonLuminance` and `Photometry.NightSkyLuminance` times the pre-exposure. `SkyViewIndex` is the sky-view LUT's view, resolved in the execute lambda.
- `TerrainConstants` take the chunk's `Origin`, its vertex view, the three array views, `PbrSettings.NormalStrength` and `AoMapStrength`, and a `ParallaxDepth` of 0.25. `MaterialFlags` sets bit 0 for `UseNormalMap`, bit 1 for `UseAoMap`, bit 2 for `UseSpecularMap`, and bit 3 for `UseParallax`. With an occlusion texture it sets bit 4, and `ScreenOcclusionIndex` is the occlusion's view. With contact shadows it sets bit 5, and `ContactShadowIndex` is their view. The execute lambda resolves both, and each is 0 without its texture. `PbrSettings(UseNormalMap, NormalStrength, UseAoMap, AoMapStrength, UseSpecularMap, UseParallax)` comes from the `GraphicsSettings` members of the same names, where `UseSpecularMap` and `UseParallax` default to true.
- `SunDiskConstants.Compute(sun)` returns null for no sun, an illuminance of 0 or less, or a sun more than 0.03 below the horizon in the sine of its elevation. Otherwise `ToSun` is the normalized negated direction, `Elevation` is its Y component, `ElevationFade` rises linearly from 0 at -0.03 to 1 at the horizon, `Luminance` is `Photometry.SunDiskLuminance` of the pre-exposed illuminance capped at `Photometry.HalfPrecisionSceneCeiling`, and `Size` is `100 * tan(SunAngularRadiusRadians)`.
- `OutputConstants.Exposure` is `ExposureSettings.Exposure / Lighting.PreExposure`, the compensation times the inverse pre-exposure, so `output_ps` multiplies the pre-exposed scene by the adapted absolute exposure, the compensation, and the inverse pre-exposure. `Underwater` is 1 when `IsUnderwater` is set, `Time` is `RenderContext.Time`, and `InverseScreenSize` is the reciprocal of the camera's screen size. `ExposureIndex` is the exposure buffer's raw SRV, `BloomStrength` is `PostProcessSettings.BloomIntensity`, and `LocalStrength` is `ExposureSettings.LocalExposureStrength`. `Flags` sets bit 0 with a bloom result, bit 1 with local exposure levels, and bit 2 when the target size differs from the scene size, and `BloomIndex`, `LocalRegionIndex`, and `LocalFrameIndex` are their views, resolved in the execute lambda, or 0 without them.

### Visibility

`ChunkVisibility.SelectVisible(meshes, viewProjection)` keeps, in input order, the meshes whose 16 by 256 by 16 box from `Origin` intersects the frustum, through `Frustum.IsBoxInFrustum`. The terrain pass selects at `Add` time from a snapshot of `GpuChunkMeshStore.Meshes` taken after `PrepareUploads`.

### Scene tests

`SyntheticScene` builds every frame's context from its `Settings` (`GraphicsSettings`), `PostProcessing` (`PostProcessSettings`), `PointLights`, `SunElevationDegrees` (45 by default), `UseTaa`, and `UseBloom`, all settable between frames. It reports `IsUnderwater` when the block holding the camera is a fluid, as `GameRenderContextBuilder` decides it. `UseTaa` and `UseBloom` set `Effects.UseTaa` and `Effects.UseBloom` and are on by default, so a default frame adds every post-processing pass. Every frame advances 0.25 seconds. It owns a `ShadowMap`, a `TemporalHistory`, a `HistogramExposure`, a `SkyVisibilityClipmap`, and a `HiZBuffer` for its `SceneRenderer`, and its registry holds a `Transparent | Fluid` block, `SyntheticScene.Water`, that tests place to build water. `SyntheticScene.Air` is an unregistered location, which sets air, and `SyntheticScene.CaveShell` is the cave preset's shell. `AddStaticMesh(vertices, texture)` uploads a `GpuStaticMesh` in a frame of its own, draws it in every later frame, and releases it with the scene. `CaptureFrame()` renders a frame that also copies the scene color before the TAA resolve through `GraphProbe.hlsl`'s `PSSample` into an `Rgba32Float` target, and returns a `SyntheticFrame(Display, SceneColor, PassNames, PreExposure, SceneSize)` with the names of the passes `AddPasses` declared, the pre-exposure the frame was shaded with, and the size of the scene color. Like the game, every frame passes its `HistogramExposure.ReadCompletedExposure()` as the adapted exposure, unless the settable `AdaptedExposureOverride` holds a value, which every later frame passes in its place. `ProjectToPixel(world)` returns the top-left pixel position of a world position under the default camera, `FindGroundPosition(texel, y)` returns where a texel's ray under that camera meets a horizontal plane, `ToSun` is the unit direction toward the sun, and `SunIlluminance` is the sun's lux before pre-exposure.

`SyntheticScene(device, materialBlocks)` adds one solid block per entry, named by the entry's location and showing the entry's `BlockMaterialImages` on every face, and builds them into the same arrays after the scene's own materials. The scene's own ground, dirt, and stone materials are 4 by 4 and uniform in color with the default normal and specular fills, because anisotropic blend weights are implementation-defined and a uniform material filters to the same value under any weights, which keeps the presets inside the cross-backend bound. The texel-varying cases are the materials of `SceneMaterialTests`.

`MakeFramesRepeatable()` turns off TAA and the volumetrics and sets `AutoExposureSpeed` to 1000, which makes the time coefficient exactly 1, so the exposure adapts fully within each frame. The TAA history and the volumetric dither change every frame, and the volumetric in-scatter reaches sky rays at the synthetic scene's height, so any test that compares frames calls it first.

`MakeFramesRepeatable()` also settles the pre-exposure, because the metered exposure of a static scene moves by about 0.3% from frame to frame with the histogram bins. The scene adopts a read-back adapted exposure only when it differs from the adopted one by more than a quarter stop, and `RenderUntilMeshed()` also waits until no adoption has happened for three frames. Two frames of the same scene therefore display the same image and shade with the same pre-exposure. A frame that follows a scene change still shades with the pre-exposure settled before it, because the read-back lags two frames.

`RenderUntilConverged()` renders until the chunks are meshed and then until consecutive displays differ by at most 1/255 in every channel, with a 30 second timeout, and returns the last frame.

The scene test classes in `RhiGpu` run on both backends.

| Test class | Proves | Tolerance |
|---|---|---|
| `SceneShadowTests` | With an 8-block stone pillar placed 8 meters in front of the camera and the sun at 30, 45, and 70 degrees, the mean scene luminance within 1 pixel of the ground 1.6 meters from the pillar's center away from the sun is less than half that of the ground mirrored across the camera's X, which lies at the same distance in open sun, and the graph declares "Shadow cascade 0" to "Shadow cascade 3". | 2 times |
| `SceneContactShadowTests` | With repeatable frames and the sun at 30 degrees, a 3 by 0.6 meter static mesh panel standing on the ground square to the sun darkens the ground 0.05 to 0.25 meters behind it. The mean scene luminance there is below 0.8 of the luminance with `UseContactShadows` off. Static meshes cast no cascade shadows, so only the contact shadows can darken it. It measures 0.726. | 0.8 |
| `SceneRenderScaleTests` | As Render resolution describes. | |
| `SceneWaterTests` | With repeatable frames, a 5 by 4 block water pool placed on the ground in front of the camera changes the display texels within 3 pixels of its center by a mean largest-channel difference above 0.02 against the same scene without it, leaves one resident water mesh, adds the "Opaque snapshot", "Hi-Z build", and "Water" passes, and keeps every scene color texel finite. | 0.02 |
| `ScenePostProcessingTests` | A default scene's first frame, whose clipmap levels all start dirty, declares the occupancy upload, atmosphere LUT, IBL bake, depth prepass, GTAO, contact shadows, sky, terrain, aerial perspective LUT, aerial perspective, sun, volumetric, TAA resolve, exposure, log luminance, bloom, and output passes in that order, with the level counts of `LocalExposurePyramid.CalculateLevelSizes` and `BloomPyramid.CalculateLevelSizes`. | exact |
| `SceneExposureTests` | With TAA and the volumetrics off, once the exposure has converged, the mean display channel within 4 pixels of open ground at (8, 1, -9) lies between the display values `output_ps` gives middle gray one stop darker and one stop brighter, through `OutputTransformProbe`. | 1 stop |

`SceneExposureTests` meters the ground top, which is a uniform middle-gray texture (sRGB 118) with no shading. The histogram is center-weighted and includes the brighter horizon sky, so the ground displays about 0.6 stop below middle gray, at 0.155 against the 0.236 of middle gray, inside the measured bounds of 0.127 to 0.396 on hardware devices. One stop holds that offset with margin and fails an exposure that is off by more than a stop. The exposure buffer's seed of 0 displays black, so metering that never writes the buffer fails the test.

`ScenePreExposureTests` covers pre-exposure by the adapted exposure.

| Case | Proves | Tolerance |
|---|---|---|
| Cave | In the cave preset with repeatable frames, once the exposure has converged, the mean scene color channel over the frame, which the torch-lit chamber fills, lies within 2 stops of middle gray in pre-exposed units, `PhysicalCamera.ExposureFromAverageLuminance(1)` or 0.1042. It measures 0.107 at a pre-exposure of 1.45e-4. Under `DaylightModel.PreExposure` at noon it is 0.0116, more than 3 stops darker. | 2 stops |
| Half-precision ceiling | In the default scene at a 45 degree sun with repeatable frames and `AdaptedExposureOverride` at `PhysicalCamera.ExposureFromEv100(PhysicalCamera.MinEv100)`, 53.3, the largest exposure the meter produces, every channel of every scene color texel is finite and at most `HalfPrecisionSceneCeiling`. Sunlit ground then shades past 65504, so an unclamped terrain pass saturates the target. Repeatable frames turn off the volumetrics, whose additive in-scatter the shading clamps do not bound and which reaches 65504 at this exposure. | exact |
| Raw read-back feedback | In the default scene at a 45 degree sun, without repeatable frames, every frame is pre-exposed by the raw read-back exposure as the game does. After 60 frames at the default adaptation speed, the pre-exposure of the next 8 frames spans at most one histogram bin, 12/254 stops. It measures 7e-4 stops. | one bin |

`SceneLightingTests` covers these cases.

| Case | Proves | Tolerance |
|---|---|---|
| Point light | With repeatable frames, a white light at a Faker position 0.3 above the ground, with a flux of `4 * pi * 4 * E_sun * 0.3^2` so the ground under it receives four times the sun's illuminance, and a range of 2, raises the mean display luminance of the texels within 2 pixels of the ground under it more than 1.5 times, and leaves every scene color texel more than 40 pixels away unchanged. The far texels compare scene color, because the light raises the metered average, which lowers the exposure of the whole display. | 1e-3 per channel for the far texels |
| IBL | With `UseIbl` on, the mean scene luminance on two pillar faces that face away from the sun, so only the ambient lights them, differs by more than 5% from the fallback ambient, and every scene color texel is finite. | 5% |
| Static mesh | With repeatable frames, a 1 by 1 quad with a white 1 by 1 texture sampled at v = 1, placed at a Faker position on the ground, displays brighter at its center than every texel of the lower half of the frame without it, and the graph declares the same passes with and without it. | none |

`SceneMaterialTests` covers block materials with 16 by 16 materials added through `SyntheticScene(device, materialBlocks)` and repeatable frames.

| Case | Proves | Tolerance |
|---|---|---|
| Emission | At the night preset's sun elevation of -60 degrees, which has no sunlight, a block at (6, 1, -6) with a white albedo and a specular alpha of 254 raises the mean scene color channel within 1.5 pixels of its -Z face's center, over the same block with alpha 255 rendered in its place and rescaled to the emitting frame's pre-exposure, by 1000 times the emitting frame's `PreExposure`. | 5% |
| Parallax | A wall of five blocks from (6, 1, -6) to (10, 1, -6), whose material has a checker albedo of a dark and a bright Faker color in 4-texel cells and a height of 1 in its left half and 255 in its right half, changes the mean absolute scene color channel within 1.5 pixels of each -Z face's center between `UseParallax` off and on by more than 10% of the wall's mean channel. | 10% |
| Flat parallax | The same wall with a height of 255 everywhere has the same scene color in every texel with `UseParallax` off and on. | 1e-3 per channel |
| Face seams | With bloom off, a wall of sixteen blocks from (0, 1, -6) to (15, 1, -6) whose albedo is a dark Faker color in the 6 texel columns at each u edge and a bright Faker color between them shows the same scene color, within 1.5 pixels vertically and 0.5 pixels horizontally of each of the fifteen seams between its -Z faces at mid-height, as the same wall with the dark color everywhere. A layer decode that changes value inside a helper lane fails it, because the derivatives across the seam then select a mip that mixes in the bright color. | 10% of the uniform wall's mean channel, per texel |
| Vertical clamp | With bloom off and a Faker pre-exposure between EV100 13 and 15, the same sixteen-block wall whose material does not tile vertically, has a bright Faker color in its top half and a dark Faker color in its bottom half, and has a height of 1 everywhere shows the same scene color, within 1.5 pixels of the point at v = 0.9 on each inner face, as the same wall with the dark color everywhere. Parallax shifts those texels past the face's bottom edge, where a wrapping sampler reads the bright top rows. | 10% of the dark wall's mean channel, per texel |

### Static meshes

`GpuStaticMesh` in `SharpCraft.Engine.Rendering.Meshes` holds one textured model, such as the torch, and draws it once per placement inside the opaque geometry. `StaticMeshUploader(device).Upload(commands, mesh)` creates it from a `StaticMeshData(Name, Vertices, Texture)`, recording into a caller's open frame outside a rendering scope. It stages the pos(3)/uv(2)/normal(3) vertices in a 16-byte-aligned upload allocation, creates a `DeviceLocal` vertex buffer named `Name` with `ShaderResource` and `CopyDest` usage, a stride of 32, and a raw view over the whole buffer, and records the copy and a buffer barrier from `Copy` and `CopyDest` to `VertexShading` and `ShaderResource`. The texture uploads through `TextureUploader` as `Rgba8Unorm`.

| Member | Behavior |
|---|---|
| `Place(position)` | Adds a placement. |
| `Placements` | The placements in the order they were added. |
| `Record(commands)` | Pushes `StaticMeshConstants` and draws the vertex count once per placement. The caller binds the pipeline and the frame constants first. |
| `Release()` | Releases the vertex buffer, its view, the texture, and its view through the device's release queue. |

Placements take no lock. `Game.PlaceTorch` runs from the keyboard's `KeyUp` handler, which Silk.NET raises while processing window events inside `IWindow.Run`, the same thread that raises `Render`, so no second thread touches the placement list.

The texture is `Rgba8Unorm`, linear, sampled through `SamplerPointClamp` with nearest filtering and clamped edges. The Block texture filtering decision covers the block texture arrays only.

`Passes/StaticMesh.hlsl` takes `StaticMeshConstants` from Shared structs. `VSMain` in `Passes/StaticMesh.hlsl` pulls the 32-byte vertex from the `ByteAddressBuffer` at `VertexBufferIndex`, with position at byte 0, uv at 12, and normal at 20, adds `Position`, and projects with `FrameConstants.ViewProjection` from `CONSTANT_BUFFER(FrameConstants, g_Frame)` at `b1`. `PSMain` samples the texture at `TextureIndex` through `SamplerPointClamp`, discards alpha below 0.5, and returns `albedo * (0.30 + sunRadiance * max(dot(n, l), 0) * 0.8)` plus the emissive `albedo * smoothstep(0.58, 0.85, uv.y) * 4`, clamped per channel at `HalfPrecisionSceneCeiling` as `terrain_ps` clamps, where `sunRadiance` is `g_Frame.SunColor * g_Frame.SunIlluminance` and `l` is `-g_Frame.SunDirection`. The terrain pass draws static meshes into the `Rgba16Float` scene color and the `D32Float` depth with `DepthTest(D32Float, Greater, true)`, `CullMode.None` because the models are double-sided, and `BlendMode.Opaque`. The depth prepass draws them first with `static_mesh_prepass_ps` and the same state into the prepass targets, as Ambient occlusion describes, so the screen-space passes see them.

| Behavior | Reason |
|---|---|
| The uv is used unflipped. | Direct3D 12 and Vulkan both sample the first row of an `RgbaImage` at v = 0, which is the row order `TorchModel` builds its texture and uvs in. |
| The normal is not transformed. | A placement is a pure translation, which leaves normals unchanged. |

`StaticMeshTests` in `RhiGpu` draw with the `static_mesh_vs` and `static_mesh_ps` pipeline on both backends. Each test uploads a 1 by 1 quad facing a reversed-Z camera at a Faker position, with a 2 by 8 texture whose rows hold a Faker handle color, a Faker glow color in the top row (v above 0.875), and one transparent texel. It fills `FrameConstants` with a Faker sun and draws into a 128 by 128 `Rgba16Float` target over a `D32Float` depth. A handle texel equals `albedo * (0.30 + sunRadiance * max(dot(n, l), 0) * 0.8)`, a glow texel adds `albedo * 4`, the transparent texel leaves the clear color, and a second placement draws a second copy. Each read texel is the pixel under a uv at the center of its texel, at least two pixels from any texel edge, so point sampling returns exactly that texel's albedo and the error is half-float rounding. The lit values are therefore checked within 1% of the largest channel and the clear color within 1e-3.

## Block materials

### Common/LabPbr.hlsli

Block materials follow LabPBR 1.3. Each block has a `_n` texture and a `_s` texture, sampled as UNORM, so every channel arrives as a float in [0, 1].

| Texture | Red | Green | Blue | Alpha |
|---|---|---|---|---|
| `_n` | Normal x, 0 left to 255 right | Normal y in DirectX convention, 0 up to 255 down | Ambient occlusion, linear, 255 is no occlusion | Height, linear, 255 is the surface and 0 is 25% depth |
| `_s` | Perceptual smoothness | F0 or metal code | Porosity and subsurface scattering, which SharpCraft ignores | Emission code |

Every material shader shares the canonical tangent frame (T, B, N). T points along increasing u, B points along decreasing v, which is texture up because v = 0 is the top row on both backends, and N points out of the surface. A decoded normal is expressed in this frame, so LabPBR's green channel maps to frame y = 1 - 2G.

| Function | Returns |
|---|---|
| `DecodeLabPbrNormal(texel)` | `LabPbrNormal(Normal, AmbientOcclusion, Height)`. `Normal` is `normalize(x, y, sqrt(saturate(1 - x² - y²)))` with x = 2R - 1 and y = 1 - 2G. `AmbientOcclusion` is B and `Height` is A. |
| `DecodeLabPbrSpecular(texel, albedo)` | `LabPbrSpecular(PerceptualRoughness, F0, Metallic, Emission)`. `PerceptualRoughness` is 1 - R. |

`DecodeLabPbrSpecular` compares channel codes as `round(channel * 255)`.

| Code | Decodes to |
|---|---|
| Green 0 to 229 | `F0` is the gray code / 255 and `Metallic` is 0. |
| Green 230 to 255 | `Metallic` is 1 and `F0` is the albedo, as the top Decisions table describes. |
| Alpha 0 to 254 | `Emission` is code / 254. |
| Alpha 255 | `Emission` is 0. |

`terrain_ps` passes the decoded `F0` to `CalcPbrLighting` and `EvaluateIbl`, which both take `F0` rather than deriving it from the albedo and metallic. The `Furnace.hlsl` probe passes `lerp(0.04, albedo, metallic)`. The water and static mesh shaders call neither.

`LabPbrDecodeTests` in `RhiGpu` run the probe `LabPbrDecode.hlsl` on both backends. Its `CSNormal`, `CSSurface`, and `CSF0` entries store the decoded normal and ambient occlusion, then the height, roughness, metallic, and emission, then `F0`. The cases cover the neutral normal (128, 128), green 0 and 255 as frame y +1 and -1, red 255 as x +1, ambient occlusion and height of Faker codes, smoothness 255 as roughness 0, green 10 as `F0` 10/255 with metallic 0, green 230 and 255 as metallic 1 with a Faker albedo as `F0`, and emission codes 254, 127, and 255. Normals are checked within 1e-3 and every other value within 1e-5.

### Block texture mips

`BlockMipChain` in `SharpCraft.Engine.Rendering.Textures` builds the CPU mip chains of the block texture arrays. Each array is a `TextureArrayData(Size, LayerCount, Mips)` of square RGBA8 layers, where `Mips[m]` holds every layer of mip `m` back to back, layer-major, at `max(Size >> m, 1)^2 * 4` bytes per layer. Mip 0 is the input, and every texel of mip `m` is computed from its full `2^m` by `2^m` footprint in mip 0. Bytes are rounded half away from zero.

| Member | Behavior |
|---|---|
| `CalculateMipCount(size)` | Returns `floor(log2(size)) + 1` for a power of two of at least 1 and throws `ArgumentException` otherwise. |
| `BuildAlbedo(size, layers)` | Takes sRGB layers of `size * size * 4` bytes. RGB is decoded to linear, averaged, and encoded back to sRGB. Alpha is averaged linearly. |
| `BuildMaterial(size, normalLayers, specularLayers)` | Takes LabPBR 1.3 `_n` and `_s` layers of equal count and size, and returns the normal and specular arrays. |

A layer of the wrong length, a size that is not a power of two, or differing normal and specular layer counts throw `ArgumentException`.

`BuildMaterial` applies these rules per footprint.

| Channel | Rule |
|---|---|
| `_n` RG | Each texel decodes to the unit vector `(x, y, sqrt(1 - x^2 - y^2))` with `x, y = channel / 255 * 2 - 1`. The vectors are averaged in double precision, `L` is the length of the average, and the normalized average's x and y are encoded back. |
| `_n` B, A | Ambient occlusion and height are averaged linearly. |
| `_s` R | Each texel's GGX alpha squared is `(1 - R / 255)^4`. The footprint mean goes through `Toksvig.AdjustAlphaSquared(alphaSquared, L)`, which returns `alpha'^2 = clamp(alphaSquared + (1 - L) / L, 0, 1)`. The smoothness written is `1 - (alpha'^2)^(1/4)`. |
| `_s` G | Averaged when every footprint texel is below 230. Otherwise the most frequent value, ties to the lowest. |
| `_s` B | Porosity and subsurface scattering are averaged linearly. |
| `_s` A | 255 counts as 0 emission. A rounded average of 0 writes 255, and any other average is clamped to 254. |

The normal average runs in double precision because the fourth root in the smoothness conversion magnifies error. A uniform footprint's `L` must convert to exactly 1.0f, or a smoothness near 255 drops by several steps.

### Block texture arrays

Four types in `SharpCraft.Engine.Rendering.Textures` turn the registered `BlockMaterial`s into the albedo, normal, and specular texture arrays and map each block face to a layer.

| Type | Role |
|---|---|
| `BlockMaterialImages(Size, Albedo, Normal, Specular)` | One material's RGBA8 texels, all `Size` by `Size`, and `TilesVertically`, true unless set. `Create(albedo, normal, specular)` takes `RgbaImage`s and throws `ArgumentException` naming the parameter when the albedo is not a square power of two or a map differs from it in size. A missing normal map fills with (128, 128, 255, 255), the flat normal. A missing specular map fills with (77, 10, 0, 255), which is perceptual roughness 0.7, F0 of about 0.04, and no emission. |
| `BlockMaterialLoader.Load(material)` | Decodes the material's PNGs as RGBA with StbImageSharp and returns `BlockMaterialImages.Create` with the material's `TilesVertically`. A missing file throws `FileNotFoundException`. |
| `BlockTextureArrayBuilder.Build(materials)` | Takes an ordered list of material locations and images and returns `BlockTextureArrays(Albedo, Normal, Specular, Layers)`. Layer `i` holds the `i`-th material in all three arrays, and `Layers` maps each location to a `BlockTextureLayer(Index, TilesVertically)`. The arrays take the largest material size, and a smaller material is upscaled nearest-neighbor by its integer factor. Albedo mips come from `BlockMipChain.BuildAlbedo` and the normal and specular mips from `BlockMipChain.BuildMaterial`. An empty list throws `ArgumentException`. |
| `BlockTextureLayers(layers, blocks)` | `ResolveUvs(blockId, direction, uvs)` matches `Chunk.UvResolver`, so `ChunkMesher` meshes against arrays unchanged. Up takes `MaterialTop ?? MaterialSides`, Down takes `MaterialBottom ?? MaterialSides`, and every other face takes `MaterialSides`. It writes the corners (0, 1), (1, 1), (1, 0), (0, 0) in the order `ChunkMesher` expects, with each u encoded as `2 * layer + u` as the Terrain layer index decision describes. A material that does not tile vertically raises every v by 2, which selects the sampler that clamps v. An unknown block, a face with no material, or a material with no layer writes zeros. |

`BlockMaterialImagesTests`, `BlockTextureArrayBuilderTests`, and `BlockTextureLayersTests` cover the fills and both rejections, the layer order, the largest size, the replication of a 1 by 1 material across a 2 by 2 layer, the empty input, the face selection with its fallbacks, the encoding of a Faker layer, the raised v of a material that does not tile vertically, and the zero cases.

### GpuBlockTextures

`GpuBlockTextures.Upload(device, arrays)` in `SharpCraft.Engine.Rendering.Textures` runs three `TextureArrayUploader` uploads of a `BlockTextureArrays` outside any open frame. The albedo array is `Rgba8UnormSrgb`, so sampling decodes it to linear, and the normal and specular arrays are `Rgba8Unorm`. `Materials` returns the three `Texture2DArray` views as `TerrainMaterials(Albedo, Normal, Specular)`, and `Release` releases every texture and view through the device's release queue. It is build-verified, and the scene tests draw every frame through it.

### Parallax occlusion mapping

`Common/Parallax.hlsli` traces parallax occlusion from the LabPBR height in the normal map's alpha, where 255 is the surface and 0 is the deepest point. The caller supplies the depth scale in uv units for a height of 0, and LabPBR defines that depth as 25% of a block, so `terrain_ps` passes a `ParallaxDepth` of 0.25 over a face's 0 to 1 uv.

The trace works in the canonical tangent frame of Common/LabPbr.hlsli, so moving along +T is +u and moving along +B is -v.

| Function | Behavior |
|---|---|
| `CalculateCotangentFrame(normal, worldPosition, uv, out tangent, out bitangent)` | Projects the `ddx` and `ddy` of the world position perpendicular to N and weights them by the uv derivatives, which gives the surface gradients of u and v. It flips both by the sign of the screen-space orientation, so either sign of `normal` gives the same frame, then returns the unit gradient of u as T and the negated unit gradient of v as B. Both are perpendicular to N, and for a uv mapping without shear, as on every block face, they are the directions of increasing u and decreasing v. |
| `TraceParallaxOcclusion(normalMap, samplerState, layer, uv, viewTangent, depth, minSteps, maxSteps)` | `viewTangent` is the surface-to-camera direction in (T, B, N). The full shift at the deepest point is `depth * (-viewTangent.x, viewTangent.y) / viewTangent.z` in uv. The step count is `lerp(maxSteps, minSteps, saturate(abs(viewTangent.z)))` truncated, so a grazing view takes `maxSteps` and a head-on view takes `minSteps`. Step i of n samples at the fraction i / n of the full shift and compares the layer depth i / n with `1 - alpha`, sampled through `SampleGrad` with the `ddx` and `ddy` of the unshifted uv. A surface depth of 0 at the unshifted uv returns the uv unchanged. At the first step whose layer depth reaches the surface depth, it returns the uv interpolated linearly between the previous and the current step where the gap between layer and surface crosses zero. |

`SampleGrad` keeps the trace legal inside its variable-length loop and keeps every step on the mip the unshifted uv selects. The step's layer depth is computed from the integer step index, so the last step lands exactly on the full shift.

`ParallaxTests` in `RhiGpu` runs on both backends through `ParallaxProbe.hlsl` and `ParallaxProbeRig`. The probe takes `ParallaxProbeConstants` at `b1`, where the world position and uv are linear functions of `SV_Position`, and draws a full-screen triangle into 4 by 4 `Rgba32Float` targets. `PSFrame` writes T and B into two targets, and `PSTrace` writes the traced uv over a two-layer `Rgba8Unorm` array whose other layer holds the inverted heights.

| Case | Proves | Tolerance |
|---|---|---|
| Frame | With a Faker rotation for (T, B, N), a Faker sign on N, Faker world units per u and per v, and a Faker rotated and possibly mirrored uv per pixel, T and B equal the rotated axes at every pixel. | 1e-4 |
| Surface | A height of 255 at a Faker oblique view returns the uv. | 1e-4 |
| Head-on | A Faker height at the view (0, 0, 1) returns the uv. | 1e-4 |
| Deepest | A height of 0 at a Faker oblique view whose N component is 0.5 to 0.95 shifts the uv by the full shift. | 1e-4 |
| Grazing fade | A height of 0 at a Faker view whose N component is 0.2 to 0.5 shifts the uv by the full shift times `(N - 0.2) / 0.3`. | 1e-4 |
| Grazing | A height of 0 at a Faker view whose N component is 0.02 to 0.2 returns the uv. | 1e-4 |
| Step | A texture whose left half has height 0 and right half height 128, traced from a Faker uv whose ray meets the wall at u = 0.5 at a Faker fraction between 0.6 and 0.9 of the full depth, stops within one step's span of that point. | The full shift's length over the step count, plus 1e-4 |

`SceneMaterialTests`, described in Scene tests, cover emission and parallax through the whole terrain pass.

## Chunk meshes on the RHI

`GpuChunkMeshStore(IGpuDevice, ChunkMeshManager)` in `SharpCraft.Engine.Rendering.Chunks` keeps the opaque mesh and the transparent (water) mesh of every loaded chunk in GPU buffers. `ChunkMesher` routes every block with `BlockFlags.Transparent` into `TransparentMesh`, so in the base game that mesh holds the water faces.

| Type | Role |
|---|---|
| `GpuChunkMesh(Vertices, VertexView, Indices, IndexCount, Origin)` | One chunk's opaque or water mesh. `Origin` is the chunk's `WorldPosition`. |
| `ChunkUpload(Mesh, Vertices, IndexData)` | A mesh's data staged in the upload ring. `Record(commands)` records the two `CopyBuffer` calls into the mesh's buffers. |
| `ChunkResidency<T>` | Pure bookkeeping of which chunks hold GPU data. `Set` returns the value it replaced, `Remove` returns the removed value, and `Retain(loadedChunks)` removes and returns the values of every chunk not in the list. |
| `GpuChunkMeshResidency(device, namePrefix)` | Internal. Holds one kind of mesh in a `ChunkResidency<GpuChunkMesh>` and owns its buffers. `Store(chunk, mesh)` creates the buffers and returns the `ChunkUpload` for a non-empty mesh, removes the entry for an empty one, and releases whatever it replaced or removed. `Retain(loadedChunks)` releases the meshes of unloaded chunks. The store holds one for opaque meshes and one for water meshes. |
| `ChunkUploadBudget.CountFitting(sizes, budget)` | Pure. Counts the leading queued uploads whose sizes sum to at most the budget, and returns at least one when any are queued. |

**Buffers.** Both kinds use the same buffers. The vertex buffer is `DeviceLocal` with `ShaderResource` and `CopyDest` usage, a stride of 32, and a raw view over the whole buffer. The index buffer is `DeviceLocal` with `Index` and `CopyDest` usage and is bound as `IndexFormat.UInt32`. Opaque debug names are `Chunk {X},{Z} vertices` and `Chunk {X},{Z} indices`, and water debug names are `Chunk {X},{Z} water vertices` and `Chunk {X},{Z} water indices`.

**Update.** `Update(loadedChunks)` releases the opaque and water buffers and views of every chunk that is no longer loaded, drops such chunks from the meshed queue, and enqueues every loaded chunk whose `IsDirty` is set into `ChunkMeshManager`.

**PrepareUploads.** `PrepareUploads()` runs between `BeginFrame` and `EndFrame`, because it allocates from the frame's upload slice. It calls `ChunkMeshManager.Process`, moves every completed chunk into the store's meshed queue unless the chunk is already queued, and reads each queued chunk's `OpaqueMesh` and `TransparentMesh` together under one `lock (chunk)`, so both meshes come from the same read. `ChunkUploadBudget` then picks the leading chunks whose opaque and water vertex and index bytes together fit in 32 MB, and the rest stay queued for the next frame. Budgeting per chunk rather than per mesh keeps a chunk's opaque and water meshes in the same frame, so a remesh never draws new ground under old water. For each picked chunk the store handles each kind independently. A non-empty mesh is staged in 16-byte-aligned upload allocations, gets new buffers and a view, replaces the previous mesh of that kind, and releases it. An empty mesh removes and releases that kind's entry. The returned list holds the opaque and water uploads, so the frame's upload pass copies both and the terrain pass's buffer reads move both to their read states. Release is deferred by the device's release queue, so a frame in flight keeps drawing the old buffers.

**Counters.** `Meshes` holds every resident opaque `GpuChunkMesh` and `WaterMeshes` every resident water `GpuChunkMesh`. A chunk with only water appears in `WaterMeshes` alone. `MeshedChunks` lists, in order, the chunks the latest `PrepareUploads` call took into the store, whether their meshes were empty or not, and is empty before the first call and after a call that took none. `PendingMeshes` is `ChunkMeshManager.ProcessingChunksCount`, which already includes the dirty chunks, plus the meshed chunks waiting for upload. A chunk that finishes meshing after a `PrepareUploads` call is counted again at the next call, because `ChunkMeshManager` does not expose its completed queue.

`Dispose` releases every buffer and view the store holds.

**Tests.** `GpuChunkMeshStoreTests` runs on both backends. Its water tests build chunks from the real `World`, `Chunk`, and `BlockRegistry` with a ground block and a `Transparent | Fluid` water block. They check that a chunk with water over ground fills the water buffers with exactly `TransparentMesh` and the opaque buffers with exactly `OpaqueMesh`, that a chunk with only water leaves `Meshes` empty and `WaterMeshes` with one mesh, that a remesh which removes the water empties `WaterMeshes` with validation clean across two more frames, and that `Update` without the chunk empties both collections.

## ImGui

`ImGuiRenderer` in `SharpCraft.Engine.Rendering.Gpu` draws ImGui through the RHI on both backends. Its constructor takes the device and an `ImGuiRendererSetup(ShaderLibrary Shaders, Format TargetFormat)` and creates one graphics pipeline from `imgui_vs` and `imgui_ps` with the target format, `CullMode.None`, and `BlendMode.AlphaBlend`. The client calls three entry points.

| Call | When | Effect |
|---|---|---|
| `PrepareFrame(commands)` | Every frame, before `ImGui.NewFrame` and outside a rendering scope | On the first call, uploads the font atlas from `GetTexDataAsRGBA32`, stores its view as the font texture id, and sets `ImGuiBackendFlags.RendererHasVtxOffset`. Later calls do nothing. |
| `Render(commands, drawData)` | Inside `BeginRendering` on the target | Records the draw data. |
| `ToTextureId(view)` | When passing a texture to `ImGui.Image` | Converts a `BindlessIndex` into the `nint` texture id. |

`Render` copies every list's 20-byte `ImDrawVert` records into one upload allocation and every 16-bit index into another, binds the index allocation as the index buffer, and sets the viewport to the display size in framebuffer pixels. Each draw command pushes `ImGuiConstants`, the C# mirror of `Shared/ImGuiConstants.hlsli`.

| Field | Value |
|---|---|
| `Scale` | `(2 / width, -2 / height)` of the display size |
| `Translate` | `(-1 - 2 * displayX / width, 1 + 2 * displayY / height)` |
| `VertexBufferIndex` | The vertex allocation's `RawView` |
| `VertexByteOffset` | The vertex allocation's offset plus `(list vertex base + VtxOffset) * 20` |
| `TextureIndex` | The command's texture id |

`DrawIndexed` always passes a vertex offset of 0, because the vertex base lives in `VertexByteOffset` and `SV_VertexID` then equals the index value on both backends. Texture ids are `BindlessIndex` values carried in `nint`, so any sampled view in the resource heap can be drawn without a binding table. User callbacks in draw commands are not supported.

`ClipRectScissor.Convert(clipRect, ImGuiViewportTransform)` turns a clip rectangle into a scissor. It subtracts the display position, multiplies by the framebuffer scale, clamps both corners to the framebuffer, and truncates to whole pixels. An empty or inverted clip returns a zero-size rectangle, and `Render` skips that draw.

`TextureUploader.Upload(commands, RgbaImage, format)` creates a texture in `format`, `Rgba8Unorm` by default, with `ShaderResource` and `CopyDest` usage and copies the image rows into an upload allocation at `TextureCopy.RowPitch`. The allocation is aligned to `TextureCopy.PlacementAlignment`. It records a barrier from `Undefined` with `Discard` to `CopyDest`, the copy, and a barrier from `CopyDest` to `ShaderResource` for pixel shading, then creates the sampled view. It returns `UploadedTexture(Texture, View)`, and the caller releases both. The client uploads the HUD avatar and the hotbar's block icons through it.

`TextureArrayUploader.Upload(TextureArrayData, format, name)` in `SharpCraft.Engine.Rendering.Gpu` creates a `Texture2D` with `ArrayLayers = LayerCount`, `MipLevels = Mips.Count`, and `ShaderResource` and `CopyDest` usage, and is called outside any open frame. It opens a frame and records one barrier from `Undefined` with `Discard` to `CopyDest` over every mip and layer. It then stages each layer of each mip in its own upload allocation at `TextureCopy.RowPitch`, aligned to `TextureCopy.PlacementAlignment`, and records a `CopyBufferToTexture` for it. When `MeasureUploadSpace` is below the next allocation, it ends the frame and opens another, and the texture stays in `CopyDest` across the frames. The last frame records one barrier to `ShaderResource` for pixel shading, and a frame is always ended, so a subresource larger than an empty slice throws `UploadRingExhaustedException` with no frame left open. It returns `UploadedTexture(Texture, View)` with a `Texture2DArray` view over every mip and layer, and the caller releases both. A GPU test uploads 260 layers of 256 by 256, which total 65 MiB against the 64 MiB slice, and reads back the first and last layers. Its GPU tests compare `Rgba8UnormSrgb` loads against the exact sRGB decode within 1/255, because the RTX 4070 Ti SUPER returns decoded values up to 0.004 from the exact curve on both backends.

## Clustered lights

Point lights, the torch's light among them, are culled into per-cluster light lists by one compute pass per frame. The grid splits the screen into 16 by 9 tiles and the view depth into 24 exponential slices between 0.1 and 400 view-space units, which gives 3,456 clusters. A frame culls at most 256 lights and a cluster holds at most 100. Tile row 0 is the top of the screen, because `SV_Position` has a top-left origin on both backends. View space is right-handed with the camera looking down -Z, as `System.Numerics` builds it.

The top Decisions table holds the fixed per-cluster slots, the inline AABB, and the lights in the upload ring.

| Decision | Reason |
|---|---|
| The cluster bounds depend only on the cluster index and the projection's half-field-of-view tangents, so neither `ClusterBounds` nor `ClusterCullConstants` carries the screen size. | A tile's edges sit at `screenSize * x / 16` pixels, which is the NDC coordinate `2x / 16 - 1` for any screen size, so the screen size cancels out of the bounds. |
| `LightClusters` takes the `PipelineLibrary` in its constructor, and `LightClusterFrame` has no screen size. | `AddPass` keeps to two parameters, and the cull reads nothing that depends on the screen size. |
| The count and index buffers also carry `CopySource` usage. | The GPU tests copy them to readback buffers. |
| Imports start and end in `BufferAccess(PixelShading, ShaderResource)`. | That is where the shading passes read the lists, so the graph emits one barrier into the cull and one back out. |

### Pure cluster math

`ClusterGrid` in `SharpCraft.Engine.Rendering.Lighting` holds the grid constants (`TilesX`, `TilesY`, `Slices`, `ClusterCount`, `NearDepth`, `FarDepth`, `MaxLights`, `MaxLightsPerCluster`) and three functions that `Common/Clusters.hlsli` mirrors.

- `FindSlice(viewZ)` takes the depth `max(-viewZ, NearDepth)` and returns `floor(log(depth / NearDepth) / log(FarDepth / NearDepth) * Slices)` clamped to [0, `Slices` - 1]. A point behind the camera falls in slice 0 and a point beyond the far depth in the last slice.
- `FindClusterIndex(pixel, viewZ, screenSize)` returns `x + y * TilesX + slice * TilesX * TilesY`, where the tile is `floor(pixel / (screenSize / tiles))` clamped to the grid.
- `CalculateBounds(index, tanHalfFov)` returns the view-space `ClusterBounds(Min, Max)` of the cluster. `tanHalfFov` is `(1 / M11, 1 / M22)` of the projection. The tile's top-left and bottom-right corners become view rays `(ndc * tanHalfFov, -1)`, with NDC Y equal to `1 - 2y / TilesY`, and the box spans both rays scaled by the slice's start depth `NearDepth * (FarDepth / NearDepth)^(slice / Slices)` and by the next slice's start depth.

`ClusterLightAssignment.Assign(bounds, lights)` returns, in ascending order, the indices of the `ViewSpaceSphere(Center, Radius)` lights whose clamped closest point on the box lies within the radius, stopping at `MaxLightsPerCluster`. It is the CPU reference that the GPU test compares the cull against.

### Shaders

The light list holds `PointLight` records and the cull reads `ClusterCullConstants`, both in Shared structs. `Common/Clusters.hlsli` holds `static const` mirrors of the grid constants and the shader side of the grid.

| Function | Contents |
|---|---|
| `ClusterSlice(viewZ)` | `ClusterGrid.FindSlice`. |
| `ClusterIndex(pixel, viewZ, screenSize)` | `ClusterGrid.FindClusterIndex`, with `SV_Position.xy` as the pixel. |
| `ClusterBounds(index, tanHalfFov, out minimum, out maximum)` | `ClusterGrid.CalculateBounds`. |
| `SphereIntersectsAabb(center, radius, minimum, maximum)` | The test `ClusterLightAssignment` uses. |
| `LoadPointLight(lightsIndex, byteOffset, lightIndex)` | `ByteAddressBuffer.Load<PointLight>` at `byteOffset + lightIndex * 32`. |
| `PointLightRadiance(light, worldPosition, out toLight)` | Sets `toLight` to the normalized direction to the light. Returns `Color * Intensity * saturate(1 - (d / Range)^4)^2 / max(d * d, 0.01^2)`, which is 0 at and beyond `Range`. `PointLightFalloffTests` in `RhiGpu` run it through `PointLightFalloff.hlsl` on both backends and check 0 at and beyond the range, the 1 cm floor at distance 0, and the drop by about 4 per doubled distance when the range is far larger. |

`cluster_cull_cs` runs `[numthreads(64, 1, 1)]` with one thread per cluster and returns past `ClusterCount`. Each thread computes its cluster's bounds, transforms every light's center into view space with `View`, tests the sphere, writes up to 100 indices into its slot through the index buffer's `RWByteAddressBuffer`, and stores its count at `cluster * 4` in the count buffer.

A shading pass loops over a cluster by loading the count from the count buffer's raw view at `cluster * 4` bytes and each light index from the index buffer's raw view at `(cluster * 100 + i) * 4` bytes, then loading the light with `LoadPointLight`.

### LightClusters

`LightClusters(IGpuDevice, PipelineLibrary)` creates the two persistent `DeviceLocal` buffers with `ShaderResource`, `UnorderedAccess`, and `CopySource` usage, named `Cluster light counts` (3,456 times 4 bytes) and `Cluster light indices` (3,456 times 100 times 4 bytes), each with a raw SRV and a raw UAV. `Dispose` releases both buffers and all four views through the device.

`AddPass(graph, LightClusterFrame(View, Projection, Lights))` runs between `BeginFrame` and `EndFrame`.

1. It writes the first 256 `PointLightData` as `PointLight` records into one 16-byte-aligned upload allocation, at least one record long so the offset is valid with zero lights. `Intensity` is `Photometry.PointLightIntensity(LuminousFlux)`.
2. It writes `ClusterCullConstants` into a 256-byte-aligned upload allocation, with `TanHalfFov` from the projection and the UAV indices of both buffers.
3. It imports both buffers with `BufferAccess(PixelShading, ShaderResource)` as the initial and final state.
4. It adds the compute pass `Light clusters`, which declares `WriteBuffer` on both, sets the `cluster_cull_cs` pipeline through `ComputePipelineKey`, binds the constants with `SetConstantBuffer`, and dispatches 54 groups.

It returns `ClusterLightViews(Lights, LightsByteOffset, Counts, Indices, CountsBuffer, IndicesBuffer)`, which holds the light list's raw view and byte offset, the SRVs of both buffers, and their graph references, so shading passes declare `ReadBuffer` on the two buffers.

### Tests

`ClusterGridTests` and `ClusterLightAssignmentTests` in `tests/SharpCraft.Engine.Rendering.Tests/Lighting` cover the cluster index math and the light-list bounds. They check the slice at, inside, and beyond the near and far depths and behind the camera, both sides of every exponential slice boundary, the index of the top-left and bottom-right pixels and of a Faker pixel inside a Faker tile, that the bounds of the cluster `FindClusterIndex` returns for a projected Faker view-space point contain that point, that the top-left tile lies above and left of the view axis, and that the next slice starts where a cluster ends. The assignment keeps spheres that touch the box, drops spheres outside it, including one beyond a corner whose distance per axis is inside the radius, and caps at 100 by keeping the lowest indices.

The GPU tests in `RhiGpu` run on both backends.

| Test class | Proves | Tolerance |
|---|---|---|
| `ClusterMathTests` | `ClusterMath.hlsl`, run through `StorageReadback`, returns `ClusterIndex` equal to `ClusterGrid.FindClusterIndex` for Faker pixels, screen sizes, and depths, and `ClusterBounds` equal to `ClusterGrid.CalculateBounds` for Faker clusters and field-of-view tangents. | Exact for the index, 1e-4 relative with a 1e-6 floor for the bounds |
| `LightClustersTests` | A graph holding the `Light clusters` pass and a readback pass that copies both buffers to `Readback` buffers, run through `RenderGraphExecutor` and `PipelineLibrary` over the test output's `Shaders` directory with Faker lights in front of a Faker reversed-Z camera, gives every cluster exactly the count and index list `ClusterLightAssignment` produces. With 300 lights, where the 44 past the cap cover the whole view, no listed index reaches 256. With 120 lights at one point, every cluster whose box contains the point lists exactly indices 0 to 99. | Exact |

`ClusterMath.hlsl` has the entries `CSIndex`, `CSMinimum`, and `CSMaximum` over the pass constants `ClusterMathConstants(Pixel, ScreenSize, TanHalfFov, ViewZ, Cluster, OutputIndex)`, and stores the index as a float or a corner of the bounds. The exact comparison in `LightClustersTests` redraws any Faker light whose sphere surface lies within 5e-3 of some cluster's box, because the GPU's `pow` and matrix transform differ from the CPU's in the last bits.

## Image-based lighting

`EnvironmentLighting` in `SharpCraft.Engine.Rendering.IBL` bakes the sky into image-based lighting with compute shaders. It captures the frame's sky-view LUT into an environment cube, builds the cube's mips, convolves the diffuse irradiance cube, prefilters the GGX specular cube, and bakes the DFG lookup table once.

The top Decisions table holds the bake's ownership of its textures and barriers and the DFG table's format.

| Decision | Reason |
|---|---|
| The first bake moves the textures out of `Undefined` with `Discard`. Later bakes move them out of the read state without it. | Only the first barrier has no previous contents to keep. A later bake overwrites every texel anyway, and the read state carries the dependency on the previous frames' reads. |
| `EnvironmentLighting` creates every view at construction. | Views live as long as their textures, so the bake allocates no descriptor per frame. |
| No dispatch reads and writes the same subresource. | Each dispatch writes one mip through a `Texture2DArray` unordered-access view and reads only mips that an earlier barrier left in `ShaderResource`. |
| The bake is decided at declare time by `ScheduleBake`, and `Record` only records what was scheduled. | `FrameConstantsUpload.Create` runs before any execute lambda and must know which pre-exposure the cubes hold during the frame. Deciding in `ScheduleBake` sets `BakedPreExposure` before the frame constants are written. |
| The capture samples the frame's sky-view LUT, the one the sky pass draws, plus `NightSkyRadiance`, rather than marching the atmosphere itself. | The reflected and ambient sky then equals the drawn sky, as section 3.3 of `docs/rendering/physical-units-spec.md` requires, and the HUD's atmosphere scales reach the IBL with no second model. The LUT is pre-exposed by the bake frame's pre-exposure, which `BakedPreExposure` records. |
| `IblBakeInputs.ToSun` comes from `FrameConstantsUpload.ResolveSunDirection`, the direction the sky-view LUT is rendered for. | The LUT is parameterized by the azimuth from the sun, so the capture has to sample it with the same sun direction. Without a sun the fallback points straight down, the LUT is black, and the capture holds the night sky. |
| The cubes keep the pre-exposure of their bake frame, and shading multiplies `EvaluateIbl` and the water's prefiltered reflection by `IblExposureScale`, the frame's pre-exposure over `BakedPreExposure`. | The cubes are rebaked only when the sun moves about 1 degree, while the pre-exposure can change without a sun move, for example when the exposure adapts in a cave. A rescale per pixel costs one multiply, where rebaking on every pre-exposure change would cost the whole bake. |

### Textures and views

Every texture is `Rgba16Float` with `ShaderResource` and `UnorderedAccess` usage.

| Texture | Size | Mips | Views |
|---|---|---|---|
| Environment cube | 128 | 8 | A `Cube` view over every mip. A `Texture2DArray` shader-resource view over the six layers of each of mips 0 to 6, the downsample sources. A `Texture2DArray` unordered-access view over the six layers of each mip. |
| Irradiance cube | 32 | 1 | A `Cube` view, exposed as `Irradiance`, and a `Texture2DArray` unordered-access view. |
| Prefiltered specular cube | 128 | 5 | A `Cube` view over every mip, exposed as `Prefilter`, and a `Texture2DArray` unordered-access view per mip. Mip `m` is filtered for roughness `m / 4`. |
| DFG lookup table | 256 by 256 `Texture2D` | 1 | A shader-resource view, exposed as `Dfg`, and an unordered-access view. Texel (x, y) holds the table at N dot V `(x + 0.5) / 256` and roughness `(y + 0.5) / 256`. |

### EnvironmentLighting

`EnvironmentLighting(IGpuDevice device, PipelineLibrary pipelines)` creates the textures and views. `PrefilterMipCount` is 5. `Dispose` releases every view and texture through the device.

`ScheduleBake(inputs)` asks `IblBakeSchedule.FindBakeDirection(inputs.ToSun)`. When that returns a direction, it keeps the inputs as the pending bake and sets `BakedPreExposure` to `inputs.PreExposure`. `BakedPreExposure` is the pre-exposure the cubes hold once the pending bake is recorded, and 0 before the first bake is scheduled.

`Record(commands, skyViewIndex)` runs outside a rendering scope between `BeginFrame` and `EndFrame`. `skyViewIndex` is the heap index of the frame's sky-view LUT, already readable by compute shaders.

1. On the first call it moves the DFG table from `Undefined` to unordered access, dispatches `ibl_dfg_cs` with (32, 32, 1) groups, and moves the table to the read state.
2. It records nothing more without a pending bake. Otherwise it clears the pending bake and records it with the pending inputs.
3. It moves the three cubes to unordered access, from `Undefined` on the first bake and from the read state after it, and dispatches `ibl_sky_capture_cs` over the sky-view LUT into environment mip 0.
4. For each environment mip from 1 to 7 it moves the previous mip to `ShaderResource` for compute and dispatches `ibl_downsample_cs` into the mip. It then moves mip 7 to `ShaderResource`.
5. It dispatches `ibl_irradiance_cs` and then `ibl_prefilter_cs` once per prefiltered mip, all reading the environment's `Cube` view.
6. It moves all three cubes to the read state.

The bake is wrapped in the `IBL bake` event and the DFG bake in `IBL DFG`.

### Schedule and inputs

`IblBakeSchedule.FindBakeDirection(toSun)` returns the normalized direction on its first call and whenever the dot product of that direction with the last baked direction is at most 0.99985, which is about 1 degree, and null otherwise. It records the direction only when it returns one, so slow movement still triggers a bake once it adds up to a degree.

`IblBakeInputs(ToSun, NightSkyLuminance, PreExposure)` holds what the sky capture reads beside the sky-view LUT and the pre-exposure its values are scaled by. The sun's color, illuminance, and Mie asymmetry reach the capture through the LUT. `FromContext(context)` builds it from the render context. `ToSun` is the normalized negated `FrameConstantsUpload.ResolveSunDirection`, which is straight up without a sun. `NightSkyLuminance` is `Photometry.NightSkyLuminance` times the pre-exposure, and `PreExposure` is `Lighting.PreExposure`.

### Common/Ibl.hlsli

| Function | Contents |
|---|---|
| `CubeDirection(face, uv)` | The normalized direction through the top-left `uv` of a face in the RHI face order. With `s` and `t` equal to `uv * 2 - 1`, the faces +X, -X, +Y, -Y, +Z, and -Z map to (1, -t, -s), (-1, -t, s), (s, 1, t), (s, -1, -t), (s, -t, 1), and (-s, -t, -1). This is the Direct3D cube convention, which Vulkan shares. |
| `RadicalInverseVdc(bits)`, `Hammersley(i, n)` | The Hammersley point `i` of `n`, with the radical inverse computed by `reversebits`. |
| `ImportanceSampleGgx(xi, n, roughness)` | The GGX half vector around `n` for perceptual roughness. |
| `GeometrySchlickGgxIbl(nDotV, roughness)`, `GeometrySmithIbl(nDotV, nDotL, roughness)` | Smith geometry with the IBL remap `k = roughness^2 / 2`. |
| `FresnelSchlickRoughness(cosTheta, f0, roughness)` | Schlick Fresnel with the roughness-limited grazing reflectance. |
| `SpecularOcclusion(nDotV, ao, roughness)` | Lagarde's specular occlusion, `saturate(pow(nDotV + ao, exp2(-16 * roughness - 1)) - 1 + ao)`. |
| `CaptureSkyRadiance(direction, skyViewIndex, toSun, nightSkyLuminance)` | `SampleSkyViewLut` along the normalized direction plus `NightSkyRadiance`, the sky pass's radiance without the stars and the moon. The sun disk is a separate pass, so the capture leaves it out too. |
| `EvaluateIbl(n, geometricNormal, v, albedo, f0, metallic, roughness, ao, irradianceIndex, prefilterIndex, dfgIndex, prefilterMaxMip)` | The split-sum IBL with multi-scatter compensation, specular occlusion, and the horizon fade. It samples the irradiance cube and the DFG table through `SamplerLinearClamp` and the prefiltered cube through `SamplerTrilinearClamp` at mip `roughness * prefilterMaxMip`, all with `SampleLevel`. |

### Compute passes

Each pass takes its `Ibl*Constants` from Shared structs. Every pass runs `[numthreads(8, 8, 1)]` with one thread per texel, returns for threads outside the face, and is dispatched with `ceil(size / 8)` groups in X and Y. The cube passes dispatch 6 groups in Z, and the group's Z is the face. Each pass takes the texel center's direction from `CubeDirection`.

| Shader | Contents |
|---|---|
| `ibl_sky_capture_cs` | Writes `CaptureSkyRadiance` with alpha 1. |
| `ibl_downsample_cs` | Writes the mean of the 2 by 2 texels of the previous mip through `Load`. |
| `ibl_irradiance_cs` | A cosine-weighted convolution, stepping `phi` and `theta` by 0.025 over the hemisphere and returning `PI` times the mean. |
| `ibl_prefilter_cs` | A GGX prefilter with 256 Hammersley samples and N = V = R. Each sample reads the environment at the mip `0.5 * log2(sampleSolidAngle / texelSolidAngle)` from its PDF, or mip 0 at roughness 0. |
| `ibl_dfg_cs` | The split-sum DFG integral with 1,024 samples at N dot V `max(u, 1e-3)` and roughness `v`, written as (A, B, 0, 1). |

| Behavior | Reason |
|---|---|
| `ibl_irradiance_cs` reads environment mip 2, `log2(128 / 32)`, through `SampleLevel`. | Compute shaders have no derivatives. One texel of the 32-texel irradiance cube spans four texels of the 128-texel environment, which is the footprint of mip 2. |
| The bake writes each face through a `Texture2DArray` view from `CubeDirection`. | A compute thread knows its texel, so the bake needs no per-face view matrices and no cube vertex buffer. |

### IBL tests

`IblBakeScheduleTests` and `IblBakeInputsTests` in `tests/SharpCraft.Engine.Rendering.Tests/IBL` cover the schedule and the no-sun and sun branches of `FromContext`. The schedule bakes on its first call, skips the same direction at any length and a Faker move under 1 degree, bakes after a Faker move over 1 degree and after two small moves that add up to more than 1 degree, and measures later moves from the baked direction.

The GPU tests in `RhiGpu` run on both backends.

| Test class | Proves | Tolerance |
|---|---|---|
| `CubeConventionTests` | `CubeConvention.hlsl`'s `CSWrite` writes `CubeDirection` of every texel center of a Faker-sized `Rgba16Float` cube through a `Texture2DArray` view, and point-sampling the `Cube` view at that direction returns the texel's direction for Faker texels on every face. | 1e-3 |
| `FurnaceTests` | `Furnace.hlsl` evaluates `EvaluateIbl` with N = V = +Z against uniform 32-texel irradiance and prefiltered cubes filled through `GpuProbe.WriteLayers` and a DFG table baked by `ibl_dfg_cs`. Dielectrics and metals at six roughnesses return the furnace radiance, the result scales with radiances of 0.001 and 1000, and absorbing dielectrics never return more than they receive. | 1% |
| `IblSkyCaptureTests` | `CaptureSkyRadiance` through `AtmosphereLutRig`'s `CSCapture` equals the rig's sky view plus `NightSkyRadiance` for six sun elevations from 3 to 90 degrees and view directions, and with the sun 30 degrees below the horizon it adds `NightSkyLuminance` times the night zenith tint (0.45, 0.70, 1.40) at the zenith. | 1%, with a 1e-6 floor |
| `EnvironmentLightingTests` | Each case calls `ScheduleBake` and then `Record` inside `AtmosphereLutRig.RecordWithSkyView`, so the bake captures a real sky-view LUT for the inputs' sun elevation. After a bake with the sun at 45 degrees, every irradiance texel is finite and non-negative and the +Y face center is brighter than the -Y face center. A second bake with the same inputs leaves the irradiance unchanged. After the first bake at a Faker pre-exposure, `BakedPreExposure` is that pre-exposure. A second bake with the same direction at another Faker pre-exposure records nothing, so the irradiance and `BakedPreExposure` keep the first bake's values, and a bake after a Faker move of 2 to 30 degrees takes the new pre-exposure. | 1e-6 for the irradiance |
| `IblExposureScaleTests` | With repeatable frames and `UseIbl` on, the sun starts at a Faker twilight elevation of -6 to -2 degrees, where the ground gets no sunlight, and then rises 0.5 degrees, which changes the pre-exposure without a rebake. The mean scene luminance within 3 pixels of a Faker ground point changes by the ratio of the two pre-exposures. A water pool under a Faker twilight sun, baked at the daylight pre-exposure and then shown at 4 to 8 times it, has the same mean scene luminance within 3 pixels of its center as a pool baked and shown at that pre-exposure. | 1% |

`CubeTexelReader` reads a cube through its `Cube` view, because a cube view cannot be loaded or copied by texel. It runs `CubeConvention.hlsl`'s `CSSample`, which point-samples mip 0 at `CubeDirection` of each texel center into an `Rgba32Float` array, and reads each layer back. The furnace cases hold for any DFG values at an albedo of 1, because the multi-scatter term makes a white surface conserve energy exactly, so they prove the energy balance of `EvaluateIbl` rather than the table's contents.

## Water

`WaterGraphPass` in `SharpCraft.Engine.Rendering.Frame` shades the water meshes of `GpuChunkMeshStore.WaterMeshes` as a dielectric surface over an absorbing and scattering medium, with screen-space reflections (SSR) of the opaque scene, and applies the medium to the whole view when the camera is in water. The water passes go after the sun pass and before the output pass, so the snapshot holds the sky, terrain, and sun disk. The output pass still applies its underwater tint and wobble on top of the medium.

The top Decisions table holds the shader depth test and the opaque snapshot.

| Decision | Reason |
|---|---|
| The water pass uses `CullMode.None`, `BlendMode.Opaque`, and `LoadOp.Load` on the scene color, and writes alpha 1. | The water mesh has no bottom faces, so its top faces must draw from below. The shader composites the snapshot itself, so the blend only replaces the texel. |
| The medium is pure water with Pope and Fry (1997) absorption at 650, 550, and 450 nm, 0.340, 0.0565, and 0.00922 per meter for red, green, and blue, plus a gray particle scattering coefficient of 0.05 per meter. | Pure water absorbs red about 37 times as strongly as blue, which gives deep water its blue-green color without a hand-tuned tint. The values are Pope, R. M. and Fry, E. S., "Absorption spectrum (380-700 nm) of pure water. II. Integrating cavity measurements," Applied Optics 36, 8710-8723 (1997), as tabulated at omlc.org/spectra/water/data/pope97.txt. The scattering stands in for suspended particles, which pure water lacks. |
| The in-scatter treats the medium as lit by the downwelling ambient radiance alone, `(SunColor * SunIlluminance * sunHeight) / pi` plus, with the IBL flag, the irradiance cube at (0, 1, 0) times `IblExposureScale`, where `sunHeight` is the height of the unit vector toward the sun above the horizon, at least 0. | A single ambient radiance keeps the in-scatter a closed form over any distance. The irradiance cube already stores irradiance over pi, the radiance a white Lambertian surface reflects, so it is not divided again. |
| The water's Fresnel is the exact unpolarized dielectric reflectance with index 1.333, `FresnelDielectric(cosIncident, eta)`, which returns 1 under total internal reflection. | Schlick's approximation has no critical angle, so from below it would let the scene above show through the whole surface. |
| The water color is still clamped per channel at `HalfPrecisionSceneCeiling`. | The 0.02 roughness sun highlight exceeds the half-precision range, and an infinite texel would turn into NaN in the TAA and bloom passes. |
| `NormalStrength` is `PbrSettings.NormalStrength` whether or not `UseNormalMap` is set. | The water shader samples no normal map, so `UseNormalMap` has nothing to switch. |
| `Add` adds no snapshot and no water pass when no water mesh is in the frustum. With `IsUnderwater` it adds the underwater medium whether or not a water mesh is visible. | Neither water pass has anything to draw, while the medium fills the view around a camera in water. `WaterGraphPass` stays the medium's only caller, so `SceneRenderer` adds the water and the medium through one call. |
| The water pipeline's `GraphicsPipelineKey` carries `Format.R32Float` as its `SecondColorFormat`. | The water distance is a second color attachment of the water pass, and a key names at most two color formats because no pass writes more. |

### Passes/Water.hlsl and Passes/Copy.hlsl

`VSMain` pulls the 32-byte vertex from the `ByteAddressBuffer` at `VertexBufferIndex`, at `SV_VertexID * 32`, adds `ChunkOrigin`, raises the world Y by a three-sine wave of `FrameConstants.Time`, builds the per-face tangent and bitangent, and passes them with the world position and the normal.

`Common/WaterMedium.hlsli` holds the medium. `WaterAbsorption` is (0.340, 0.0565, 0.00922) per meter, `WaterScattering` is 0.05 per meter, and `WaterExtinction` is their sum. `CalculateWaterTransmittance(d)` is `exp(-WaterExtinction * d)`, and `CalculateWaterInScatter(d, ambient)` is `WaterScattering / WaterExtinction * (1 - T(d)) * ambient`. `CalculateWaterAmbient` returns the downwelling ambient radiance of the decisions table, and `FresnelDielectric(cosIncident, eta)` the exact unpolarized reflectance for a ray entering a medium `eta` times as dense, 1 once `(1 - cosIncident^2) / eta^2` reaches 1. `WaterLongDistance` is 1000 m, the distance the medium takes for sky texels.

`PSMain` shades the water surface with the animated normal from `WaterNormal` and writes the color to `SV_Target0` and the fragment's distance from `CameraPosition` to `SV_Target1`, the "Water distance" target.

- It loads the opaque depth at `SV_Position` from `SceneDepthIndex` and discards as described above.
- The fragment is seen from below when the dot product of the mesh normal and the direction toward the camera is negative. From below the shading normal is negated and the Fresnel uses `eta = 1 / 1.333`, so it is 1 beyond the critical angle of 48.6 degrees, and from above it uses 1.333. Either way `F` is `FresnelDielectric` of the shading normal and the direction toward the camera.
- The bed distance is the distance from the fragment to the opaque surface reconstructed at the pixel's uv, or `WaterLongDistance` where the depth is 0. The refracted uv is the pixel's uv offset by the shading normal's xz times 0.03 times `saturate(bed / 2)`. When the depth at the refracted uv is greater than the fragment's `SV_Position.z`, so the offset sample lies in front of the water, the shader falls back to the pixel's uv. The bed distance is then recomputed at the chosen uv, and `refracted` is the snapshot sampled there.
- From above, the color is `F * reflection + (1 - F) * (refracted * T(bed) + S(bed))`. The reflection is the sky reflection, which with bit 0 of `LightingFlags` samples the prefiltered cube at `PrefilterIndex` at LOD 1 times `IblExposureScale`, and otherwise is an analytic sky with the sun glint. It is multiplied by `EvaluateSkyVisibility` at the fragment's world position with the normal (0, 1, 0), as Sky visibility describes. With the SSR flag, `TraceSsr` projects the reflected ray from the fragment to 300 m away, or to where it reaches the near plane if that is closer, and calls `TraceHiZ` over the pyramid at `HiZIndex` with a thickness of 1 m, one block, and 64 iterations. It reads the snapshot at the hit and mixes it over the sky reflection by the screen-edge fade. A ray without a hit keeps the sky reflection.
- From above, the color then adds the GGX highlight of the sun, with radiance `SunColor * SunIlluminance` times 1 minus the shadow, and of each light of the fragment's cluster, with `PointLightRadiance` read through `ClusterIndex` at `SV_Position.xy` as Clustered lights describes. Each highlight is `D * G * F / (4 * nDotV * nDotL) * radiance * nDotL` at roughness 0.02, with `F` the exact Fresnel at the half vector. When `CascadeCount` is above 0 and the sun radiance is nonzero, the shadow is `CalcShadowCsm` on layer 0 of the map at `ShadowMapIndex` with `ShadowMatrix0`, `PenumbraScales.x`, `DepthRanges.x`, and `ShadowMapTexelSize`. Otherwise the water is unshadowed.
- From below, the color is `F * S(WaterLongDistance) + (1 - F) * refracted`, with no medium attenuation on the transmitted term, because the underwater medium pass attenuates the whole path from the camera.
- With bit 1 of `Flags`, the color becomes `ApplyAerialPerspective(color, SampleAerialPerspective(AerialPerspectiveIndex, uv, d))`, where `uv` is `SV_Position.xy * InverseScreenSize` and `d` is the fragment's distance from `CameraPosition`.
- The output color is clamped per channel at `HalfPrecisionSceneCeiling`, and the output alpha is 1.

`Copy.hlsl`'s `PSMain` takes `FullscreenVaryings` and returns the texel of the texture at `SourceIndex` loaded at `SV_Position`. The two shaders take `WaterConstants` and `CopyConstants` from Shared structs. `WaterConstants.SceneColorIndex` is the snapshot's view.

| Behavior | Reason |
|---|---|
| The SSR ray projects with `NdcToScreenUv`, and the bed distance's uv is `SV_Position.xy * InverseScreenSize`. | The helpers keep every uv in the top-left convention of both backends. |
| The depth test and the first bed distance `Load` the opaque depth at `SV_Position`. | A load at the pixel reads the depth texel under the pixel center with no sampler. |
| The refracted depth is sampled through `SamplerPointClamp`, and the SSR hit and the refraction sample the snapshot through `SamplerLinearClamp`, all with `SampleLevel`. | `SampleLevel` is required inside non-uniform control flow, and a point sample keeps the depth of one surface. |
| The direct-lighting Smith geometry, with `k = (roughness + 1)^2 / 8`, lives in `Water.hlsl` as `GeometrySchlickGgxDirect` and `GeometrySmithDirect`. | Water is its only user. |
| A point light past its range adds `PointLightRadiance`'s 0 instead of being skipped. | Adding 0 leaves the sum unchanged. |

### Passes/UnderwaterMedium.hlsl

`PSMain` takes `FullscreenVaryings` and `UnderwaterMediumConstants`. It loads the "Water distance" texel at `SV_Position` from `WaterDistanceIndex` when bit 0 of `Flags` is set, and `d` is that distance when it is above 0. Otherwise `d` is the distance from `CameraPosition` to the opaque surface reconstructed from the depth at `SceneDepthIndex` through `InverseViewProjection`, or `WaterLongDistance` where the depth is 0. It writes `snapshot * T(d) + S(d)` with alpha 1, where `snapshot` is the texel at `SnapshotIndex` loaded at `SV_Position` and the ambient is `CalculateWaterAmbient` of the frame's sun and IBL.

### Graph passes

`WaterDraw(Targets, Meshes, Uploads, Clusters, ShadowMap, AerialPerspective, Occupancy, HiZ)` holds the scene targets, every resident water mesh, this frame's uploaded chunk buffers, the frame's `ClusterLightViews`, the cascade array the frame constants index, or null without one, the aerial perspective atlas or null for none, the occupancy clipmap buffer this frame's occupancy upload writes, or null in a frame without an upload, and the `HiZBuffer` the reflections trace. The scene depth needs `ShaderResource` usage beside `DepthStencil`, because the water pass samples it.

`WaterGraphPass.Add(scene, draw)` selects the frustum-visible meshes with `ChunkVisibility.SelectVisible`. When there are any, it calls `OpaqueSnapshotGraphPass.Add(scene, Targets.Color, "Opaque snapshot")`, with `Effects.UseSsr` calls `HiZGraphPass.Add` over the scene depth, and adds the water pass. With `IsUnderwater` it then calls `UnderwaterMediumGraphPass.Add(scene, new UnderwaterMediumDraw(Targets, waterDistance))`, where `waterDistance` is the water pass's "Water distance" or null when no water mesh is visible. `UnderwaterMediumGraphPass.Add` copies the scene color through `OpaqueSnapshotGraphPass.Add(scene, Targets.Color, "Underwater snapshot")` and adds the medium pass. `OpaqueSnapshotGraphPass.Add(scene, sceneColor, name)` names both its pass and its texture `name`.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Opaque snapshot | Creates the `Rgba16Float` snapshot at the camera's screen size with `RenderTarget` and `ShaderResource` usage, `ReadTexture` on the scene color, and `WriteColor` on the snapshot with `DontCare`. | `fullscreen_vs`, `copy_ps`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `CopyConstants`. |
| Water | Creates the `R32Float` "Water distance" at the camera's screen size with `RenderTarget` and `ShaderResource` usage. `ReadBuffer` at `VertexShading` and `ReadIndexBuffer` on every uploaded chunk buffer, `ReadBuffer` at `PixelShading` on the cluster count and index buffers, `ReadTexture` on the snapshot, on the scene depth, on the pyramid with SSR, on the shadow map when there is one, and on the aerial perspective atlas when there is one, `ReadBuffer` at `PixelShading` on `Occupancy` when it is set, `WriteColor` on the scene color with `Load`, and `WriteColor` on the water distance with `Clear` to 0. | `water_vs`, `water_ps`, `CullMode.None`, `Opaque`, no depth, `Rgba16Float` and `R32Float` color formats | Per visible mesh, `WaterConstants` with the resolved snapshot, depth, pyramid, and atlas views, bit 0 of `Flags` set with `Effects.UseSsr` and bit 1 when there is an atlas, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. |
| Hi-Z build | As Hi-Z graph pass describes, between the snapshot and the water, with `Effects.UseSsr`. | `hiz_copy_cs`, `hiz_reduce_cs` | One dispatch per mip. |
| Underwater snapshot | As the opaque snapshot, under its own name. | `fullscreen_vs`, `copy_ps` | One full-screen triangle with `CopyConstants`. |
| Underwater medium | `ReadTexture` on the underwater snapshot, on the scene depth, and on the water distance when there is one, and `WriteColor` on the scene color with `DontCare`. | `fullscreen_vs`, `underwater_medium_ps`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `UnderwaterMediumConstants`, bit 0 of `Flags` set with a water distance, after binding the frame constants. |

### Water tests

`WaterGraphPassTests` in `tests/SharpCraft.Engine.Rendering.Tests/Frame` need no GPU. Above water, with SSR on or off, `Add` leaves the graph with no pass when the draw has no water mesh and when its only water mesh lies behind the camera. For a visible mesh it adds "Opaque snapshot" and "Water", with "Hi-Z build" between them when SSR is on. Under water it adds only "Underwater snapshot" and "Underwater medium" when no mesh is visible, and all four in that order when one is.

`WaterPassTests` in `RhiGpu` run on both backends. Each graph imports a 64 by 64 `Rgba16Float` scene color, creates a `D32Float` depth with `ShaderResource` usage in an "Opaque" pass that clears the color to the case's color and the depth to the case's depth, 0 by default, uploads a flat 128 by 128 water quad at a Faker chunk origin through `ChunkUploadGraphPass`, culls no lights through `LightClusters`, and writes the frame constants through `FrameConstantsUpload` with a 70-degree camera, a Faker sun at 20 to 40 degrees elevation, time, and normal strength. The pre-exposure is the sun's illuminance over `DaylightModel.ExtraterrestrialIlluminanceLux`, so the atmosphere's sun matches the water's. A case with an atmosphere adds `AtmosphereLutGraphPass` and `AerialPerspectiveGraphPass` after the "Opaque" pass and passes the atlas in `WaterDraw`. Opaque quads draw in the "Opaque" pass through `GpuStaticMesh` with the `static_mesh_vs` and `static_mesh_ps` pipeline. The physical cases render twice, over a Faker clear color in [0, 0.3] and one in [0.7, 1], with `NormalStrength` 0, and compare the difference of the two outputs with the difference of the clear colors. `F0` is the square of `(1 - 1.333) / (1 + 1.333)`, 0.0204, and the extinction is the medium's.

| Case | Proves | Tolerance |
|---|---|---|
| Looking straight down from 3 to 8 m above the water over a depth cleared to a bed 0.5 to 4 m below the surface | At the four center texels, the output difference over `(1 - F0)` times the clear-color difference is `exp(-extinction * d)` per channel, where `d` is the bed depth plus the wave's height at the center. Measured transmittances agree with the expected ones within 0.1%, for example (0.4121, 0.7848, 0.8737) against (0.4125, 0.7852, 0.8742) over a 2.28 m bed. | 2% relative |
| Looking up at 30 degrees elevation from 1 to 3 m below the surface | Every texel whose view ray leaves the vertical by 55 to 80 degrees, beyond the critical angle, gives the same output over both clear colors. | 1e-3 |
| Looking straight up from 1 to 3 m below the surface | At the four center texels, the output difference is `(1 - F0)` times the clear-color difference. | 2% relative |
| `IsUnderwater` with no water mesh, looking along a depth cleared to a plane 1 to 4 m ahead | Every texel's output difference is `T(d)` times the clear-color difference, where `d` is the plane's view depth times the length of the texel's view ray per unit depth. | 2% relative |
| An opaque quad between the camera and the water | The texels the quad covers equal the same frame rendered without water, and every other texel has the water's alpha of 1. | 1e-3 |
| A bright emissive wall standing on the water across from an oblique camera | The mean radiance of the lower half of the image, which holds the water and the wall's reflection, is more than 1.5 times higher with SSR than without. | 1.5 times |
| Four horizontal bars 0.6 m thick, 6.5 to 12.2 m above calm water and 20 m from a camera at 10 m, with SSR | The texel that shows each bar's mirror image is brighter with white bars than with black ones, so the trace steps over none of them. | 1e-4 |
| An aerial perspective atlas built with every atmosphere scale at 0, seen from above | The color of every texel equals the frame rendered without an atlas. | 1e-3 |
| An atlas built with a Faker Rayleigh scale of 1,500 to 2,500, seen from 40 to 60 m above with a Faker pre-exposed sun of 20 to 40 lux | Every texel is water, and its largest channel differs from the frame without an atlas by more than 1e-2. | 1e-2 |

## Ambient occlusion

`DepthPrepassGraphPass` in `SharpCraft.Engine.Rendering.Frame` renders the depth, normal-roughness, and velocity that the screen-space passes read, and `GtaoGraphPass` computes screen-space ambient occlusion from the prepass depth and normal into a one-channel texture that an ambient term multiplies by.

The top Decisions table holds the depth prepass's shaders and depth state.

| Decision | Reason |
|---|---|
| The prepass renders into its own "Prepass depth" rather than reusing the scene depth. | The occlusion feeds the ambient term of the forward pass, so GTAO runs before the terrain pass that writes the scene depth. |
| The prepass culls the chunk meshes with `ChunkVisibility.SelectVisible` under the camera's `ViewProjection` and draws every static mesh placement. | A mesh outside the frustum writes no texel of a screen-sized target. The terrain pass draws the static meshes unculled, and the prepass draws what the terrain pass draws. |
| The prepass pushes the `TerrainConstants` of `TerrainGraphPass.CreateMaterialConstants`, the three array views, `NormalStrength`, and `MaterialFlags` bits 0 to 2 from `PbrSettings`, with the chunk's `ChunkOrigin` and `VertexBufferIndex`. | `EvaluateTerrainSurface` reads the same constants in both shaders, so the prepass normal and roughness follow the same settings as the terrain's shading. Bit 3 is masked because the prepass never traces parallax, and bit 4 because the prepass reads no occlusion. |
| The normal-roughness target holds the unit world-space normal unencoded in RGB and the perceptual roughness in A, in `Rgba16Float`, and clears to (0, 0, 0, 1). | A 16-bit float keeps a sign and 11 significant bits, so each component of a unit normal is stored to within 5e-4 and needs no octahedral or [0, 1] encoding. World space needs no per-frame matrix to decode, and each reader transforms the normal into the space it works in. A cleared texel has no normal and the roughest surface. |
| The velocity is `NdcToScreenUv(current.xy / current.w) - NdcToScreenUv(previous.xy / previous.w)` of the world position under `UnjitteredViewProjection` and `PreviousViewProjection`, in top-left screen uv units, in `Rg16Float`, and clears to 0. A texel's previous uv is its unjittered uv minus its velocity. | Unjittered matrices keep the per-frame jitter out of the motion, and uv units let a reader subtract the velocity from the texel's uv directly. A cleared texel has no geometry and reprojects onto itself. |
| Water writes no velocity. | Water draws after the prepass, so TAA reprojects a water texel with the velocity of the opaque surface behind it. The two differ only by the parallax between their depths. |
| `GraphicsPipelineKey.SecondColorFormat` gives the prepass pipelines their second color attachment. | The key stays a record of values, so equal keys still hit the cache, and every other pipeline keeps its single-format key. |
| `gtao_ps` reconstructs view-space positions through `FrameConstants.InverseViewProjection` followed by `FrameConstants.View`. | The pass constants already use 36 of the 64 push constant bytes, so they have no room for an inverse projection, and the frame constants carry both matrices. |
| `gtao_ps` takes its normal from the prepass normal-roughness. | The prepass writes the shading normal of every texel, which is exact at silhouettes and cutout edges where a normal rebuilt from neighboring depths mixes two surfaces. |
| `gtao_ps` reads depth through `SamplerPointClamp` with `SampleLevel`. | Point sampling with clamped edges makes the neighbor and sample reads at the border return the edge texel. `SampleLevel` is required inside the sample loop's non-uniform control flow. |
| `FrameJitter` is `(FrameIndex % 8) / 8`. | A jitter of a whole eighth of a turn maps the eight evenly spaced directions onto each other, so every frame samples the same directions, which full GTAO in P8 replaces. |
| The ambient occlusion texture is a transient `R16Float` render target. | It holds one value in [0, 1]. |

| Type | Contents |
|---|---|
| `DepthPrepassDraw(Meshes, Uploads, Materials, StaticMeshes)` | Every resident opaque `GpuChunkMesh`, this frame's `ChunkUploadBuffers`, the frame's `TerrainMaterials` array views, and the `GpuStaticMesh` list the terrain pass draws. |
| `PrepassTargets(Depth, NormalRoughness, Velocity)` | The graph references of "Prepass depth", "Normal roughness", and "Velocity". |
| `GtaoDraw(Depth, NormalRoughness, FrameIndex)` | The prepass depth and normal-roughness and the frame counter that sets `FrameJitter`. |

### Passes/Gtao.hlsl

`PSMain` takes `FullscreenVaryings` on `fullscreen_vs`, binds `GtaoConstants` as its pass constants and `FrameConstants` at `b1`, and returns one float.

- A depth of 0 or less is the sky and returns exactly 1.
- The view position of a uv is `mul(float4(ScreenUvToNdc(uv), depth, 1), InverseViewProjection)`, divided by w and multiplied by `View`.
- The normal is the prepass world-space normal at `NormalRoughnessIndex`, loaded at `SV_Position.xy` and transformed to view space by `mul(float4(normal, 0), View)`.
- The screen radius is `Radius * 0.5 * ProjectionScale / max(-z, 1e-3)`, capped at 0.08 of the screen uv on each axis.
- The rotation is `(GtaoHash(SV_Position.xy) + FrameJitter) * TWO_PI`, where `GtaoHash` is a fractional hash of the pixel position in [0, 1).
- Each of 8 directions takes 4 steps at `(s + 1) / 4` of the screen radius. A step outside [0, 1] in uv, on the sky, or within 1e-4 of the center adds nothing. Every other step adds `saturate(1 - distance / Radius)` times `max(dot(normal, toSample), 0)`, where `toSample` is the unit vector from the center to the step's view position.
- The result is `saturate(1 - occlusion / 32 * Intensity)`.

| Behavior | Reason |
|---|---|
| The pass constants carry `DepthIndex` and `NormalRoughnessIndex`, and the texel size comes from the camera's screen size. | The depth and the normal are read through the bindless heap. |

### Ambient occlusion graph passes

`DepthPrepassGraphPass.Add(scene, draw)` returns the `PrepassTargets`, and `GtaoGraphPass.Add(scene, draw)` returns the ambient occlusion.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Depth prepass | Creates, at the camera's screen size, "Prepass depth", a `D32Float` texture with `DepthStencil` and `ShaderResource` usage, and "Normal roughness" (`Rgba16Float`) and "Velocity" (`Rg16Float`), both with `RenderTarget` and `ShaderResource` usage. `ReadBuffer` at `VertexShading` on every uploaded vertex buffer, `ReadIndexBuffer` on every uploaded index buffer, `WriteColor` with `Clear` on the normal-roughness to (0, 0, 0, 1) and on the velocity to 0, and `WriteDepth` with `Clear` to 0. | `terrain_vs`, `depth_prepass_ps`, then `static_mesh_vs`, `static_mesh_prepass_ps`, both with color formats `Rgba16Float` and `Rg16Float`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, Greater, true)` | The frame constants bound with `SetConstantBuffer`, then per visible mesh `TerrainConstants`, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. Then the static mesh pipeline, the frame constants again, and `GpuStaticMesh.Record` for each static mesh, as the terrain pass draws them. |
| GTAO | Creates "Ambient occlusion", an `R16Float` texture at the camera's screen size with `RenderTarget` and `ShaderResource` usage. `ReadTexture` on the prepass depth and normal-roughness and `WriteColor` on the occlusion with `DontCare`. | `fullscreen_vs`, `gtao_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | The frame constants at `b1` and one full-screen triangle with `GtaoConstants`, where `Radius` and `Intensity` are `Effects.SsaoRadius` and `Effects.SsaoIntensity` and `ProjectionScale` is the camera projection's `M11` and `M22`. |

### Ambient occlusion tests

`GtaoScene` in `RhiGpu` uploads a 32 by 32 meter ground quad at Y 0 centered on the origin and a unit block standing on it over the origin as two chunk meshes through `ChunkUpload` and `ChunkUploadGraphPass`, with a 2 by 2 block material uploaded through `BlockTextureArrayBuilder` and `GpuBlockTextures`, whose left column is opaque white and whose right column is transparent. The ground samples the opaque column at u = 0.25, and the block samples the transparent one at u = 0.75 when `CutOutBlock` is set. Every vertex of a mesh shares its uv, so the derivatives are zero, the sampler reads mip 0, and linear filtering at a texel center returns that texel. The camera sits at (0, 6, 14) looking at the origin with a 70 degree reversed-Z infinite projection at 320 by 180, and the context takes the default `GraphicsSettings`, an SSAO radius of 1.5 and an intensity of 2.5, with the normal map off. Zero uv derivatives leave the cotangent frame undefined, and the 8-bit flat normal decodes 0.004 off the geometric normal, so the normal map stays off to keep the prepass normal exact. `UseSpecularMap` turns the specular map off, `PreviousViewProjection` sets the matrix the velocity is measured against, null for the current one, and `AddStaticQuad(center)` adds a 1 by 1 opaque quad facing +Z, uploaded through `StaticMeshUploader` and placed at `center`. `Render(frameIndex)` adds the depth prepass and GTAO, copies the prepass depth, the occlusion, the normal-roughness, and the velocity through `GraphProbe.hlsl`'s `PSSample` into `Rgba32Float` targets, and reads them back as a `GtaoFrame(Depth, Occlusion, NormalRoughness, Velocity)`. `FindRayHit(texel, plane)` returns where the ray through a texel's center meets a plane, and `CalculateDepth(world)` returns a position's reversed-Z depth.

`GtaoTests` run on both backends with a Faker frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Ground depth | The prepass depth at the texel of a Faker ground point between the camera and the block equals the depth of the point where that texel's center ray meets the ground. | 1e-4 |
| Cutout depth | With `CutOutBlock`, the prepass depth at the texel of a Faker point on the block's front face equals the depth of the ground behind it. | 1e-4 |
| Sky depth | Every texel of the top row, which shows the sky, holds the cleared 0. | exact |
| Sky occlusion | Every texel whose depth is 0 holds exactly 1. | exact |
| Open ground | Ground at a Faker point 3 to 5 meters to the side of the block reads at least 0.95. | none |
| Block base | The mean occlusion of the ground texels along the block's front face, at a Faker gap of 0.02 to 0.1 meters, is below 0.9. | none |

`DepthPrepassTests` run on both backends with a Faker frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Ground normal | The normal at the texel of a Faker ground point is (0, 1, 0). | 1e-3 |
| Front face normal | The normal at the texel of a Faker point on the block's front face is (0, 0, 1). | 1e-3 |
| Default roughness | With `UseSpecularMap` off, every texel with a depth above 0 holds a roughness of 0.7. | 1e-3 |
| Sky | Every texel whose depth is 0 holds the normal-roughness (0, 0, 0, 1) and the velocity (0, 0). | exact |
| Still camera | With the previous view-projection equal to the current one and a static quad in view, every velocity has a length of at most 1e-6. | 1e-6 |
| Moved camera | With the previous camera translated by a Faker offset of up to 0.5 meters per axis, the velocity at the texel of a Faker ground point equals the difference of the top-left screen uvs, current minus previous, of the point where that texel's center ray meets the ground. | 2e-3 |
| Static mesh depth | A static quad at a Faker center 1.5 to 3 meters above the ground writes, at its center's texel, the depth of the point where that texel's center ray meets the quad's plane. | 1e-4 |

## Hi-Z

The Hi-Z depth pyramid holds, in every texel of every mip, the nearest reversed-Z depth of the texel's footprint in the depth it was built from. `TraceHiZ` walks a screen-space ray over it hierarchically. The water's screen-space reflections trace it, and `WaterGraphPass` builds it only in a frame that draws them. The pyramid's types live in `SharpCraft.Engine.Rendering.ScreenSpace` in the `ScreenSpace/` folder, and its graph pass lives in `Frame/`.

| Decision | Reason |
|---|---|
| `HiZBuffer` owns the pyramid as a persistent texture with an unordered-access view per mip, and the build records its own global barrier between mips, as the IBL bake owns its textures and per-mip views. The graph declares the whole texture once, with `ReadWriteStorage`. | The graph resolves only whole-texture views, and one pass that writes mip m while reading mip m - 1 cannot declare the two mips in different layouts. Every mip stays in `UnorderedAccess`, a reduction reads the previous mip through that mip's unordered-access view, and a compute-to-compute unordered-access barrier orders each dispatch after the one before it. |
| The pyramid is `R32Float`. | Reversed-Z crowds distant depths toward 0, where 16 bits lose their order, as the Single-channel format decision describes. |
| Each texel holds the maximum depth of its footprint. | Reversed-Z stores the nearest surface as the largest depth, and the trace may skip a cell only when the ray stays in front of the nearest surface in it. |
| The graph imports the pyramid from `Undefined` with no final state every frame. | The build rewrites every texel of every mip each frame, so the first barrier discards the previous contents, as the Shadow map lifetime decision describes for the cascades. |
| The last destination texel of an odd source axis also covers the source's last texel. | Every source texel then contributes to exactly one destination texel, so no edge row or column is dropped, and the cells of mip L cover the mip 0 texels from `c << L` up to `(c + 1) << L`, with the last cell reaching the edge. The trace takes its cell bounds from that rule. |
| The trace starts at the first mip 0 texel boundary past `start`. | The start texel holds the surface the ray leaves, which would otherwise be its first hit. |
| A hit reports the mip 0 depth of the surface, not the ray's depth. | The surface's depth is what lies at the hit's uv, while the ray's depth there can lie up to `thickness` behind it. |

### Hi-Z types

| Type | Contents |
|---|---|
| `HiZPyramid.CalculateMipCount(size)` | `floor(log2(max(width, height))) + 1`, the full mip chain down to one texel on the longer axis. Mip m is `max(1, size >> m)` on each axis, which `RenderGraphCompiler.CalculateMipSize` computes for the graph and the build alike. |
| `HiZBuffer(IGpuDevice device)` | `Prepare(size)` creates an `R32Float` texture named "Hi-Z" with the full mip chain and `ShaderResource` and `UnorderedAccess` usage, plus one unordered-access view per mip, on the first call. It does nothing at the same size, and at a new size it releases the texture and views through `IGpuDevice.Release` and creates new ones. `Texture`, `Desc`, `MipCount`, and `MipViews` throw `InvalidOperationException` before the first `Prepare`. `Dispose` releases the views and the texture through the release queue. |
| `HiZDraw(Depth, Buffer)` | The reversed-Z depth at the camera's screen size, with `ShaderResource` usage, and the `HiZBuffer` the build writes. |
| `HiZLevels(Texture, MipCount, Size)` | The imported pyramid, its mip count, and the size of mip 0. |

### Hi-Z graph pass

`HiZGraphPass.Add(ScenePass scene, HiZDraw draw)` returns the `HiZLevels`.

1. It prepares the buffer at the camera's screen size and imports the texture as "Hi-Z" from `Undefined` with no final state.
2. It adds the compute pass "Hi-Z build", which declares `ReadTexture` on the depth at `ComputeShading` and `ReadWriteStorage` on the whole pyramid.
3. The execute lambda dispatches `hiz_copy_cs` from the depth's bindless view into the mip 0 view. For every further mip it records a `GlobalBarrier` from `ComputeShading` and `UnorderedAccess` to `ComputeShading` and `UnorderedAccess` and dispatches `hiz_reduce_cs` from the previous mip's view into the mip's view. Each dispatch covers its destination mip with 8 by 8 groups and pushes `HiZConstants`.

The pyramid ends the pass in `UnorderedAccess`. A reader declares `ReadTexture` on `HiZLevels.Texture`, which moves every mip to `ShaderResource` in one barrier, and loads mip m with `Texture2D<float>.Load(int3(texel, m))` through `ResolveBindless`. The executor's whole-texture view of an import covers every mip, as Execute describes.

`HiZConstants`, 24 bytes, the pass constants of `hiz_copy_cs` and `hiz_reduce_cs`.

| Offset | Member | Type |
|---|---|---|
| 0 | `SourceIndex` | `uint` |
| 4 | `DestinationIndex` | `uint` |
| 8 | `SourceWidth` | `uint` |
| 12 | `SourceHeight` | `uint` |
| 16 | `DestinationWidth` | `uint` |
| 20 | `DestinationHeight` | `uint` |

### Passes/HiZ.hlsl

Both entries run `[numthreads(8, 8, 1)]` with one thread per destination texel and return for threads outside the destination.

- `CSCopy`, the `hiz_copy_cs` entry, loads the depth texel for texel from the `Texture2D<float>` at `SourceIndex` into the `RWTexture2D<float>` at `DestinationIndex`, so the sky stays 0.
- `CSReduce`, the `hiz_reduce_cs` entry, writes the maximum of the destination texel's footprint in the `RWTexture2D<float>` at `SourceIndex`. On each axis destination texel x covers source texels `2x` and `2x + 1`, plus `2x + 2` when the source axis is odd and x is the last destination texel, clamped to the source.

### Common/HiZTrace.hlsli

`TraceHiZ(hiZ, mipCount, baseSize, start, end, near, thickness, maxIterations)` returns a `HiZHit { float2 Uv; float Depth; uint Found; }`. `start` and `end` are a top-left screen uv and a reversed-Z depth each. Reversed-Z depth is affine in screen space, so the ray interpolates them linearly. `baseSize` is the size of mip 0 and `near` is the reversed-Z infinite projection's near distance, so a depth d lies at the view distance `near / d`.

- The walk runs in mip 0 texel units. At each step it loads the nearest depth of the current cell of the current mip.
- When the ray stays in front of that depth through the cell, it moves to the cell's exit and goes one mip coarser, up to the last mip.
- When the ray is at or behind that depth in the cell, or reaches it before the exit, it moves to that point and goes one mip finer.
- At mip 0 the hit is the first point where the ray depth is at most the texel's depth and the ray's view distance exceeds the surface's by at most `thickness` meters. A depth of 0 is the sky and never hits. A texel the ray passes too far behind is stepped over at mip 0.
- It returns `Found` 1 with the hit's uv and the texel's depth. It returns `Found` 0 when the ray leaves [0, 1] in uv, passes `end`, or uses `maxIterations` steps.

Each cell exit moves 0.001 of a texel along the ray's longer screen axis past the boundary, so the next step lands in the next cell.

### Hi-Z tests

The pure tests live in `tests/SharpCraft.Engine.Rendering.Tests/ScreenSpace`, and the GPU tests live in `RhiGpu` and run on both backends. `HiZRig` builds the pyramid through `HiZGraphPass` and either copies every mip through `HiZMipLoad.hlsl`, which loads a mip of the pyramid's whole-texture view into an `R32Float` storage texture for readback, or traces one ray through `HiZTraceProbe.hlsl`'s `CSMain`, which stores the `HiZHit` through `StorageReadback`.

| Test class | Kind | Proves |
|---|---|---|
| `HiZPyramidTests` | pure | `CalculateMipCount` is the floored log2 of the longer axis plus 1 for a Faker size whichever axis is longer. |
| `HiZBufferTests` | pure | On a substituted `IGpuDevice`, the first `Prepare` creates the `R32Float` texture with the full mip chain and one unordered-access view per mip, the same size keeps both, a new size releases both and creates new ones, `Dispose` releases both, and every member throws `InvalidOperationException` before the first `Prepare`. |
| `HiZBuildTests` | GPU | An `R32Float` image of Faker size with one odd and one even axis from 37 to 300, filled with Faker depths in [0, 1] of which about a fifth are exactly 0, gives a mip 0 equal to the image and every further mip equal to the maximum of each footprint computed on the CPU from the mip above it, exactly. A `D32Float` depth drawn by `DepthQuad.hlsl` at a Faker depth gives a mip 0 equal to that depth within 1e-6. |
| `HiZTraceTests` | GPU | Over an `R32Float` image of sky with a wall at a Faker distance from a Faker column on, a ray that is already behind the wall surface by a Faker overshoot of 0.2 to 1 meters at the wall's edge hits within one texel of the edge with the wall's depth when the thickness exceeds the overshoot, and returns `Found` 0 when the thickness is below it. A ray over sky only and a ray that leaves the screen return `Found` 0. Across a 1024-texel-wide image, a ray that reaches the wall's depth at a Faker column inside the wall at the far end hits within one texel of that column with `maxIterations` 40, where a texel-by-texel march would need about 1,000 steps. |

## Sky visibility

Sky visibility darkens the sky ambient of caves, interiors, and overhangs. The CPU keeps a bit clipmap of the occluding blocks around the camera, the GPU holds a copy of it in one raw buffer, and `terrain_ps` and `water_ps` trace four rays per pixel through it and scale their sky lighting by the fraction of rays that escape. The code lives in `SharpCraft.Engine.Rendering.SkyVisibility` in the `SkyVisibility/` folder.

A block occludes the sky when it is not air and its flags lack `BlockFlags.Transparent`, so water lets the sky through. Static meshes such as the torch do not occlude.

The top Decisions table holds the occupancy storage, the whole-level uploads, the coarse occupancy, the rays below the horizon, the inline tracing, the frame index without TAA, the background occupancy builds, the coarse ray origin, the top early-out, and the clipmap updates with sky visibility off.

### Occupancy types

`GridPosition(int X, int Y, int Z)` is a block or cell coordinate.

`ChunkOccupancy.Build(IChunk)` reads all 65,536 blocks of a 16 by 256 by 16 chunk and keeps three mips. Mip m has cells of 2^m blocks per axis and dimensions (16 >> m, 256 >> m, 16 >> m), and a cell is occupied when any block in its footprint occludes. `ReadMip` returns a mip's bits as 32-bit words. Cell (x, y, z) sits at bit index `(y * sizeZ + z) * sizeX + x`, in word `index >> 5` at bit `index & 31`.

`OccupancyClipmapLayout` holds the clipmap's geometry. The clipmap has three levels of 64 cells per axis, and level L has cells of c = 2^L blocks, so the levels span 64, 128, and 256 blocks. Each level is 8,192 words, or 32 KB. Cell (x, y, z) of a level sits at bit index `(y * 64 + z) * 64 + x`.

The origin of level L on each axis is `(floorDiv(floor(p / c), 8) * 8 - 32) * c`, where p is the camera position on that axis. The Y origin is then clamped to [0, 256 - 64c], so level 2 spans the whole world height. A level therefore moves only when the camera crosses an 8-cell boundary.

`OccupancyClipmap` is pure CPU state.

| Member | Behavior |
|---|---|
| `Recenter(camera)` | Moves each level whose origin changes and rebuilds that level. |
| `SetChunk(ChunkOccupancy)` | Rewrites the chunk's cells in each level it overlaps from mip L of that chunk. |
| `Retain(loadedChunks)` | Clears the cells of every chunk that is not loaded. |
| `Origins` | Each level's origin in world blocks. |
| `Tops` | The world Y of the top face of each level's highest occupied cell, or 0 for an empty level. |
| `ReadLevel(level)` | The level's 8,192 words. |
| `TakeDirtyLevels()` | The levels whose words, origin, or top changed since the previous call. Every level starts dirty. |

### ChunkOccupancyStore

`ChunkOccupancyStore` builds `ChunkOccupancy` as `IJobScheduler` jobs for the chunks that `GpuChunkMeshStore.MeshedChunks` lists after each `PrepareUploads`. A chunk whose mesh completed holds the blocks that its mesh shows, so its occupancy matches what the terrain draws.

| Member | Behavior |
|---|---|
| `Enqueue(chunks)` | Schedules one build job per chunk and stamps it with an increasing sequence number. |
| `TakeCompleted()` | Returns the builds finished since the previous call, at most one per chunk, which is the newest finished build of that chunk. A build that finishes after a newer build of the same chunk is dropped, so a stale result never replaces a newer one. |
| `PendingCount` | The builds that are not yet finished. |

A build that throws is logged as a warning with the chunk's coordinates and the exception, and counts as finished with no result.

### GPU buffer and upload pass

`GpuOccupancyClipmap` owns one `DeviceLocal` buffer named "Occupancy clipmap" of 98,304 bytes with `ShaderResource` and `CopyDest` usage and a raw SRV, exposed as `Buffer`, `Desc`, and `View`. Level L occupies the 32 KB that start at byte `L * 32768`. `Stage(clipmap)` runs inside a frame, takes the clipmap's dirty levels through `TakeDirtyLevels`, copies each into its own 32 KB upload allocation, and returns an `OccupancyUpload`, or null when no level is dirty. `OccupancyUpload.Record` records one `CopyBuffer` per staged level into that level's bytes. `CreateLighting(clipmap)` returns the `OccupancyLighting` of the buffer's view and one `float4(origin.xyz, top)` per level. `Dispose` releases the view and the buffer through the device's release queue.

`OccupancyUploadGraphPass.Add(graph, clipmap, upload)` adds the "Occupancy upload" pass only in frames that upload. The pass imports the buffer with `PixelShading` and `ShaderResource` as both its initial and final state, as `LightClusters` imports its persistent buffers, and declares it `CopyDest`. The copy therefore waits for the pixel shader reads of the frames already recorded, which still trace the buffer, and the frame ends with the buffer back in its read state. A never-used buffer accepts that initial state too, since buffers have no layout. The pass writes an import, so the compiler never culls it. The terrain and water passes declare `ReadBuffer` at `PixelShading` on the buffer in the same frames, which places the barrier from the copy to their pixel shader reads, and a frame without an upload does not import the buffer because it is already in its read state.

### SkyVisibilityClipmap

`SkyVisibilityClipmap(device, store)` is the facade that `SceneRenderer` uses. It owns an `OccupancyClipmap` and a `GpuOccupancyClipmap` on the device, and builds occupancies through the given `ChunkOccupancyStore`, which `RhiGameRenderer` creates with an `ILogger<ChunkOccupancyStore>`. `SceneRenderer` calls `AddUpload(graph, cameraPosition, meshedChunks, loadedChunks)` every frame, which runs these steps in order.

1. Enqueue the meshed chunks, which are `GpuChunkMeshStore.MeshedChunks`, into the `ChunkOccupancyStore`.
2. Apply each occupancy from `TakeCompleted` through `OccupancyClipmap.SetChunk`.
3. Call `Retain` with the loaded chunks, after the completed occupancies, so a chunk unloaded while its build ran is dropped.
4. Call `Recenter` with the camera position.
5. Stage the dirty levels through `GpuOccupancyClipmap.Stage`.
6. Add the upload pass through `OccupancyUploadGraphPass.Add` when `Stage` returned an upload.

It returns a `SkyVisibilityFrame(Lighting, Upload)` holding the `OccupancyLighting` from `CreateLighting` and the clipmap buffer's graph reference, or null in a frame without an upload. `Dispose` releases the GPU clipmap.

Frame and pass constants describes the clipmap's frame constants.

### Common/SkyVisibility.hlsli

| Function | Returns |
|---|---|
| `CreateOccupancyClipmap` | The `OccupancyClipmap` struct, holding the buffer index, the level count, and each level's origin and top from the frame constants. |
| `TraceOccupancy(clipmap, origin, direction)` | The entry distance of the first occupied cell along the ray, or -1 when the ray escapes. |
| `EvaluateSkyVisibility(clipmap, worldPosition, normal, pixel, frameIndex)` | The fraction of 4 cosine-weighted rays about the normal that escape, or 1 when `LevelCount` is 0. |

`TraceOccupancy` walks the levels from fine to coarse.

- It starts in the finest level that contains the origin. An origin outside every level escapes.
- It runs a DDA of at most 192 steps per level and continues in the next level when the ray leaves a level. A ray that uses up a level's steps without leaving it escapes.
- Leaving the last level through its bottom face is a hit on the world floor. Leaving it through any other face is an escape.
- An upward ray escapes as soon as it is at or above the last level's top.

`EvaluateSkyVisibility` starts each ray 0.05 blocks off the surface along the normal when that point lies in level 0. Outside level 0, the origin moves to the cell size of its level plus 0.05 blocks off the surface, and moves again with the coarser cell size while the moved origin lands in a coarser level. Its directions come from a Hammersley set, Cranley-Patterson rotated by interleaved gradient noise of the pixel and the frame index, so TAA averages different rays in each frame.

### Shading

`terrain_ps` multiplies its whole ambient term, which is the IBL times `IblExposureScale` or the fallback ambient, by `EvaluateSkyVisibility` with the geometric normal. The multiply comes before the GTAO multiply. `water_ps` multiplies its sky reflection, which is the prefiltered cube reflection or the analytic sky, by `EvaluateSkyVisibility` with the normal (0, 1, 0).

Direct sun, point lights, emission, SSR hits, static meshes, and the volumetrics do not use sky visibility.

`GraphicsSettings.UseSkyVisibility`, true by default, reaches `EffectSettings.UseSkyVisibility` and the Graphics Settings HUD's "Sky visibility" checkbox.

### Sky visibility tests

The pure tests live in `tests/SharpCraft.Engine.Rendering.Tests/SkyVisibility`, and the GPU tests live in `RhiGpu` and run on both backends.

| Test class | Kind | Proves |
|---|---|---|
| `ChunkOccupancyTests` | pure | Each mip marks a cell occupied exactly when an occluding block lies in its footprint, so air and transparent blocks leave it clear, at the documented bit index. |
| `OccupancyClipmapLayoutTests` | pure | Each level's origin snaps to 8-cell steps around the camera, the Y origin clamps to the world, and cells map to the documented bit index. |
| `OccupancyClipmapTests` | pure | `SetChunk`, `Retain`, and `Recenter` set and clear the right cells of every level, `Tops` follows the highest occupied cell, and `TakeDirtyLevels` returns exactly the levels that changed. |
| `ChunkOccupancyStoreTests` | pure | `TakeCompleted` returns the newest finished build once per chunk, a re-enqueued edited chunk ends on the build that holds the edit, and a failed build finishes with no result. |
| `SkyVisibilityTraceTests` | GPU | `TraceOccupancy` returns the entry distance of the first occupied cell across levels, hits the world floor, and escapes otherwise, and `EvaluateSkyVisibility` returns 1 in the open, including on a floor with an odd top in level 1 or 2, and 0 inside a sealed box. |
| `GpuOccupancyClipmapTests` | GPU | The staged levels, copied by the upload pass, read back from the buffer as the clipmap's words, an unchanged clipmap stages nothing, and `TraceOccupancy` over the uploaded buffer with the levels from `CreateLighting` returns the entry distance of a placed block. |
| `SceneSkyVisibilityTests` | GPU | Through the whole scene with repeatable frames, the cave preset's sealed chamber loses its sky ambient with `UseSkyVisibility` on, open ground keeps it, and removing the cave's roof returns sky ambient to the chamber once `RenderUntilMeshed` returns. |

`SceneSkyVisibilityTests` reads the scene in cd/m², the captured scene color over the frame's `PreExposure`, and measures the chamber over the bottom half of the frame, whose view rays from the cave camera all point down and so land on the floor and lower walls with or without the roof.

| Case | Proves | Bound | Measured |
|---|---|---|---|
| Cave | In the cave preset with no point lights and `UseIbl` on, under the noon sun, which the shell shadows, the chamber's mean luminance with `UseSkyVisibility` on is below 0.1 times the mean with it off. Every ray from inside the sealed shell hits stone. | 0.1 | 0.0024 |
| Open ground | In the default scene at the 45 degree sun, the mean luminance within 3 pixels of a Faker ground point in x 7 to 9 and z -6 to -4, at least 8 blocks from every pillar, differs by less than 1% between `UseSkyVisibility` on and off. The nearest pillar covers about 0.2% of the point's cosine-weighted sky, so few of a pixel's four rays hit one. | 1% | 0% to 0.40% |
| Roof edit | In the cave preset with no point lights and the sun at a Faker elevation of -6 to -1 degrees, after the roof at Y 6 is set to air and its chunks are marked dirty, the chamber's mean luminance with `UseSkyVisibility` on is above 0.2 times the roofless chamber's with it off. | 0.2 | 0.355 |

The roof edit puts the sun below the horizon, because direct sunlight through the open top would light both frames alike and hide the ambient term that sky visibility scales. The roofless chamber is an 11 by 7 block pit with 5-block walls, whose floor sees only the sky through its opening, so its cosine-weighted sky visibility is about 0.47 at the floor's center and lower toward the walls. The bound therefore sits at 0.2, 1.78 times below the measured 0.355. The 0.0024 of a sealed chamber comes from the Cave case, which runs under the noon sun and compares against the roofed chamber, so it is not a measured ratio for this case. `RenderUntilMeshed` waits until the scene's `ChunkOccupancyStore` has no pending build and a frame stages no level, so a frame it returns traces a clipmap that holds every edit.

## Volumetrics

`VolumetricGraphPass` in `SharpCraft.Engine.Rendering.Frame` adds height fog with shadowed sun shafts to the scene color. A half-resolution ray march through a height-fog slab samples the sun's cascaded shadow map at each step and writes in-scatter in rgb and transmittance in alpha. A full-screen composite then upsamples it with a depth-aware 2x2 filter and blends it into the HDR scene as scene times transmittance plus in-scatter.

| Decision | Reason |
|---|---|
| The scatter texture is a transient `Rgba16Float` of `max(1, width / 2)` by `max(1, height / 2)` of the camera's screen size, created by the march pass every frame. | Half resolution quarters the march's cost, and the graph's transient pool returns the same texture in consecutive frames, so no persistent texture is needed. |
| The composite blends with `BlendMode.Transmittance` and `LoadOp.Load` on the scene color. | It gives scene times transmittance plus in-scatter. The same factors apply to alpha, so the scene color's alpha is multiplied by the transmittance and the in-scatter alpha is added, which no later pass reads. |
| `MaxDistance` is `ShadowMapSettings.ShadowDistance`. | The march length matches the range the cascades cover. |
| `FrameJitter` is `(FrameIndex % 8) / 8`, with the frame index supplied by the caller in `VolumetricDraw`. | A caller-supplied index keeps the static pass free of state. |
| `Steps` is `max(1, Samples)`, clamped in `VolumetricGraphPass`. | The unsigned constant cannot carry a value below 1, so the clamp happens before the constant is written. |
| `Near` is `Camera.Projection.M43`. | The reversed-Z infinite projection stores the near distance there, and depth is `near / viewDepth`, so the composite linearizes depth as `near / depth`. |
| The composite does not bind the frame constants. | It reads only its pass constants, the scatter texture, and the depth. |

| Type | Contents |
|---|---|
| `VolumetricDraw(Targets, ShadowMap, Density, Extinction, Intensity, Samples, FrameIndex)` | The scene targets, the graph reference of the cascade texture array or null without sun shadows, the fog density at the fog floor, the extra haze extinction, the in-scatter scale and extinction fade, the march step count, and the frame number that animates the dither. The scene depth needs `ShaderResource` usage. |

`VolumetricGraphPass.Add(scene, draw)` adds two passes.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Volumetric march | Creates "Volumetric scatter" with `RenderTarget` and `ShaderResource` usage, `ReadTexture` on the scene depth and on `ShadowMap` when it is set, and `WriteColor` on the scatter texture with `DontCare`. | `fullscreen_vs`, `volumetric_march_ps`, `Rgba16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with the frame constants at `b1` and `VolumetricMarchConstants`. `Density`, `Extinction`, and `Intensity` come from the draw, `MieG` from `Atmosphere.MieG`, and `FogColor` from `Fog.FogColor`. |
| Volumetric composite | `ReadTexture` on the scatter texture and the scene depth, and `WriteColor` on the scene color with `Load`. | `fullscreen_vs`, `volumetric_composite_ps`, `Rgba16Float`, `CullMode.None`, `Transmittance`, no depth | One full-screen triangle with `VolumetricCompositeConstants`. |

### Passes/VolumetricMarch.hlsl and Passes/VolumetricComposite.hlsl

`VolumetricMarch.hlsl`'s `PSMain` marches the fog with the phase function `PhaseHenyeyGreenstein` and the shadow lookup `SunVisibility`.

- The view ray runs from `CameraPosition` through the point `InverseViewProjection` gives at the pixel's NDC and depth 0.5.
- The march ends at the opaque surface reconstructed from the scene depth through `InverseViewProjection`, capped at `MaxDistance`, or at `MaxDistance` for a sky texel with depth 0.
- The start is dithered by `frac(dot(SV_Position.xy, (0.7548776662, 0.5698402909)) + FrameJitter)` of a step.
- The height-fog profile has a base of 63, a falloff of 0.04 per meter above the base, a fade to 0 over the 8 meters below the base, and an ambient scatter of 0.12 of `FogColor`. The extinction coefficient is `density * (1 + Extinction / max(Density, 1e-5))`.
- The sun radiance is `SunColor * SunIlluminance` toward `-SunDirection`, weighted by the Henyey-Greenstein phase with `MieG`.
- The output is the in-scatter times `Intensity` in rgb and `1 - saturate(Intensity) * (1 - transmittance)` in alpha, so `Intensity` fades the whole effect.

`SunVisibility` follows the RHI shadow conventions. It returns 1 when `CascadeCount` is 0. Otherwise `SelectShadowCascade` picks the cascade by view depth, the world position goes through that cascade's shadow matrix, and a light-space uv outside [0, 1] or a depth below 0 is outside the cascade and returns 1. Inside, the visibility is one `SampleCmpLevelZero` tap of the map at `ShadowMapIndex` through `SamplerShadowCompare` at the reference depth plus 0.0008, which moves it toward the light, so a tap is lit where the reference is strictly greater than the stored depth. `VolumetricMarch.hlsl` picks the matrix with its own copy of `CascadeShadowMatrix(layer)`, the helper of the same name in `Passes/Terrain.hlsl`.

`VolumetricComposite.hlsl`'s `PSMain` is a bilateral upsample. It linearizes the depth at `SV_Position` as `Near / depth`, or 1e8 for the sky. It then blends the 2x2 scatter texels around the pixel by their bilinear weights times `exp(-|d - d_s| / (0.1 d + 1))`, plus 1e-5, where `d_s` is the linearized depth at each scatter texel's center.

| Behavior | Reason |
|---|---|
| The cascade is chosen by view depth through `SelectShadowCascade`. | `ShadowCascades.Compute` fits each cascade to a slice bounded by view depths, as Shadows describes. |
| The light-space position uses reversed depth, the uv comes from `NdcToScreenUv`, and the reference is the depth plus 0.0008. A depth below 0 is outside the cascade. | The cascades map the light's near plane to 1 and the far end to 0, and the shadow compare passes where the reference is greater. |
| A frame with `CascadeCount` 0 has a visibility of 1 everywhere. | A frame without sun shadows has no map to sample, and its sun illuminance is 0 or below, so the sun term adds nothing. |
| The march and the composite `Load` the full-resolution depth at `min(uv * fullSize, fullSize - 1)`. | A load reads the nearest texel with no sampler, clamped to the texture. |
| The composite `Load`s the 2x2 scatter texels with their indices clamped to the texture. | Each texel's bilinear weight is multiplied by its depth weight, so the texels must be read unfiltered. |
| The ray uses the full-screen triangle's interpolated NDC. | It is the pixel center's NDC with Y up, which `InverseViewProjection` expects on both backends. |

### Volumetric tests

`VolumetricTests` in `RhiGpu` run on both backends. Each graph imports a 64 by 64 `Rgba16Float` scene color, and a "Scene" pass of the test clears it to a Faker color and creates and clears a `D32Float` depth with `ShaderResource` usage to 0, so every ray marches `MaxDistance`. The frame constants come from `FrameConstantsUpload` with a Faker sun at 10 to 30 degrees elevation, 0.2 to 0.5 lux, and a near-white color, and the fog color is a Faker color from 0.02 to 0.1. The camera sits at a Faker height between 60 and 66 with a 70 degree reversed-Z infinite projection and looks toward the horizon at the sun's azimuth. The fog takes a Faker density from 0.04 to 0.08, extinction from 0.005 to 0.02, intensity from 0.5 to 0.9, 64 to 128 steps, and a Faker frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Density 0 | Every scene color texel keeps its clear color in rgb. | 1e-3 |
| Faker density over two Faker clear colors `s1` in [0, 0.4] and `s2` in [0.6, 1] | Each texel changes by `T * (s1 - s2)`, with `T` the least-squares fit over the three channels and in (0, 1), which proves the scene times transmittance plus in-scatter blend. | 3e-3 for the channels and the bounds of `T` |
| Black scene | The mean in-scatter with a fully blocking shadow map is less than half the mean without shadows. The map is a `ShadowMap` whose four layers four passes of the test clear to depth 1, with the cascades of `ShadowCascades.ComputeReversedDepth` written into the frame constants through `ShadowLighting`. Without shadows the frame constants carry `CascadeCount` 0. | 0.5 times |

The density and step ranges keep fog on every ray. A ray that leaves the camera downward exits the slab within about 10 meters, and with fewer steps its dithered first step can already lie below the fog floor, which leaves a transmittance of exactly 1. At 64 steps or more a step is at most 4.7 meters, so at least one sample lies inside the slab.

## Temporal antialiasing

`TaaGraphPass` in `SharpCraft.Engine.Rendering.Frame` resolves a jittered scene color against a reprojected history into the next history texture. The scene it resolves renders with a projection jittered by `TemporalJitter`, and the resolve reprojects the history through the depth and the camera's unjittered current and previous view-projections, clamps it to the current 3 by 3 neighborhood in YCoCg, and blends it with the current frame. The voxel world is static, so the reprojection needs only the depth and no velocity target.

The top Decisions table holds the antialiasing choice and the history's lifetime.

| Decision | Reason |
|---|---|
| `TemporalJitter.Apply` subtracts the offset from `M31` and `M32`. | Under the reversed-Z infinite projection clip w is the negated view-space z, so subtracting moves clip x and y by the offset times w and every NDC position by exactly the offset `CalculateOffset` returns. |
| The resolve reprojects with the camera's unjittered view-projection, `RenderContext.Camera.ViewProjection`, and the history records it. | The jitter moves where the scene is sampled, not where the history lies. With the jittered matrices on both sides a static camera would sample the history at the difference of two jitter offsets, which resamples it bilinearly at a sub-pixel shift that changes every frame and blurs the converged image. The unjittered matrices map a static texel onto itself. |
| The resolve's constants live in a constant buffer at `b1`. | `TaaConstants` is 160 bytes, and pass constants hold at most 64. |
| `TemporalHistory.WriteConstants` allocates the resolve's constants. | The execute lambda has no device, and the history already holds the device that owns it, as `ShadowMap.WriteViewConstants` does. |
| `Add` captures `PreviousViewProjection` and the history's validity into the constants and then advances the history while it declares the pass. The execute lambda only resolves the three views. | The declare lambda runs inside `AddPass` and the execute lambda runs later inside the executor, so the history must already point at the next frame's textures when `Add` returns, while the resolve still reads the state it had before. A caller executes every graph in the frame that builds it, so the advance always matches a recorded resolve. |
| The resolve writes its target with `LoadOp.DontCare`, and the target is imported from `Undefined`. | The resolve writes every texel, and the target's previous contents are a history two frames old that nothing reads. |
| The read history is imported in the resolved read state, or from `Undefined` while the history is invalid. | A valid history ends the previous frame in the resolved read state. An invalid history holds nothing, and the resolve does not read it, so its first barrier discards. |
| Both imports end in `TextureAccess(PixelShading \| ComputeShading, ShaderResource, ShaderResource)`. | The exposure histogram reads a scene color from a compute shader and the other post-process passes read it from pixel shaders, and the texture the next frame reads must already be in the state its import names. |
| `Add` prepares the history at the camera's screen size every frame. A new size releases both textures through the release queue, creates new ones, and invalidates the history. | A history at another size cannot be reprojected texel for texel, and the release queue keeps the old textures alive for the frames still reading them. |
| The blend weight of the current frame is 0.1. | The history then averages about the last 10 frames. |
| The resolve multiplies the history by the current pre-exposure divided by the one the history recorded, before the neighborhood clamp. | The history holds colors pre-exposed by the frame that wrote it, and the pre-exposure follows the adapted exposure, so it changes every frame while the eye adapts. Unscaled, the history would pull the blend toward the old pre-exposure's brightness, and the clamp would compare colors from two different scales. |

### Jitter

`TemporalJitter` in `SharpCraft.Engine.Rendering.Temporal` is pure.

| Member | Behavior |
|---|---|
| `CalculateOffset(frameIndex, width, height)` | Returns the NDC offset `((Halton(s, 2) - 0.5) * 2 / width, (Halton(s, 3) - 0.5) * 2 / height)` with `s = frameIndex % 8 + 1`. Frame 0 gives (0, -1 / (3 * height)), the sequence repeats every 8 frames, and every offset lies within half a pixel of the pixel center. |
| `Apply(projection, offset)` | Returns the projection with `offset.X` subtracted from `M31` and `offset.Y` from `M32`, which shifts clip x and y by the offset times w. |

### Render resolution

`GraphicsSettings.RenderScale` is the fraction of the output resolution the scene renders at before the output pass upscales it. It defaults to 1, and the Graphics Settings HUD edits it with a "Render scale" slider from 0.5 to 1 in the Pipeline Features panel. `RenderContextBuilder` copies it into `EffectSettings.RenderScale`, which also defaults to 1.

`RenderResolution` in `SharpCraft.Engine.Rendering.Temporal` is pure.

| Member | Behavior |
|---|---|
| `MinScale` | 0.5, the smallest render scale. |
| `Calculate(outputWidth, outputHeight, renderScale)` | Clamps the scale to [`MinScale`, 1], treats NaN as 1, and returns each axis as `max(1, (int)MathF.Round(axis * scale))` in an `Extent2D`. |
| `Apply(context)` | Returns the context with the camera's screen size replaced by the size `Calculate` gives for `Effects.RenderScale`. |

`SceneRenderer.AddPasses` applies the scale before it declares any pass, so every target sized from the camera is at the scene size, including the TAA history and the bloom and local exposure pyramids. `OutputDraw.TargetSize` keeps the output size. When the two differ, `output_ps` samples the scene through `SamplerLinearClamp`, and otherwise through `SamplerPointClamp`.

`RenderResolutionTests` cover `Calculate`. `SceneRenderScaleTests` in `RhiGpu` run on both backends. At a scale of 0.5 the 160 by 96 scene renders at 80 by 48, shows the same view as at full scale, keeps that view when the scale changes under TAA, and interpolates between scene texels.

| Decision | Reason |
|---|---|
| `RenderScale` defaults to 1. | The scene renders at native resolution unless the player lowers the scale for speed. |
| The upscale is a bilinear filter in the output pass. | The resolve accumulates at the scene size, so `TextureGradientScale` stays 1 until P8's temporal upscaling reconstructs at the output size. |
| A native-size output samples the scene with a point sampler. | A linear sample at a texel center still multiplies the neighbors by 0, and an infinite neighbor then turns the texel into NaN. |

### TemporalHistory

`TemporalHistory(IGpuDevice device)` in `SharpCraft.Engine.Rendering.Temporal` owns the two history textures for the renderer's lifetime.

| Member | Behavior |
|---|---|
| `Prepare(size)` | Creates two `Rgba16Float` textures with `RenderTarget` and `ShaderResource` usage at the size, named "TAA history 0" and "TAA history 1", on the first call. A later call at another size releases both through `IGpuDevice.Release`, creates new ones, makes texture 0 the next write target, and invalidates the history. A call at the same size does nothing. |
| `Desc` | The description both textures were created from. |
| `ReadTexture`, `WriteTexture` | The texture the next resolve reads and the one it writes. |
| `PreviousViewProjection` | The camera's unjittered view-projection in the frame that wrote `ReadTexture`. |
| `State` | `TemporalHistoryState.Resolved` when `ReadTexture` holds a resolved frame. It is `Empty` until the first `Advance`, after every size change, and after `Invalidate`. |
| `Advance(viewProjection, preExposure)` | Swaps the read and write textures, records the view-projection and the pre-exposure the written frame was shaded with, and sets the state to `Resolved`. |
| `CalculateHistoryScale(preExposure)` | Returns the pre-exposure divided by the recorded one while the state is `Resolved`, and 1 otherwise. |
| `Invalidate()` | Sets the state to `Empty` and keeps the textures. `SceneRenderer` calls it on every frame with TAA off. |
| `WriteConstants(constants)` | Writes `TaaConstants` into a 256-byte-aligned upload allocation of the current frame. |
| `Dispose()` | Releases both textures through the device's release queue. |

`Desc`, `ReadTexture`, and `WriteTexture` throw `InvalidOperationException` before the first `Prepare`.

### TAA graph pass

`TaaDraw(SceneColor, SceneDepth, History)` holds the jittered scene color, the depth, which needs `ShaderResource` usage, and the `TemporalHistory`. `TaaGraphPass.Add(scene, draw)` returns the `TextureRef` of the texture the resolve writes.

1. It calls `History.Prepare` with the camera's screen size and inverts the camera's unjittered `ViewProjection`, throwing `ArgumentException` when the matrix has no inverse.
2. It imports `ReadTexture` as "TAA history", from the resolved read state when the state is `Resolved` and from `Undefined` otherwise, and `WriteTexture` as "TAA resolved" from `Undefined`. Both end in the resolved read state.
3. It adds the pass and then calls `History.Advance` with the camera's unjittered `ViewProjection` and the frame's `Lighting.PreExposure`.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| TAA resolve | `ReadTexture` on the scene color, the depth, and the read history, and `WriteColor` on the write target with `DontCare`. | `fullscreen_vs`, `taa_resolve_ps`, `Rgba16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `TaaConstants` bound at `b1` through `SetConstantBuffer`. |

The constants carry the inverse of the camera's `ViewProjection`, the previous view-projection and state from before the advance, the resolved views of the scene color, the history, and the depth, the texel size from the camera's screen size, a `BlendFactor` of 0.1, and a `HistoryScale` from `History.CalculateHistoryScale` of the frame's `Lighting.PreExposure`, computed before the advance.

### Passes/TaaResolve.hlsl

`PSMain` takes `FullscreenVaryings` and `TaaConstants` at `b1` and returns the resolved color with alpha 1.

- It reads the current color at `Uv` and returns it when `HistoryValid` is 0.
- It raises the depth to at least 1e-4, so a sky texel reconstructs at a large finite distance and reprojects by the camera's rotation alone. It reconstructs the world position from `Ndc` and that depth through `InverseViewProjection` and projects it through `PreviousViewProjection` to a top-left uv with `NdcToScreenUv`.
- A reprojected uv outside [0, 1] returns the current color.
- Otherwise it samples the history at the reprojected uv, multiplies it by `HistoryScale`, clamps it in YCoCg to the minimum and maximum of the 3 by 3 neighborhood of current texels, converts it back to RGB, and returns `lerp(history, current, BlendFactor)`.

| Behavior | Reason |
|---|---|
| The current color and its neighborhood are read through `SamplerPointClamp` at the pixel center and at whole-texel offsets. | The reads land on texel centers, so point sampling returns the exact texels, and clamping repeats the edge texels at the border. |
| The depth is read through `SamplerPointClamp` and the history through `SamplerLinearClamp`. | The reprojected uv falls between history texels, so the history is filtered, while depth is never interpolated across edges. |
| Every read uses `SampleLevel`. | The early returns put the reads in non-uniform control flow. |
| The NDC comes from `FullscreenVaryings.Ndc` and the reprojected uv from `NdcToScreenUv`. | The helpers use the top-left convention of both backends. |
| `HistoryValid` is a `uint` compared with 0. | Constant buffers carry no `bool` that both targets lay out the same way. |

### TAA tests

`TemporalJitterTests`, `TemporalHistoryTests`, and `RenderResolutionTests` in `tests/SharpCraft.Engine.Rendering.Tests/Temporal` need no GPU. The render resolution tests check that a scale of 1 and a Faker scale above 1 or NaN return the Faker output size, that a Faker scale in [0.5, 1] returns the rounded products, that a Faker scale below 0.5 returns the half-scale result, and that a 1 by 1 output at 0.5 returns 1 by 1. The jitter tests check frame 0's offset of (0, -1 / (3 * height)), that frame `i + 8` repeats frame `i`, that one cycle gives eight distinct offsets within half a pixel of the center, and that a Faker view-space point in the frustum lands exactly the offset away in NDC under the jittered reversed-Z projection, within 1e-6. The history tests run on a substituted `IGpuDevice`. They check that the first `Prepare` creates two distinct textures with an `Empty` history, that `Advance` swaps them, records the view-projection, and sets `Resolved`, that `Invalidate` empties the history and keeps the textures, that `Prepare` at the same size keeps the textures and the history, that `Prepare` at a new size releases both textures, creates new ones, and empties the history, and that `CalculateHistoryScale` after an `Advance` at a Faker pre-exposure returns the ratio of a second Faker pre-exposure to it within 1e-6 relative, and returns 1 on an empty history and after `Invalidate`.

`TemporalAaTests` in `RhiGpu` run on both backends through `TaaResolveRig`, which renders each frame between `BeginFrame` and `EndFrame` with its own graph and executor run. Each frame clears a depth with `ShaderResource` usage to 0, renders from a static camera with an identity view and a 90 degree reversed-Z infinite projection, sets `Lighting.PreExposure` to the rig's `PreExposure`, writes frame constants whose view-projection carries the rig's `Jitter` as `SceneRenderer` applies it, adds the resolve, and copies the resolved texture through `GraphProbe.hlsl`'s `PSSample` into an `Rgba32Float` target for readback.

| Case | Proves | Tolerance |
|---|---|---|
| Convergence | After 64 frames of a uniform 16 by 16 current frame at luminance 1, 1000, and 32000, the center texel holds that luminance. | 5% |
| No valid history | The first frame's resolve of a Faker-sized current frame of Faker half-precision colors equals that frame. | 1e-3 |
| New size | After 1 to 4 frames at one Faker size, the first frame at a taller size equals its current frame. | 1e-3 |
| Jitter alignment | After 8 frames of one Faker-sized current frame of Faker half-precision colors, each jittered by `TemporalJitter.CalculateOffset` of its frame index, the resolve equals that frame. | 1e-3 |
| Pre-exposure change | After 8 frames of one Faker-sized current frame at a Faker power-of-two pre-exposure P1, one frame of that image times a Faker ratio in [1.0625, 1.5] or [0.6875, 0.9375] at pre-exposure P1 times the ratio resolves to the scaled image. Channels are multiples of 1/8 in [0.5, 4] and the ratio a multiple of 1/32, so the scaled image is exact in half precision and the check measures the rescale, not rounding. | 1e-3 relative |

## Auto-exposure

`HistogramExposure` in `SharpCraft.Engine.Rendering.Exposure` is histogram-based eye adaptation. Each frame one compute pass bins the center-weighted log luminance of the pre-exposed HDR scene into 256 bins. A second pass averages the log luminance of the weight between the 10th and 90th percentiles, picks the absolute exposure that displays that average at middle gray within the EV100 clamp, adapts exponentially toward it from the stored exposure, and clears the histogram for the next frame. A copy pass then copies the stored exposure into a readback buffer. The output pass reads the exposure through `LoadExposure` and multiplies the pre-exposed scene by it and by the inverse pre-exposure.

The top Decisions table holds where the adapted exposure lives.

| Decision | Reason |
|---|---|
| The histogram window is log2 luminance -8 to 4 of the pre-exposed scene, held once in `HistogramExposure.MinLogLuminance` and `MaxLogLuminance`. | `AutoExposureWindowTests` check that window against the daylight model, and the shaders take it from the same constants. |
| The metering averages only the histogram weight whose cumulative position lies between `HistogramExposure.MeteringLowPercentile`, 0.1, and `MeteringHighPercentile`, 0.9, of the total. | A small bright or dark feature, such as the sunlit sky edge or a black cave mouth, does not pull the exposure of the rest of the frame. |
| The exposure buffer stores the adapted absolute exposure, `PhysicalCamera.ExposureFromEv100` of the clamped EV100, with no pre-exposure factor. | Adaptation interpolates between the previous and the target exposure in log2, so storing absolute values keeps the step independent of the pre-exposure each frame was shaded with. |
| Both shaders take their inputs as pass constants, 24 and 40 bytes. | Both fit in the 64-byte push-constant block, so neither pass needs an upload allocation or the `b1` slot. |
| The exposure buffer is 4 bytes, one float. | Raw views count 4-byte elements on both backends, so one float needs no padding. |
| The first `AddPasses` call adds an "Exposure reset" pass that copies 256 zeros and the seed exposure 0 from one upload allocation into the two buffers. Later calls add no reset. | A new device-local buffer holds undefined contents on both backends. The average pass clears the histogram after reading it, so it stays zeroed from then on. The average pass treats a stored exposure of 0 or less as its target, so the first frame adopts its target exposure. |
| Each `AddPasses` call copies the stored exposure into one of two 4-byte `Readback` buffers, alternating, and `ReadCompletedExposure` reads the one written two calls earlier. | The device keeps two frames in flight, so `BeginFrame` has waited for the fence of the frame two back, and its copy is complete without a stall. The CPU uses the value only to choose a later frame's pre-exposure. |
| The histogram import starts and ends in `BufferAccess(ComputeShading, UnorderedAccess)`, and the exposure import in `BufferAccess(PixelShading, ShaderResource)`. | Only the two compute passes touch the histogram, and a pixel pass reads the exposure. The graph then emits one barrier into each write and one back out of the exposure buffer, as `LightClusters` does for its lists. |
| The histogram pass reads the scene color through the graph's whole-texture view, resolved with `ResolveBindless` in the execute lambda. | The scene color is a graph transient, so its view exists only once the executor has filled the frame's resource table. |

### Exposure types

| Type | Contents |
|---|---|
| `ExposureAdaptation.CalculateTimeCoefficient(deltaSeconds, adaptationRate)` | `1 - exp(-clamp(deltaSeconds, 0, 0.25) * adaptationRate)`, the fraction of the way the exposure moves toward its target in one frame. The 0.25-second clamp keeps a hitch from snapping the exposure. |
| `ExposureFrame(SceneColor, Width, Height, MinEv100, MaxEv100, InversePreExposure, TimeCoefficient)` | One frame's inputs. `SceneColor` is the graph reference of the pre-exposed scene color. |
| `ExposureViews(Buffer, View)` | The exposure buffer's graph reference and its raw SRV. A reading pass declares `ReadBuffer(Buffer, PixelShading)` and passes `View` to `LoadExposure`. |

`HistogramExposure(IGpuDevice, PipelineLibrary)` creates two persistent `DeviceLocal` buffers with `ShaderResource`, `UnorderedAccess`, `CopyDest`, and `CopySource` usage, each with a raw SRV and a raw UAV. They are "Exposure histogram", 256 `uint` bins, and "Exposure", one `float`. It also creates two 4-byte `Readback` buffers with `CopyDest` usage, "Exposure readback 0" and "Exposure readback 1". `Dispose` releases the four buffers and all four views through the device.

`AddPasses(graph, frame)` runs between `BeginFrame` and `EndFrame`, at most once per frame.

1. It imports the histogram and exposure buffers with the states in the decisions above.
2. On its first call it adds "Exposure reset", which declares `CopyDest` on both buffers and copies from an upload allocation of 1,028 bytes aligned to 16.
3. It adds "Exposure histogram", which declares `ReadTexture` on the scene color at `ComputeShading` and `WriteBuffer` on the histogram, sets the `exposure_histogram_cs` pipeline, pushes `ExposureHistogramConstants`, and dispatches `ceil(Width / 16)` by `ceil(Height / 16)` groups.
4. It adds "Exposure average", which declares `WriteBuffer` on both buffers, sets the `exposure_average_cs` pipeline, pushes `ExposureAverageConstants` with the window, the frame's EV100 range, inverse pre-exposure, time coefficient, and metering percentiles, and dispatches one group.
5. It adds "Exposure readback", which declares `CopySource` on the exposure buffer, marks side effects, and copies the exposure into readback buffer `callCount % 2`, where `callCount` counts the earlier calls.

It returns the `ExposureViews` of the exposure buffer. Every pass writes an imported buffer or has side effects, so none is culled.

`ReadCompletedExposure()` returns null until `AddPasses` has been called twice. After that it returns the float in readback buffer `callCount % 2`, which holds the exposure written two calls earlier. Call it after `BeginFrame` and before this frame's `AddPasses`.

### Exposure shaders

`Passes/ExposureHistogram.hlsl` runs `[numthreads(16, 16, 1)]`, one thread per texel. Each group clears 256 `groupshared` bins, and each thread inside the scene loads its texel from the `Texture2D<float4>` at `SceneIndex` and takes the Rec. 709 luminance. A luminance below 0.005 goes to bin 0, which is reserved for near-black texels. Any other luminance maps to `uint(saturate((log2(luminance) - MinLogLuminance) * InverseLogLuminanceRange) * 254 + 1)`, which is bins 1 to 255.

The texel's weight is `lerp(1, 0.35, smoothstep(0.15, 0.75, distance))`, where `distance` is the length from the screen center to the texel center in uv. The thread adds `uint(weight * 16 + 0.5)` to its bin with `InterlockedAdd`, a fixed-point weight whose factor 16 cancels in the average. After a group barrier each thread adds one bin to the histogram's `RWByteAddressBuffer` with `InterlockedAdd`.

`Passes/ExposureAverage.hlsl` runs `[numthreads(256, 1, 1)]`, one thread per bin. Each thread loads its bin as a float weight, 0 for bin 0, and stores 0 into the bin. A Hillis-Steele scan in `groupshared` memory turns the weights into the inclusive prefix sum, and the last bin's prefix is the total. Each bin keeps `max(0, min(prefix, HighPercentile * total) - max(prefix - weight, LowPercentile * total))`, the part of its weight whose cumulative position lies between the two percentiles. Each thread writes the kept weight and the kept weight times the bin index into two `groupshared` arrays, which a tree reduction sums. Thread 0 then computes these values.

- The log average `sum(kept * index) / max(sum(kept), 1) - 1`, mapped back to the luminance `exp2(logAverage / 254 * LogLuminanceRange + MinLogLuminance)`. A frame with no weight keeps nothing and averages to -1.
- `EV100 = clamp(log2(max(luminance * InversePreExposure, 1e-9) * 100 / 12.5), MinEv100, MaxEv100)`, the reflected-light meter reading of the absolute luminance.
- The target exposure `(0.65 * 100) / (78 * 2^EV100)`, which is `PhysicalCamera.ExposureFromEv100`.
- The new exposure `exp2(lerp(log2(previous), log2(target), TimeCoefficient))`, where `previous` is the stored exposure, or the target when the stored exposure is at most 0.

It stores the new exposure at byte 0 of the exposure buffer's `RWByteAddressBuffer`. `Common/Exposure.hlsli` holds `LoadExposure(exposureIndex)`, which loads the exposure from the `ByteAddressBuffer` at `exposureIndex` with `asfloat`.

The histogram and exposure buffers are raw `RWByteAddressBuffer` views with explicit byte offsets, because buffers in the heap are `ByteAddressBuffer` or `StructuredBuffer`, as Binding model describes, and a raw view of 256 `uint`s or one `float` needs no structure.

### Auto-exposure tests

`ExposureAdaptationTests` in `tests/SharpCraft.Engine.Rendering.Tests/Exposure` check that a zero delta gives 0, that a Faker delta above 0.25 gives the same coefficient as 0.25, and that a Faker delta inside the clamp gives `1 - exp(-delta * rate)` within 1e-6. `AutoExposureWindowTests` in the same folder check that the darkest and brightest natural surfaces fall inside the histogram window at every sun elevation, with at least four stops of headroom on each side of middle gray.

`AutoExposureConvergenceTests` in `RhiGpu` run on both backends. An `ExposureMeter` owns one `HistogramExposure` across its frames. Each `Adapt(scene, timeCoefficient)` fills a new imported 64 by 64 `Rgba32Float` scene color through `GpuProbe.WriteTexture`, with the `ExposureScene`'s top luminance in its first `TopRows` rows and its bottom luminance below. It calls `ReadCompletedExposure` after `BeginFrame`, runs the exposure passes with `PhysicalCamera.MinEv100` and `MaxEv100`, then an `ExposureLoad.hlsl` pass that stores `LoadExposure` of the buffer's SRV. It copies both the exposure buffer and the loaded value to a `Readback` buffer as `LightClustersTests` does. A case's display value is the pre-exposed luminance times the stored exposure divided by the pre-exposure.

| Case | Proves | Tolerance |
|---|---|---|
| Uniform scenes | A middle-gray surface under 100, 1,000, 10,000, and 100,000 lux, pre-exposed by `PhysicalCamera.ExposureFromAverageLuminance`, displays at 0.1041667 with a time coefficient of 1. | 6% |
| Pre-exposure error | The same at 50,000 lux with the pre-exposure 8 times and 1/8 of the metered one. | 6% |
| Mixed frame | A frame split between the 50,000 lux frame value divided by 8 and times 8 displays that frame value at middle gray. | 6% |
| Bright band | A Faker middle-gray frame whose top 6 rows, 6.9% of the center-weighted weight, are 6 stops brighter displays the rest at middle gray. The log average of all the weight displays it at 0.079. | 6% |
| Dark band | The same with the band 6 stops darker, at a pre-exposure 8 times the metered one so the band stays above the 0.005 near-black cutoff. The log average displays the rest at 0.142. | 6% |
| Ceiling | A scene of 1e4 at a pre-exposure of 1e-5 stores `ExposureFromEv100(MaxEv100)`. | 1e-5 relative |
| Floor | A scene of 0.1 at a pre-exposure of 100 stores `ExposureFromEv100(MinEv100)`. | 1e-5 relative |
| Seed | The first frame of a Faker uniform scene, pre-exposed 1 to 3 Faker stops away from its metered exposure, at a Faker time coefficient from 0.05 to 0.95, stores the exposure a new meter stores for the same scene at a coefficient of 1. | 1e-6 relative |
| Half step | Frame 1 meters a Faker uniform scene A at a coefficient of 1 and a Faker pre-exposure P1, and frame 2 meters a Faker uniform scene B at a coefficient of 0.5 and the pre-exposure 64 * P1. The stored log2 exposure is the mean of the log2 exposures new meters store for A and for B at P1. | 1e-3 in log2 |
| Readback | Over three frames of Faker scenes at a coefficient of 1, `ReadCompletedExposure` returns null before the first and second `AddPasses` and, before the third, exactly the exposure the first frame stored. | exact |
| `LoadExposure` | `LoadExposure` returns exactly the stored exposure. | exact |

B's reference is metered at P1, so the half step fails when the stored exposure depends on the pre-exposure. A factor of 64 is 6 stops, exactly 127 bins, so B quantizes to the same bin offset at both pre-exposures. The 6% tolerance absorbs the histogram's quantization. Each bin spans 12 / 254 stops, so a uniform scene's log average lies within half a bin, about 1.7%, of its true value, and the split frame's two halves each round by up to that much. `ExposureLoad.hlsl` has the pass constants `ExposureLoadConstants(ExposureIndex, OutputIndex)`.

## Local exposure

`LocalExposureGraphPass` in `SharpCraft.Engine.Rendering.Frame` builds the base layer of local tone mapping, a half-resolution log-luminance pyramid of the HDR scene color. Its region level, sampled bicubically, gives each pixel's neighborhood luminance, and its 1 by 1 level gives the frame average, from which `CalculateLocalExposureGain` scales each pixel's exposure toward the frame average. Averaging in the log domain keeps a small bright feature from dominating its region.

The top Decisions table holds the separate-level pyramid and the downsample taps.

| Decision | Reason |
|---|---|
| Level 0 is `(max(1, width / 2), max(1, height / 2))` of the camera's screen size, and each next level halves each axis with a floor at 1, ending with the first 1 by 1 level. | It is the full mip chain of a half-resolution base, so the region level six above the last spans about 64 texels on the longer axis at any resolution. |
| Every level is written with `LoadOp.DontCare`. | Each pass writes every texel of its level. |
| `SampleBaseLayer` reads the region size with `GetDimensions` instead of taking it as a constant. | The region level is a texture of its own, so its mip 0 size is the level size, and a caller needs no extra constant. |

### LocalExposurePyramid

`LocalExposurePyramid` in `SharpCraft.Engine.Rendering.Exposure` is pure.

| Member | Contents |
|---|---|
| `CalculateLevelSizes(width, height)` | The `Extent2D` of every level, from the half-resolution level 0 to the first 1 by 1 level. |
| `FindRegionLevel(levelCount)` | `max(0, levelCount - 1 - 6)`, six levels below the last level. |

### Passes/LogLuminance.hlsl

Both entries run on `fullscreen_vs` and take `LogLuminanceConstants(SourceIndex, SourceTexelSize)` from Shared structs.

- `PSMain` (`log_luminance_ps`) reads the HDR scene color at `SourceIndex` and returns the mean of `log2(max(luminance, 1e-4))` over four taps at `Uv` plus (±0.5, ±0.5) times `SourceTexelSize`, with the Rec. 709 luminance weights (0.2126, 0.7152, 0.0722).
- `PSDownsample` (`log_luminance_downsample_ps`) returns the mean of four taps of the previous level at the same offsets.

Both sample through `SamplerLinearClamp` with `SampleLevel` at mip 0, and the top Decisions table gives the reason for the tap positions.

### Common/LocalExposure.hlsli

The header holds the constants `LocalExposureMinGain` (0.5), `LocalExposureMaxGain` (2.0), and `LocalExposureEdgeStop` (1.0), and two functions that apply local exposure.

| Function | Contents |
|---|---|
| `SampleBaseLayer(regionIndex, uv)` | The 4-tap bicubic B-spline of the region level at `regionIndex`, read as `Texture2D<float>` through `SamplerLinearClamp` with `SampleLevel` at mip 0 and sized with `GetDimensions`. |
| `CalculateLocalExposureGain(regionLog, frameLog, pixelLog, strength)` | `lerp(1, clamp(exp2((frameLog - regionLog) * strength), 0.5, 2.0), exp(-edge * edge))` with `edge = (pixelLog - regionLog) / LocalExposureEdgeStop`, the factor on a pixel's exposure. |

| Behavior | Reason |
|---|---|
| The pyramid levels are separate textures, so `SampleBaseLayer` takes the region level's bindless index, and the frame average is the 1 by 1 level. | The graph cannot attach a color mip other than 0, as the top Decisions table describes. |
| The base level and every downsample read the source through four explicit taps. | The RHI has no mip generation command, and the taps give the box average on even sizes. |
| The gain is the function `CalculateLocalExposureGain` rather than inline code in `output_ps`. | A function of its own lets a probe test the gain. |

### Local exposure graph passes

`LocalExposureGraphPass.Add(ScenePass scene, TextureRef sceneColor)` returns `LocalExposureLevels(Region, Frame)`. `Region` is the level `FindRegionLevel` picks and `Frame` is the last level. Every level is an `R16Float` texture named "Log luminance level i" with `RenderTarget` and `ShaderResource` usage, sized by `CalculateLevelSizes` of the camera's screen size.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Log luminance | Creates level 0, `ReadTexture` on the scene color, and `WriteColor` on level 0 with `DontCare`. | `fullscreen_vs`, `log_luminance_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `LogLuminanceConstants` of the scene color and the reciprocal of the screen size. |
| Log luminance level i, for i from 1 to the last level | Creates level i, `ReadTexture` on level i - 1, and `WriteColor` on level i with `DontCare`. | `fullscreen_vs`, `log_luminance_downsample_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `LogLuminanceConstants` of level i - 1 and the reciprocal of its size. |

The levels are transients, so the passes survive culling only when a later pass reads `Region` or `Frame`.

### Local exposure tests

`LocalExposurePyramidTests` in `tests/SharpCraft.Engine.Rendering.Tests/Exposure` need no GPU. For Faker even sizes, Faker odd sizes, and a Faker height with a width of 1, `CalculateLevelSizes` equals the full mip chain of the floored half-resolution base, where each level halves each axis with a floor at 1. The size (64, 8) gives (32, 4), (16, 2), (8, 1), (4, 1), (2, 1), and (1, 1), so the shorter axis stays at 1. `FindRegionLevel` returns `levelCount - 7` for a Faker count above 7 and 0 for a count from 1 to 7.

`LocalExposureTests` in `RhiGpu` run on both backends. `LogLuminancePyramidCapture` writes a gray `Rgba16Float` scene color through `GpuProbe.WriteTexture`, imports it, adds `LocalExposureGraphPass.Add` over a context whose camera has the scene's size, and copies every level into an `Rgba32Float` target through `GraphProbe.hlsl`'s `PSSample`, because the levels are transients.

| Case | Proves | Tolerance |
|---|---|---|
| A uniform scene of Faker luminance L from 2^-16 to 2^13 at a Faker size from 2 to 96 on each axis | Every texel of every level holds `log2(max(L, 1e-4))`. | 1e-2 |
| A scene whose left half has Faker luminance L1 and right half L2, at a Faker power-of-two size | The frame level holds `(log2(L1) + log2(L2)) / 2`. | 2e-2 |
| The probe `LocalExposureGain.hlsl` with Faker region, frame, and pixel logs and strength | `CalculateLocalExposureGain` matches its formula, including inputs whose unclamped gain lies above 2 and below 0.5. | 1e-4 |
| The probe `BaseLayerSample.hlsl` over a uniform `R16Float` region of Faker size and value at a Faker uv | `SampleBaseLayer` returns the region's value. | 1e-3 |

## Bloom

`BloomGraphPass` in `SharpCraft.Engine.Rendering.Frame` builds the dual-filter HDR bloom pyramid from the scene color. The pyramid downsamples the source through at most 6 levels with a 13-tap filter, applying a Karis average and a soft-knee prefilter capped at the maximum luminance on the first level. It then upsamples back to level 0 with a 3x3 tent so that every level weighs equally in the result.

The top Decisions table holds the upsample lerp and the pyramid textures.

| Decision | Reason |
|---|---|
| Both shaders write 1 to alpha. | The pixel shader must return a `float4`, and no pass reads the bloom's alpha. |
| The upsample reads the downsampled level with `SampleLevel` at the pixel's uv. | The destination and the downsampled level have the same size, so the uv lies at a texel center, and linear filtering returns that texel unchanged. |
| `Add` adds no pass and returns null when `CalculateLevelSizes` returns no level. | A source too small for any level has no bloom, and a graph pass with nothing to read would only waste a render pass. |

### Pyramid math

`BloomPyramid` is a static class of pure functions.

- `CalculateLevelSizes(width, height)` returns the `Extent2D` of each level, largest first. Level i is the source size shifted right by i + 1 on both axes. It returns at most 6 levels and stops before the first level whose width or height is below 4, so a source narrower or shorter than 8 gives none.
- `CalculateUpsampleWeight(levelCount, destinationLevel)` returns accumulated / (accumulated + 1) with accumulated = levelCount - destinationLevel - 1, the number of levels already folded into the smaller level. The first upsample therefore weighs 0.5, and the chain gives each of the levels a weight of 1 / levelCount in level 0.

### Passes/BloomDown.hlsl and Passes/BloomUp.hlsl

Both run on `fullscreen_vs`, read only their pass constants, and sample through `SamplerLinearClamp` with `SampleLevel` at mip 0, because every level texture has one mip. They take `BloomDownConstants` and `BloomUpConstants` from Shared structs.

`BloomDown.hlsl`'s `PSMain` takes 13 samples of the texture at `SourceIndex` around the pixel's uv, at offsets of 0, 1, and 2 texels of `SourceTexelSize`. With `FirstPass` nonzero it averages the five overlapping 2 by 2 boxes, weighting each by 1 / (1 + its Rec. 709 luma), and passes the result through `Prefilter`. `Prefilter` is a soft knee with a knee of half of `Threshold`, at least 1e-4, and caps each channel at `MaxLuminance`. Otherwise it returns the weighted sum 0.125 for the center, 0.03125 for each outer corner, 0.0625 for each outer edge, and 0.125 for each inner corner. It clamps the color at 0 and writes 1 to alpha.

`BloomUp.hlsl`'s `PSMain` samples the texture at `SourceIndex` with the 3x3 tent of weights 4, 2, and 1 over 16 at offsets of one texel of `SourceTexelSize`, samples the texture at `BaseIndex` at the pixel's uv, and returns `lerp(downsampled, tent, Weight)` with alpha 1.

The 13-tap weights, the five Karis boxes, and the tent are symmetric about the horizontal axis, so the result does not depend on the uv origin. The upsample lerps in the shader and writes a new texture, as the top Decisions table's Bloom upsample row describes.

### Bloom graph passes

`BloomDraw(Source, Width, Height, Threshold, MaxLuminance)` holds the scene color the pyramid reads, its size in pixels, and the prefilter's threshold and ceiling, which `PostProcessSettings` holds as `BloomThreshold` and `BloomMaxLuminance`.

`BloomGraphPass.Add(scene, draw)` returns the `TextureRef` of the bloom at level 0, or null when `CalculateLevelSizes(Width, Height)` returns no level. Every pass draws one full-screen triangle with `fullscreen_vs`, `CullMode.None`, `BlendMode.Opaque`, and no depth into an `Rgba16Float` texture with `RenderTarget` and `ShaderResource` usage, created by the pass under the pass's own name and written with `DontCare`.

| Pass | Uses | Pipeline | Constants |
|---|---|---|---|
| Bloom down 0 to n - 1 | `ReadTexture` on the source for level 0 and on "Bloom down i - 1" otherwise, and `WriteColor` on "Bloom down i" at level i's size. | `bloom_down_ps` | `BloomDownConstants` with the source's view, `FirstPass` 1 only for level 0, the draw's threshold and ceiling, and the reciprocal of the source's size. |
| Bloom up n - 2 to 0 | `ReadTexture` on "Bloom down n - 1" for the first upsample and on "Bloom up i + 1" otherwise, `ReadTexture` on "Bloom down i", and `WriteColor` on "Bloom up i" at level i's size. | `bloom_up_ps` | `BloomUpConstants` with the reciprocal of level i + 1's size, both views, and `CalculateUpsampleWeight(n, i)`. |

The result is "Bloom up 0", or "Bloom down 0" when there is one level.

### Bloom tests

`BloomPyramidTests` in `tests/SharpCraft.Engine.Rendering.Tests/Frame` need no GPU. `CalculateLevelSizes` returns six halved levels for a Faker source of at least 256 on both axes, stops before the first level below 4 when either the width or the height runs out first at a Faker level count, and returns no level for a Faker width below 8. `CalculateUpsampleWeight` returns 0.5 for the first upsample, and folding its weights over a Faker level count of 2 to 6 gives every level a contribution of 1 / levelCount within 1e-6.

`BloomPyramidTests` in `RhiGpu` run on both backends. Each graph imports a 64 by 64 `Rgba16Float` source filled through `GpuProbe.WriteTexture` in `CopyDest`, adds `BloomGraphPass` with a threshold of 1, and copies the 32 by 32 result through `copy_ps` into an imported target for readback.

| Case | Proves | Tolerance |
|---|---|---|
| A source at 100, 5000, and `Photometry.HalfPrecisionSceneCeiling` with a ceiling of 4 | No color channel of any texel is above 4. | 1e-3 |
| A source at 2 below a ceiling of 4 | The brightest red channel is above 0. | none |
| A uniform Faker source in [2, 3) above the threshold with a Faker ceiling above 4 | Every texel is within 1e-3 of the center texel per channel, and the center's red is the half-precision source minus the threshold, so the upsample weights sum to one. | 1e-3 per channel, 0.1% for the excess |
| A 4 by 4 source | `Add` returns null and the graph has no pass. | none |

## GPU testing

The harness lives in `tests/SharpCraft.Rendering.TestSupport`.

| Command | Runs |
|---|---|
| `dotnet test SharpCraft.slnx --filter "Category!=Gpu"` | Everything except the GPU tests. |
| `dotnet test tests/SharpCraft.Engine.Rhi.Tests --filter Category=Gpu` | The RHI device GPU tests on both backends. |
| `dotnet test tests/SharpCraft.Engine.Rendering.Tests --filter "FullyQualifiedName~RhiGpu"` | The RHI renderer GPU tests on both backends. |

Setting `SHARPCRAFT_GPU_DEVICE=software` runs the RHI GPU tests on WARP and lavapipe.

The smoke run starts the real game on the hardware device with validation on, renders a fixed number of frames, and closes the window. `--smoke-frames N` sets the count. The process exits with 0 only when all N frames rendered and the device reported no validation errors, and it logs `Smoke run passed` or `Smoke run failed` with the counts. Every other exit path, including a failed load or a missing Steam client, exits with 1. Every integration gate runs it on both backends from the client project's Debug output with `dotnet run --project src/SharpCraft.Client --no-build -- --smoke-frames 300`, adding `--renderer vulkan` for the second run.

- GPU tests carry `[Trait("Category", "Gpu")]`. In `SharpCraft.Engine.Rhi.Tests` they join the `rhi-gpu` collection (`RhiGpuCollection`), and in `SharpCraft.Engine.Rendering.Tests` they live in the `RhiGpu` folder and join the `rendering-gpu` collection (`RenderingGpuCollection`). Each collection sets `DisableParallelization` and shares one `GpuDeviceFixture`. Every GPU test is a theory over `GpuBackend`, so it runs on both backends, except `CrossBackendEquivalenceTests`, which compares the two backends' images. Every GPU test ends by asserting that `Diagnostics.ValidationErrorCount` is 0.
- `GpuDeviceFixture.GetDevice(backend)` creates each backend's device on first use, headless and with validation enabled. A `Lazy` holds each device, so a device that cannot be created fails every test on that backend with its `GpuDeviceUnavailableException` reason. GPU tests never skip.
- `SHARPCRAFT_GPU_DEVICE` selects the adapter. Unset or `hardware` picks the hardware adapter and `software` picks WARP for Direct3D 12 and lavapipe for Vulkan, ignoring case. Any other value throws `ArgumentException`. `GpuDeviceSelection` falls back to the software adapter when hardware is requested and the backend throws `NoAdapter`, and logs a warning. Any other failure is not retried.
- The fixture takes xUnit's `IMessageSink` and routes every device log at `Information` and above to it, so validation messages appear in the test output. The `xunit.runner.json` of both test projects turns on `diagnosticMessages`, which also shows the adapter each backend chose.
- WARP comes from Microsoft.Direct3D.WARP. Its build targets sit under `build/native` and NuGet never imports them into a .NET project, so TestSupport references the package with `GeneratePathProperty` and copies `build/native/bin/x64/d3d10warp.dll` beside every test assembly that references TestSupport.
- lavapipe comes from Stride.Dependencies.Lavapipe, referenced with `ExcludeAssets="all"` and `GeneratePathProperty`, so its loader hook never runs. TestSupport copies `runtimes/win-x64/native` and `runtimes/linux-x64/native` (`vulkan_lvp.dll` or `libvulkan_lvp.so` with `lvp_icd.json`) to the same paths in the test output. Before creating the Vulkan device the fixture sets `VK_ADD_DRIVER_FILES` to the `lvp_icd.json` for the current operating system, so the loader offers lavapipe as a CPU device beside any hardware device. This lavapipe build covers the full Vulkan baseline.
- `GpuProbe(device)` holds the helpers. `CreateTexture(desc)` returns a `ProbeTexture`, which keeps the handle, the description, and the `TextureState` (synchronization, access, layout) its next barrier starts from. `ProbeTexture.TransitionTo(state)` returns the barrier over every mip and layer and discards the contents when the texture was undefined. `WriteLayers(texture, layers)` fills every mip of each layer through upload allocations at `TextureCopy.RowPitch` and `CopyBufferToTexture` in a frame of its own, and `WriteTexture(texture, mips)` does the same for layer 0. `ReadTexture(texture, region)` transitions the texture to `CopySource`, copies the region of `region.Layer` into a `Readback` buffer at `TextureCopy.RowPitch` in a frame of its own, waits idle, and decodes each texel with `TexelDecoder`, as values for float formats and as normalized values for 8-bit formats, in red, green, blue, alpha order. A `D32Float` texel decodes as the depth and an `R16Float` or `R32Float` texel as its value, in red with 0 in green and blue and opaque alpha. An `Rg16Float` texel decodes as its two values in red and green, with 0 in blue and opaque alpha. `TextureState.DepthStencilWrite` is the depth-attachment state for probes.
- `GpuProbe.CompileShader(entry)` compiles a `ShaderManifestEntry` through `DxcShaderCompiler` to DXIL or SPIR-V for the device's backend, with the same flags as the offline build in Release. Probe sources live in `tests/SharpCraft.Rendering.TestSupport/Shaders/` and are copied to `ProbeShaders/` in the test output, which is the source root. The `.hlsl` and `.hlsli` files of `src/SharpCraft.Engine.Rendering/Assets/Shaders/` are copied to `RenderingShaders/`, which is the include directory, so probes include `Common/Bindless.hlsli` exactly as the renderer's shaders do. Each probe's pass constants have a C# mirror in the test project declared `[StructLayout(LayoutKind.Sequential, Pack = 4)]`.
- Probes assert values read back within a stated tolerance through `TexelAssertions.ShouldBeApproximately`, never bit-exact output, because hardware and software devices differ in the last bits.

| Test class | Proves |
|---|---|
| `ClearReadbackTests` | A render target cleared to a random color reads back that color within 1/255. A full-screen triangle drawn right after `BeginRendering`, with no viewport or scissor set, covers the whole render area. |
| `ComputeStorageTextureTests` | A compute shader writes a function of the thread id through a storage texture's UAV index, and every texel reads back within 1e-4. |
| `UploadRingSampleTests` | A texture filled through the upload ring and `CopyBufferToTexture` is read by a compute shader through its bindless index and returns the uploaded texels within 1e-5. |
| `R16FloatTests` | An `R16Float` render target cleared to a random value reads back that value in red within 1e-3. An `R16Float` texture filled with random half values through `GpuProbe.WriteTexture` and copied by `CopyTexture.hlsl` through its bindless shader resource view returns each value in red, with 0 in green and blue and 1 in alpha, within 1e-3. |
| `Rg16FloatTests` | An `Rg16Float` render target cleared to a random value in red and green reads back those values within 1e-3. An `Rg16Float` texture filled with random half values through `GpuProbe.WriteTexture` and copied by `CopyTexture.hlsl` through its bindless shader resource view returns each texel's two values in red and green, with 0 in blue and 1 in alpha, within 1e-3. |
| `R32FloatTests` | An `R32Float` render target cleared to a random value reads back that value in red. An `R32Float` texture filled with random values through `GpuProbe.WriteTexture` and copied by `CopyTexture.hlsl` returns each value in red. `IncrementStorage.hlsl` loads every texel of an `R32Float` storage texture through its bindless UAV index and stores it plus 1, and the readback equals the uploaded values plus 1. Each comparison holds within 1e-6 relative to the largest magnitude. |
| `TransmittanceBlendTests` | A full-screen `FillColor.hlsl` draw of a random color c with random alpha a under `BlendMode.Transmittance`, over an `Rgba16Float` target cleared to a random color d, reads back c + d * a in every channel within 2e-3. |
| `BufferViewTests` | A buffer created with `UnorderedAccess` usage reads back its uploaded values through an SRV as a `ByteAddressBuffer`, and stores a compute shader's writes through a UAV as a `RWByteAddressBuffer`, both within 1e-6. |
| `PushConstantsTests` | A 5-byte constants struct pushed over an earlier 8-byte one reaches the shader with the rest of its last dword zeroed. |
| `SamplerSlotTests` | Each `SamplerSlot` filters as named, sampling a 2x1 texture with two mips through `SampleLevel` within 0.01. Point and linear filtering, clamp and wrap, and nearest versus linear mip selection have exact expected values. Anisotropic filtering blends the mips strictly between their values, because the hardware's anisotropic blend weights are implementation-defined. `ShadowCompare` samples a `D32Float` texture with `SampleCmpLevelZero` and passes only where the reference is strictly greater, with linear filtering between texels. |
| `ReleaseQueueGpuTests` | A view released while its frame is in flight keeps its index, so a view created before the fence passes gets a different index, and the first view created after the fence passes gets the released index back. |
| `DepthTestTests` | Under `Greater` with writes, a quad at 0.75 after one at 0.25 leaves its color, and a later quad at 0.5 leaves that color unchanged. Under `GreaterEqual`, a quad at exactly the cleared depth draws. Without writes, a passing quad leaves the cleared depth within 1e-6. A quad at a random depth reads back that depth through `CopyTextureToBuffer` within 1e-6. |
| `TextureArrayTests` | A depth-only `DepthQuad` pipeline with no color formats draws a full-screen quad at a random depth in (0, 1) into layer 1 of a three-layer `D32Float` array whose layers were cleared to 0, and layer 1 reads back that depth while layers 0 and 2 read back 0, within 1e-6. A three-layer `Rgba8Unorm` array filled with one random color per layer through `GpuProbe.WriteLayers` and sampled by `SampleArray.hlsl` through a `Texture2DArray` view returns each layer's color within 1/255. |
| `CubeTextureTests` | `WriteCubeFaces.hlsl` writes (face, 0, 0, 1) into every texel of mip 1 of a two-mip `Rgba16Float` cube through a `Texture2DArray` UAV over its six layers, and `SampleCube.hlsl` samples the `Cube` view at mip 1 with `SamplerPointClamp` along +X, -X, +Y, -Y, +Z, and -Z and returns 0 to 5 within 1e-3. `CopyTextureToBuffer` of layer 4 mip 1 reads back 4. |
| `DepthClampTests` | With `Clamp`, a full-screen `DepthQuad` at depth 1.5 under `GreaterEqual` writes its color within 1/255 and stores depth 1.0 within 1e-6. Without `Clamp` the same quad is clipped, and the target keeps its clear color and clear depth. |
| `PipelineReleaseTests` | A pipeline released after `SetPipeline` in a recording frame still draws its color in that frame. `SetPipeline` with the released handle after the fence has passed throws `StaleHandleException` carrying the handle's index and generation. |
| `TimestampTests` | A frame that writes slot 0, dispatches `WriteBuffer.hlsl`, and writes slot 1 is published after two more empty frames with its `FrameNumber`, a slot 0 tick above 0, a slot 1 tick at least the slot 0 tick, a difference under one second, and 0 in slot 2. `FrameNumber` increases by exactly 1 over three consecutive frames. `WriteTimestamp(TimestampQueries.Capacity)` throws `ArgumentOutOfRangeException` carrying the index. |

`DepthQuad.hlsl` draws a full-screen triangle at the depth in its pass constants and writes the color in its pass constants. `DepthQuadScene` creates an `Rgba8Unorm` color target, a `D32Float` depth target, and a `DepthQuad` pipeline, draws a list of quads in one frame, and reads either target back.

### Renderer GPU tests

The renderer GPU tests in `SharpCraft.Engine.Rendering.Tests/RhiGpu` run the built pass shaders, loaded through `ShaderLibrary` over the test output's `Shaders` directory, and the probe shaders below. The convention probes among them check the screen, matrix, and winding conventions.

| Probe | Entries | Mirror | Contents |
|---|---|---|---|
| `Triangle.hlsl` | `VSMain`, `PSMain` | `TriangleConstants(Color, A, B, C)` | Draws one triangle whose three vertices are NDC positions in the pass constants, in the pass color. |
| `ScreenMapping.hlsl` | `CSMain` | `ScreenMappingConstants(Uv, OutputIndex)` | Stores `float4(NdcToScreenUv(ScreenUvToNdc(Uv)), ScreenUvToNdc(Uv))` from `Common/Screen.hlsli`. |
| `MatrixOrder.hlsl` | `CSMain` | `MatrixOrderConstants(Vector, OutputIndex)` | Binds `FrameConstants` at `b1` and stores `mul(float4(Vector, 1), ViewProjection)`. |
| `SunDisk.hlsl` | `VSDiskCenter` | `SunConstants` | Includes `Passes/Sun.hlsl` and emits a full-screen triangle with `SunVaryings`, so the built `sun_ps` links against the same struct. `TexCoord` is 0.5 at the center of the target and `WorldDir` points straight up. |
| `GraphProbe.hlsl` | `VSMain`, `PSFill`, `PSSample` | `GraphProbeConstants` | Draws a full-screen triangle at the depth in its pass constants. `PSFill` writes the constant color and `PSSample` loads the texture at the bindless index in its constants at the pixel position. |
| `DefinedColor.hlsl` | `PSMain` | none | Returns its `FILL_COLOR` define times a `float4` pass constant. WARP leaves 4-pixel blocks of the target unwritten for a pixel shader whose output is a compile-time constant, and reading the constant makes it fill every pixel. |
| `Penumbra.hlsl`, `ShadowSample.hlsl`, `CascadeSelection.hlsl` | `CSMain` | `PenumbraConstants`, `ShadowSampleConstants`, `CascadeSelectionConstants` | Described in Shadow tests. |
| `ClusterMath.hlsl` | `CSIndex`, `CSMinimum`, `CSMaximum` | `ClusterMathConstants` | Described in the Clustered lights section's Tests. |
| `CubeConvention.hlsl`, `Furnace.hlsl` | Described in IBL tests | `CubeConventionConstants`, `FurnaceConstants` | Described in IBL tests. |
| `ExposureLoad.hlsl` | `CSMain` | `ExposureLoadConstants` | Described in Auto-exposure tests. |
| `LocalExposureGain.hlsl`, `BaseLayerSample.hlsl` | `CSMain` | `LocalExposureGainConstants`, `BaseLayerSampleConstants` | Described in Local exposure tests. |
| `AtmosphereLutProbe.hlsl` | `CSTransmittance`, `CSSkyView`, `CSIntegration`, `CSIlluminance`, `CSCapture` | `AtmosphereLutProbeConstants` | Described in Atmosphere tests. |
| `AerialPerspectiveProbe.hlsl` | `CSSample`, `CSIntegration` | `AerialPerspectiveProbeConstants` | Described in Aerial perspective. |
| `SkyVisibilityProbe.hlsl` | `CSTrace`, `CSVisibility` | `SkyVisibilityProbeConstants` | Described in Sky visibility. |
| `HiZTraceProbe.hlsl`, `HiZMipLoad.hlsl` | `CSMain` | `HiZTraceProbeConstants`, `HiZMipLoadConstants` | Described in Hi-Z tests. |

`AtmosphereLutProbe.hlsl` takes `Hammersley` from `Common/Ibl.hlsli`, which computes the radical inverse with `reversebits`. Compute probes store to a `RWByteAddressBuffer` rather than a storage texture, because one `float4` needs no texture.

| Support type | Role |
|---|---|
| `StorageReadback(device)` | `Read(record)` creates a 16-byte raw storage buffer, lets the caller record the dispatch with the buffer's heap index, copies the buffer to a readback buffer, waits idle, and returns the `float4` stored at byte 0. |
| `ProbeRenderTarget(probe, ProbeTargetSize)` | A render target of the given size and format. `Draw(pipeline, constants)` clears it to `ClearColor`, draws vertices 0 to 2 in one frame, and reads every texel back in row-major order. |
| `BackendTheoryData.CrossWith(values)` | Theory rows for every backend and value, for theories with a data column of their own. |
| `SyntheticScene` | A fixed world from the real `World`, `Chunk`, and `BlockRegistry` types. It holds three by three chunks, a ground layer at Y 0 with a uniform middle-gray top and dirt sides, and five stone pillars, with three uniform 4 by 4 block materials built by `BlockTextureArrayBuilder` and uploaded through `GpuBlockTextures`. The default camera sits at (8, 6, -14) looking at (8, 3.5, 0) with a 70 degree reversed-Z infinite projection, and the sun stands at 30 degrees azimuth and `SunElevationDegrees` elevation, 45 by default. It renders through `SceneRenderer` into a 160 by 96 `Rgba8Unorm` target. `RenderUntilMeshed` renders frames until two consecutive frames find no dirty chunk, no pending mesh, no pending occupancy build, and no "Occupancy upload" pass, and returns the second. `MakeFramesRepeatable` and `RenderUntilConverged` are described in Scene tests. `SyntheticScene(device, preset)` builds a `SyntheticPreset` scene. |
| `SyntheticPreset` | The synthetic versions of the game's scene presets, each at the sun elevation `GameSun.CalculateElevationDegrees` gives for the game preset's hour. `Noon` (12:00, 90 degrees), `Dawn` (5:30, -7.5 degrees), and `Night` (22:00, -60 degrees) keep the default camera. `Cave` (12:00) builds a stone shell from (2, 1, -4) to (14, 6, 4) with a solid roof at Y 6 on the ground layer, places the camera at (4, 3, 0.5) looking at (13, 2, 0.5) along the shell, and lights it with a torch point light at (8.5, 1.55, 0.5) with color (1, 0.55, 0.2), a flux of 100 lumens, and a range of 12. `Underwater` (12:00) fills every non-solid block from (-4, 1, -16) to (20, 4, 12) with `SyntheticScene.Water`, so the surface is at Y 5, and places the camera at (8, 3, -12) looking at (8, 2, 0), inside the water. |
| `OutputTransformProbe(device)` | `Resolve(OutputTransformCase(SceneLuminance, Gain, BloomLuminance, BloomStrength))` resolves a uniform 4x4 `Rgba32Float` scene and bloom through the built `fullscreen_vs` and `output_ps` into a 4x4 `Rgba8Unorm` target, with `Gain` copied into a device-local exposure buffer that the shader reads through `LoadExposure`, a compensation of 1, and the bloom flag set when `BloomStrength` is above 0. It returns every color channel of every texel. |

| Test class | Proves | Tolerance |
|---|---|---|
| `MatrixOrderTests` | A Faker matrix with entries in [-1, 1], uploaded as `FrameConstants.ViewProjection` through a 256-byte-aligned upload allocation and `SetConstantBuffer`, transforms a Faker vector in [-1, 1] as `Vector4.Transform` does. | 1e-4 per component |
| `ScreenOrientationTests` | A triangle over (-1, 0), (3, 0), (-1, 2) with `CullMode.None` fills exactly the top half of an `Rgba8Unorm` target of Faker width and even Faker height with the Faker color, from row 0, and leaves the bottom half at the Faker clear color. `NdcToScreenUv(ScreenUvToNdc(uv))` returns a Faker uv, and `ScreenUvToNdc(0, 0)` is (-1, 1). | 1/255 for colors, 1e-6 for the mapping |
| `WindingTests` | With `CullMode.Back`, the full-screen triangle (-1, -1), (-1, 3), (3, -1), which is clockwise on screen, covers every texel in its Faker color, and the same vertices in counterclockwise order leave every texel at the clear color. | 1/255 |
| `SunDiskTests` | The built `sun_ps`, sampled at the disk center into a 1x1 `Rgba32Float` target with `Color` (1, 1, 1), `Elevation` 1, and `ElevationFade` 1, renders the zenith disk at 1.469467e9 nits once the pre-exposure is divided out, keeps the pre-exposed zenith disk in [1, 65504], and is dimmer at 5 degrees than at 60 degrees. | 5% for the absolute luminance |
| `SunPassTests` | Three cases rendered through `SunGraphPass` into an imported `Rgba16Float` target over a cleared depth, with a camera at the origin looking at the sun and `RenderContextBuilder` inputs. The pre-exposed disk luminance at 45 and 90 degrees, the half-precision headroom at 0.5, 5, 15, 20, 30, 45, and 90 degrees, and the solar angular diameter at zenith. | 1% for the luminance, 10% for the diameter |
| `OutputTransformTests` | Through `OutputTransformProbe`, infinity, NaN, 100, 33000, and 65504 at a gain of 1 render white, and negative infinity, -1000, and -0.5 render black. Middle gray metered by `PhysicalCamera.ExposureFromAverageLuminance` renders strictly between black and white. A middle-gray scene under a bloom of 4 renders brighter on average by more than 0.05 at a bloom strength of 0.5 than at 0.02. Every color channel of every texel is checked. | 2/255 from white or black |
| `RenderGraphExecutorTests` | A transient `Rgba16Float` texture cleared to a random color in one pass and sampled into an imported target by the next reads back that color within 1e-3. A culled pass's lambda never runs and the surviving pass's lambda runs once per `Execute`. A transient with the same name and descriptor resolves to the same `TextureHandle` in consecutive frames. An import written as a render target with a null final state reports the render-target state, and importing it with that state the next frame samples the written color. A pass that reads depth with `ReadDepth` and a non-writing `Greater` test leaves the nearer quad's color. | 1e-3 |
| `ExecutorTimingTests` | After four frames of a two-pass graph, `LastTimings` holds exactly the two pass names in order, each with milliseconds at or above 0 and below 1000. With different pass names every frame and one device frame without an `Execute`, `LastTimings` holds the names of the frame two device frames back. | none |
| `PipelineLibraryTests` | Equal keys return the same handle, and an apply with nothing pending keeps the handle. A `fullscreen_vs` and `output_ps` pipeline whose pixel shader is replaced twice by `DefinedColor.hlsl` variants draws each variant's color across the whole target. | 1/255 |
| `GpuChunkMeshStoreTests` | A dirty chunk goes through `Update` and `PrepareUploads`, polled across frames until the background meshing completes, and its recorded uploads leave the vertex and index buffers holding exactly the mesh's floats and indices. After `Update` without the chunk, `Meshes` is empty and validation stays clean across two more frames. A chunk that completes meshing twice before one `PrepareUploads` yields one upload, whose mesh is the resident one. | exact |
| `CrossBackendEquivalenceTests` | For each of the five `SyntheticPreset` scenes with repeatable frames, the display on Direct3D 12 and on Vulkan differs by more than 4/255 in some color channel in at most 0.5% of texels. On each backend, for noon, dawn, and night, the top row's mean color is more than 0.1 from the bottom row's, so the image holds both sky and terrain. Each preset shows its feature on each backend, reading the scene in cd/m² as the captured scene color over the frame's `PreExposure`. The noon top row's mean blue radiance is more than 2 times its red. The dawn mean luminance is more than 100 times below noon's. The night mean luminance is more than 30 times below dawn's. The cave top row's mean luminance is more than 500 times below the noon top row's, because sky visibility removes the sky ambient from the sealed chamber. The underwater display's mean blue is more than 3 times its red. | 4/255 per channel, 0.5% of texels. The feature bounds sit at least 1.7 times below the measured ratios, which are noon 3.60, dawn 4734, night 127.2, cave 1275, and underwater 765. |
| `BlockEditRemeshTests` | With repeatable frames and `UseSkyVisibility` off, after three stone blocks are set in front of the camera and the chunk is marked dirty, every frame before the chunk's new mesh is resident matches the frame before the edit, the frame whose upload lands changes more than 1% of texels, and the next frame matches it. Sky visibility stays off because the edited chunk's occupancy builds in the background after its mesh lands, so its darkening reaches a later frame and changes the metered exposure, which moves display texels by about 1/255. | 1/255 per channel |

The feature GPU test classes are described with their features.

| Test classes | Section |
|---|---|
| `AtmosphereLutTests`, `SkyViewLutTests`, `SkyPassTests`, `AerialPerspectiveTests` | Atmosphere |
| `ShadowPenumbraShaderTests`, `ShadowPassTests`, `ShadowSamplingTests` | Shadow tests |
| `SceneLightingTests`, `SceneShadowTests`, `SceneWaterTests`, `ScenePostProcessingTests`, `SceneExposureTests`, `SceneMaterialTests` | Scene tests |
| `StaticMeshTests` | Static meshes |
| `ClusterMathTests`, `LightClustersTests` | The Clustered lights section's Tests |
| `CubeConventionTests`, `FurnaceTests`, `IblSkyCaptureTests`, `EnvironmentLightingTests` | IBL tests |
| `WaterPassTests` | Water tests |
| `GtaoTests` | Ambient occlusion tests |
| `VolumetricTests` | Volumetric tests |
| `TemporalAaTests` | TAA tests |
| `AutoExposureConvergenceTests` | Auto-exposure tests |
| `LocalExposureTests` | Local exposure tests |
| `BloomPyramidTests` | Bloom tests |
| `SkyVisibilityTraceTests`, `GpuOccupancyClipmapTests`, `SceneSkyVisibilityTests` | Sky visibility tests |

`output_ps` adds a TPDF dither of at most 1.5/255, and the `Rgba8Unorm` write rounds to the nearest of 255 steps, so a clipped channel lands at most 2/255 from 0 or 1. `OutputTransformTests` therefore takes white as at least 1 - 2/255 and black as at most 2/255. Its middle-gray case asserts the range between those bounds, so it fails when the metered middle gray clips to either end. Its bloom case compares two bloom strengths with the scene and bloom textures uniform, so the comparison depends on the composite alone.

The equivalence tolerance absorbs rasterization and transcendental differences between drivers, while a Y flip, a winding error, or a wrong exposure on one backend moves far more than 0.5% of the texels by more than 4/255. One tolerance serves all five presets on hardware devices and on WARP against lavapipe. Noon, dawn, cave, and underwater differ by at most 3/255 everywhere. Night differs by up to 22/255 in isolated texels, which make up 0.020% of the image, a 25-fold margin under the 0.5% bound.

The GPU-free tests over the RHI renderer's pure pieces are `RenderGraphCompilerTests`, `RenderGraphCompilerBarrierTests`, `RenderGraphCompilerImportTests`, `PassBuilderTests`, `GraphResourceTableTests`, `TransientPoolTests`, `PendingPassNamesTests`, `RenderGraphExecutorAttachmentTests`, `ClipRectScissorTests`, `PassTimingsTests`, `PipelineLibraryCacheTests`, `ChunkResidencyTests`, `ChunkUploadBudgetTests`, `ChunkVisibilityTests`, `SunDiskConstantsTests`, `FrameConstantsUploadTests`, `SunShadowCascadesTests`, `WaterGraphPassTests`, `BloomPyramidTests` in `Frame`, `ShadowCascadesTests`, `ClusterGridTests`, `ClusterLightAssignmentTests`, `ExposureAdaptationTests`, `AutoExposureWindowTests`, `LocalExposurePyramidTests`, `TemporalJitterTests`, `TemporalHistoryTests`, `IblBakeScheduleTests`, `IblBakeInputsTests`, `ShaderDependencyIndexTests`, `ShaderStructReflectorTests`, `SharedStructLayoutTests`, `ChunkOccupancyTests`, `OccupancyClipmapLayoutTests`, `OccupancyClipmapTests`, and `ChunkOccupancyStoreTests` in `SkyVisibility`, `GameSunTests` in `RhiGpu`, plus `SwapchainImageStatesTests`, `SmokeArgumentsTests`, and `GameRenderContextBuilderTests` in the client tests. `RenderGraphExecutorAttachmentTests` records into `RecordingCommandList`, a command list that keeps only its rendering scopes, because NSubstitute cannot proxy the span parameters of `ICommandList.Barrier`.

`GameSunTests` checks that `GameSun.CalculateElevationDegrees` at a Faker hour gives 90 degrees less 15 degrees per hour from noon, within 0.05 degrees.

Without `VK_LAYER_KHRONOS_validation` the GPU tests on Vulkan run unvalidated.

## Phases

Every phase is red-first TDD for pure logic. GPU and native glue is build-verified and covered by GPU tests on both backends. "Visual" names what Brandon checks in game.

### P1: RHI core, both devices, swapchains, ImGui through the RHI

**Scope**

- Projects. Create `SharpCraft.Engine.Rhi`, `SharpCraft.Engine.Rhi.D3D12`, `SharpCraft.Engine.Rhi.Vulkan`, `tools/SharpCraft.ShaderCompiler`, `tests/SharpCraft.Engine.Rhi.Tests`, and `tests/SharpCraft.Rendering.TestSupport`, and add the P1 packages.
- Pure RHI logic. `HandlePool<T>`, `DescriptorAllocator`, `UploadRing`, `ReleaseQueue`, the binding-model validator, and `RendererSelection`.
- Direct3D 12 device. Agility SDK through the device factory, falling back to the inbox runtime when the factory is unavailable. Adapter selection by `DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE` or WARP on request. The capability check, the debug layer and `InfoQueue1` callback, the two descriptor heaps, the fixed sampler table, the global root signature, the direct queue and fence, the upload ring, and the `FLIP_DISCARD` swapchain with tearing and resize.
- Vulkan device. A Vulkan 1.3 instance with the surface extensions and, when present, the validation layer and debug messenger. Physical device selection (discrete, then integrated, then CPU only when software is requested or nothing else exists). The capability check, one graphics queue that can present, VMA, the two descriptor set layouts and the pipeline layout, the fixed sampler table, the timeline semaphore, the upload ring, and the swapchain with present-mode selection and out-of-date handling.
- Minimal shader build. The manifest, the MSBuild step, DXIL and SPIR-V outputs, `Bindless.hlsli`, and `Samplers.hlsli`, enough for the ImGui shader and the GPU tests.
- ImGui. `ImGuiRenderer` in `SharpCraft.Engine.Rendering`, written once against the RHI. It pulls `ImDrawVert` from an upload-ring structured buffer, uses a 16-bit index buffer, samples the texture named by the draw command's texture id through the resource heap with the linear-clamp sampler, and converts clip rectangles to scissors. The client maps Silk.NET.Input events to `ImGuiIO`.
- SDK. `GuiTextureId` (an opaque `readonly record struct`) replaces raw texture ids in `IGui.DrawImage` and `IAvatarProvider.AvatarTextureId`. The RHI renderer wraps `BindlessIndex` values in it. The enums in `IGui.cs` move to their own files.
- Client. `--renderer d3d12|vulkan` and window creation with `GraphicsAPI.None` for the RHI backends. The RHI path draws a clear color and every HUD.

**Exit.** Both RHI backends draw the HUDs over a clear screen. Resize, minimize, VSync on and off, and tearing work on both. Validation stays clean for five minutes on both.

**TDD.** Handle reuse bumps the generation and a stale handle is rejected. The descriptor allocator reuses freed indices and throws at capacity. The upload ring wraps, aligns, and refuses a slice whose fence is pending. The release queue frees only what the completed fence covers. The binding-model validator rejects a stray binding, a counter binding, and an oversized push-constant block. Renderer selection returns the right backend for each option and operating system. Clip-rectangle to scissor conversion clamps to the framebuffer.

**GPU tests, both backends.** Clear and read back. A compute shader writes a storage texture that reads back correctly. A texture written through the upload ring reads back through a bindless index. Each fixed sampler slot filters as named. A released resource survives until its fence passes.

**Visual.** HUDs under `--renderer d3d12` and `--renderer vulkan`.

### P2: Render graph, full shader toolchain, first lit frame on both backends

**Scope**

- Graph. `RenderGraph`, `PassBuilder`, `RenderGraphCompiler`, `RenderGraphExecutor`, and the transient pool.
- Toolchain. `Shared/` structs with C# mirrors and the DXIL plus SPIR-V layout reflection test, Debug shader symbols, hot reload on both backends, and the screen-space helpers.
- Frame plumbing. Frame constants through the upload ring, chunk mesh upload into GPU buffers in the current vertex layout with 32-bit index buffers, the frame-start upload pass, and per-pass GPU timings in the ImGui overlay.
- Passes. Sky, terrain lit by the unshadowed sun, and the output transform with the manual physical-camera exposure.
- Cross-backend equivalence. A GPU test renders a fixed synthetic scene (deterministic chunks, fixed camera and time) through the real renderer on both backends and compares the display-referred images within tolerance.

**Exit.** Both backends render the first lit frame. The equivalence test passes. Block edits remesh with no stale frame. Hot reload works on both. Validation stays clean.

**TDD.** Graph compile behavior: a read with no earlier writer is rejected, an unconsumed pass and its producer chain are culled, a side-effect pass survives, a render-target write followed by a sampled read emits exactly one transition, two sampled reads emit nothing between them, storage write after storage write emits an access barrier, a per-mip downsample transitions each mip separately, a transient's first use discards from `Undefined`, an imported resource ends in its required state, and history state carries into the next frame. Struct layouts match on both targets. **GPU probes, both backends:** the matrix-order probe, the Y-flip probe, the winding probe, and the `SkyIlluminance`, `SunDisk`, `SunPass`, `TwilightSky`, and `OutputTransform` tests.

**Visual.** Direct3D 12 against Vulkan.

### P3: Parity part 1

**Scope.** Cascaded shadow maps with PCSS into a `D32_FLOAT` texture array sampled through the comparison sampler. The IBL bake (sky capture, prefiltered specular, irradiance, DFG LUT) in compute. Clustered lights with the cluster build in compute and light lists in structured buffers. Water with SSR as it renders today. The torch's model draw folds into the opaque pass and its light is a point light in the cluster lists.

**Exit.** Both backends render shadows, image-based lighting, point lights, and water, with validation clean.

**TDD.** Cascade split and fit math with reversed depth, when a frame casts sun shadows, cluster index math, the cluster light-list bounds, the IBL bake schedule and inputs, the frame constants' lighting members, and water visibility. **GPU probes, both backends:** the `ShadowPenumbraShader`, `Furnace`, and `IblSkyCapture` tests, the cube convention, cluster math and light lists, the shadow pass and shadow sampling, the environment bake, static meshes, the water pass, and the synthetic scene's point light, IBL, static mesh, shadow, and water tests, with `CrossBackendEquivalenceTests` and `BlockEditRemeshTests` over the full scene.

**Visual.** Shadows at several sun angles, torches, and water.

### P4: Parity part 2, scene presets, cutover, OpenGL deletion

**Scope**

- Ports. GTAO, volumetrics, TAA, histogram auto-exposure, local exposure, and bloom. FXAA is dropped, as the Antialiasing decision states.
- Scene presets. A debug `--scene noon|dawn|night|cave|underwater` option fixes the time of day, camera pose, and world seed so both backends can be compared frame for frame.
- Sign-off. Brandon compares the five presets across Direct3D 12 and Vulkan.
- Cutover. `--renderer` accepts `auto`, `d3d12`, and `vulkan`, defaults to `auto`, and falls back through the candidate list. `Game` owns `RhiGameRenderer` directly, and the client references no OpenGL package or type.
- Deletion. `DefaultRenderPipeline`, every GL pass and renderer, `ShaderProgram`, `ComputeProgram`, `ShaderStorageBuffer`, `UniformBufferObject`, `UniformData`, `Shaders`, `ShaderPreprocessor`, `Texture2d`, `Framebuffer`, `ColorTarget`, `FullscreenQuad`, `RenderTargets`, the GLSL directory, `GlContextFixture`, the GL `GpuCollection` and `ShaderProbe`, `ShaderCompilationTests` (the shader build step replaces it), and the `Silk.NET.OpenGL` and `Silk.NET.OpenGL.Extensions.ImGui` packages. Every remaining GL-based GPU test is ported to `GpuProbe` first. `CLAUDE.md` and the rendering docs drop their OpenGL content in the same change.

**Exit.** No OpenGL reference in any project. The full suite is green on both backends with hardware devices and with software devices. Brandon plays a full day and night cycle on each backend.

**TDD.** Ported invariants from `TemporalAa`, `AutoExposureConvergence` (with the half-step adaptation and `LoadExposure` cases), and `BloomPyramid` on both backends, the TAA jitter and history, the adaptation clock and the histogram window, the local exposure pyramid sizes, levels, gain, and base layer sample, the bloom level sizes and upsample weights, the GTAO depth and occlusion, the volumetric blend and shadowing, and the `R16Float` format and `Transmittance` blend on both backends, plus the cross-backend equivalence test extended to all five presets.

**Visual.** The five presets on both backends.

### P5: PBR materials and physical lights

**Scope**

- SDK. `ISharpCraftSdk.Materials` registers `BlockMaterial` LabPBR 1.3 sets, and `BlockDefinition.MaterialTop`, `MaterialBottom`, and `MaterialSides` name a material per face. The SDK carries no image decoding and no package.
- Block texture arrays. `BlockMaterialLoader`, `BlockMaterialImages`, `BlockTextureArrayBuilder`, and `BlockTextureLayers` turn the registered materials into albedo, normal, and specular arrays with one layer per material, and `GpuBlockTextures` uploads them through `TextureArrayUploader`. Terrain and the depth prepass sample them through `SamplerAnisotropicWrap`, full linear with 16x anisotropic filtering, or through `SamplerAnisotropicWrapClampV` for a material that does not tile vertically.
- Mips. `BlockMipChain` builds every mip from its full footprint in mip 0, with the Toksvig-adjusted smoothness, the metal-code and emission rules of the Block texture mips section, and sRGB-correct albedo averaging.
- Shading. `Common/LabPbr.hlsli` decodes the `_n` and `_s` maps, and `terrain_ps` passes the decoded `F0` to the direct and image-based lighting.
- Parallax. `Common/Parallax.hlsli` traces parallax occlusion from the normal map's height through the derivative tangent frame of `CalculateCotangentFrame`, with a `ParallaxDepth` of 0.25, 8 to 32 steps, and a fade to no shift between 60 and about 78 degrees off the normal.
- Lights. Point lights are authored in lumens and fall off with the windowed inverse-square of the Point lights decision. Blocks emit `albedo * emission * 1000` cd/m², as the Block emission decision states.
- Content. The core mod ships its LabPBR sets under `Assets/Textures/Blocks/`, glowstone among them, and the hotbar shows each block's material albedo.

**Exit.** Every block face draws from its material on both backends, emissive blocks and point lights light the scene in physical units, and validation stays clean.

**TDD.** `BlockMipChainTests` and `ToksvigTests` cover the mip sizes, the footprint averages, the Toksvig adjustment, and the metal and emission codes. `BlockMaterialImagesTests`, `BlockTextureArrayBuilderTests`, and `BlockTextureLayersTests` cover the map fills and rejections, the layer order and sizing, and the face selection with its fallbacks. `PhotometryTests` covers the lumen to candela conversion. `CoreModTests` checks that every block face resolves to a registered material whose files exist.

**GPU tests, both backends.** `LabPbrDecodeTests`, `PointLightFalloffTests`, `ParallaxTests`, and `TextureArrayUploaderTests`, and the emission, parallax, flat parallax, face seam, and vertical clamp cases of `SceneMaterialTests` together with the point light case of `SceneLightingTests` through the whole scene.

**Visual.** Block materials, parallax occlusion, and glowstone and torch light on both backends.

### P6: Atmosphere LUTs and exposure

**Scope**

- Atmosphere LUTs. `AtmosphereLutGraphPass` renders Hillaire's transmittance, multiple-scattering, and sky-view LUTs every frame from the HUD's Rayleigh, Mie, and ozone scales and Mie asymmetry, as Atmosphere describes. `Common/Atmosphere.hlsli` holds only the Hillaire model and the night sky.
- Sky. The sky pass draws the sky-view LUT plus the night sky, the stars, and the moon, clamped at `HalfPrecisionSceneCeiling`.
- IBL capture. The bake follows the LUT passes and captures the sky-view LUT plus `NightSkyRadiance`, so the reflected sky is the drawn sky.
- Aerial perspective. The 1024 by 32 atlas of 32 depth slices, the full-screen composite after the terrain and its static meshes, and `water_ps` applying the atlas to its own color.
- Metering. The histogram average keeps only the weight between the 10th and 90th percentiles.
- Adapted exposure. The exposure buffer holds the absolute exposure, and `HistogramExposure.ReadCompletedExposure` returns the copy from two frames earlier without a stall.
- Pre-exposure. `RenderContextBuilder` pre-exposes by the adapted exposure through `PreExposureSelection`, with `DaylightModel.PreExposure` as the fallback, and the game and the synthetic scene pass it the read-back exposure. The TAA resolve rescales its history by the pre-exposure ratio, shading rescales the IBL cubes by `IblExposureScale`, the sky, sun, terrain, static mesh, and water passes clamp at `HalfPrecisionSceneCeiling`, and the aerial perspective composite caps its in-scatter so the hazed sum stays under it.

**Exit.** Both backends draw the sky, its reflections, and the distant haze from one set of LUTs, the exposure follows the scene from daylight into a cave with no pre-exposure step visible, and validation stays clean.

**TDD.** `PreExposureSelectionTests` and `RenderContextBuilderTests` cover the pre-exposure choice and its fallbacks. `TemporalHistoryTests` cover the recorded pre-exposure and the history scale. `FrameConstantsUploadTests` cover `IblExposureScale`. `IblBakeScheduleTests` and `IblBakeInputsTests` cover the bake schedule and its inputs, and `SunDiskConstantsTests` the disk under the scene ceiling.

**GPU tests, both backends.** `AtmosphereLutTests`, `SkyViewLutTests`, and `SkyPassTests` cover the LUTs, the sky view against the daylight model, and the drawn sky. `AerialPerspectiveTests` and the aerial perspective cases of `WaterPassTests` cover the atlas, the composite, and the water. `IblSkyCaptureTests` and `EnvironmentLightingTests` cover the capture from the sky view and the bake over a real LUT, and `IblExposureScaleTests` the IBL rescale. `AutoExposureConvergenceTests` cover the percentile metering, the absolute exposure, and the readback, `TemporalAaTests` the history rescale, and `SunPassTests` the disk under the ceiling. `ScenePostProcessingTests` cover the pass order, and `CrossBackendEquivalenceTests` the five presets.

**Visual.** The sky at dawn, noon, and dusk, distant terrain haze, and walking from daylight into a cave, on both backends.

### P7: Sky visibility

**Scope**

- Occupancy. `ChunkOccupancy`, `OccupancyClipmapLayout`, and `OccupancyClipmap` keep a three-level bit clipmap of the occluding blocks around the camera, and `ChunkOccupancyStore` builds chunk occupancy as background jobs.
- GPU. `GpuOccupancyClipmap` and the "Occupancy upload" pass copy the dirty levels into one raw buffer, and `SkyVisibilityClipmap` drives the clipmap and the upload from `SceneRenderer`.
- Tracing. `Common/SkyVisibility.hlsli` traces four cosine-weighted rays per pixel through the clipmap, and the frame constants carry the clipmap and the frame index.
- Shading. `terrain_ps` scales its ambient term and `water_ps` its sky reflection by the escaped fraction, as Sky visibility describes.
- Setting. `GraphicsSettings.UseSkyVisibility` reaches `EffectSettings.UseSkyVisibility` and the Graphics Settings HUD's "Sky visibility" checkbox.

**Exit.** The cave preset's chamber loses its sky ambient, open ground keeps it, block edits update the darkening within a few frames, both backends agree, and validation stays clean.

**TDD.** `ChunkOccupancyTests` cover the mips and their bit layout. `OccupancyClipmapLayoutTests` cover the level origins, the Y clamp, and the bit index. `OccupancyClipmapTests` cover setting, retaining, and recentering chunks, the level tops, and the dirty levels. `ChunkOccupancyStoreTests` cover the completed builds, the pending count, and failed builds.

**GPU tests, both backends.** `SkyVisibilityTraceTests` cover the trace across levels, the world floor, the escape, and the escaped fraction. `GpuOccupancyClipmapTests` cover the staged levels through the upload pass. `SceneSkyVisibilityTests` cover the cave chamber, open ground, and the roof edit through the whole scene. `CrossBackendEquivalenceTests` cover the darkened cave preset on both backends, and `ScenePostProcessingTests` the "Occupancy upload" pass in the pass order.

**Visual.** Walking from open ground into a cave and under an overhang on both backends, and toggling Sky visibility in the Graphics Settings HUD.

### Later phases

- **P8: Temporal and screen-space.** Velocity and normal-roughness targets, TAAU with render scale, full GTAO, Hi-Z SSR, contact shadows, and physical water.
- **P9: HDR output.** scRGB on Direct3D 12, scRGB or HDR10 on Vulkan, paper-white UI scaling, and the HDR output transform.
- **P10: GPU-driven terrain.** Sections, greedy meshing, packed quads with the vertex-layout amendment, the arena allocator, and Hi-Z plus frustum culling feeding indirect draws with a count buffer.
- **P11: DDGI, froxel volumetrics, and clouds.**
- **P12: Capability-gated extras on measured need.** Inline ray query, mesh shaders, upscalers behind an `IUpscaler` seam, and native Vulkan descriptor heaps.

## Packages

All versions are pinned in `Directory.Packages.props`. The Vortice packages that share a release line use the `VorticeVersion` property.

| Package | Version | Used by | Phase |
|---|---|---|---|
| Vortice.Direct3D12 | 3.8.3 | Rhi.D3D12 | P1 |
| Vortice.DXGI | 3.8.3 | Rhi.D3D12 | P1 |
| Microsoft.Direct3D.D3D12 (Agility SDK) | 1.619.6 | Rhi.D3D12 | P1 |
| Vortice.Vulkan | 3.3.0 | Rhi.Vulkan | P1 |
| Vortice.VulkanMemoryAllocator | 1.8.0 | Rhi.Vulkan | P1 |
| Vortice.Dxc | 3.8.3 | ShaderCompiler | P1 |
| Vortice.Dxc.Native (DXC 1.9.2602.17) | 1.0.5 | ShaderCompiler, referenced directly so the compiler version is pinned | P1 |
| Vortice.SPIRV.Reflect | 1.1.0 | ShaderCompiler | P1 |
| Microsoft.Direct3D.WARP | 1.0.21 | Rendering.TestSupport | P1 |
| Stride.Dependencies.Lavapipe | 2026.5.30 | Rendering.TestSupport | P1 |
| StbImageSharp | 2.30.15 | Rendering | P5 |
| Silk.NET.Windowing, Silk.NET.Input, Silk.NET.Core, Silk.NET.Maths | 2.23.0 | Client | kept |
| ImGui.NET | 1.91.6.1 | Engine, Rendering, Client | kept |
| Microsoft.Extensions.Logging, .Abstractions, .Console | 10.0.10 | all | kept |

The LunarG Vulkan SDK 1.4.363.0 provides `VK_LAYER_KHRONOS_validation` on Windows and is a developer prerequisite, not a package. Vortice.D3D12MemoryAllocator 3.8.3 joins only when transient aliasing is needed.
