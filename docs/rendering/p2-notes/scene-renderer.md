# RHI scene renderer

These notes cover the P2 scene in `SharpCraft.Engine.Rendering.Frame` and the block atlas upload in `SharpCraft.Engine.Rendering.Textures`. They fold into the Render graph section and the P2 phase of `rendering-architecture.md`.

## Block atlas

`TextureUploader.Upload(commands, image, format)` takes the texture and view format, `Rgba8Unorm` by default, so HUD images upload unchanged.

`GpuBlockAtlas.Upload(commands, device, packedAtlas)` records five uploads into a caller's frame. The albedo layer (`PackedAtlas.Diffuse`) is `Rgba8UnormSrgb`, so sampling decodes it to linear. The normal, ambient occlusion, metallic, and roughness layers are `Rgba8Unorm`. The specular layer is not uploaded, because no P2 shader reads it. `Materials` returns the five views as `TerrainMaterials(Albedo, Normal, AmbientOcclusion, Metallic, Roughness)`. `Release` releases every texture and view through the device's release queue.

The atlas has one mip and terrain samples it through `SamplerPointClamp`, the legacy atlas filtering. Full linear with 16x anisotropic filtering replaces it in P5.

## Frame inputs

| Type | Contents |
|---|---|
| `SceneFrame(Context, Materials, LoadedChunks)` | One frame's `RenderContext` from `RenderContextBuilder`, the atlas views, and the world's loaded chunks. |
| `ScenePass(Graph, Pipelines, FrameConstants, Context)` | What every scene pass reads: the graph, the `PipelineLibrary`, the frame constants allocation, and the render context. |
| `SceneTargets(Color, Depth)` | The `Rgba16Float` scene color and the `D32Float` depth. |
| `TerrainDraw(Targets, Materials, Meshes, Uploads)` | The terrain pass's targets, atlas views, resident chunk meshes, and this frame's uploaded buffers. |
| `OutputDraw(SceneColor, Target, TargetFormat)` | The scene color the output pass reads and the display target it writes. |
| `ChunkUploadBuffers(Vertices, Indices)` | The graph references of one uploaded chunk mesh's buffers. |

`FrameConstantsUpload.Write(device, context)` fills `FrameConstants` in a 256-byte upload allocation aligned to 256. `ViewProjection` is the unjittered `Camera.ViewProjection`, because P2 has no TAA. `SunDirection`, `SunColor`, and `SunIlluminance` come from the pre-exposed sun. A context without a sun gets a straight-down direction, a white color, and 0 lux, which matches the legacy sky's fallback.

## Scene renderer

`SceneRenderer(device, pipelines, chunks)` adds the scene to a frame's graph through `AddPasses(graph, frame, output, outputFormat)`, called between `BeginFrame` and `EndFrame`. The caller imports the output, which is the swapchain image in the game and an offscreen texture in tests, at the camera's screen size. `AddPasses` runs these steps in order.

1. `GpuChunkMeshStore.Update(LoadedChunks)` and `PrepareUploads()`.
2. `FrameConstantsUpload.Write`.
3. The five passes below, in this order. Every drawing pass binds the frame constants with `SetConstantBuffer` after `SetPipeline`.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Chunk upload | Imports every buffer `PrepareUploads` returned, with no access and no stages as the initial state and a null final state, and declares each `CopyDest`. | none | `ChunkUpload.Record` for each upload. |
| Sky | Creates the scene color (`RenderTarget` and `ShaderResource` usage) and the depth (`DepthStencil` usage). `WriteColor` with `Clear` to (0, 0, 0, 1) and `WriteDepth` with `Clear` to 0. | `fullscreen_vs`, `sky_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, GreaterEqual, false)` | One full-screen triangle with `SkyConstants`. |
| Terrain | `ReadBuffer` at `VertexShading` on each uploaded vertex buffer and `ReadIndexBuffer` on each uploaded index buffer, then `WriteColor` and `WriteDepth` with `Load`. | `terrain_vs`, `terrain_ps`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, Greater, true)` | Per visible chunk, `TerrainConstants`, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. |
| Sun | `WriteColor` with `Load` and `ReadDepth`. | `sun_vs`, `sun_ps`, `CullMode.None`, `AlphaBlend`, `DepthTest(D32Float, GreaterEqual, false)` | Six billboard vertices with `SunConstants`, or nothing when `SunDiskConstants.Compute` returns null. |
| Output | `ReadTexture` on the scene color and `WriteColor` on the output with `DontCare`. | `fullscreen_vs`, `output_ps`, the output format, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `OutputConstants`. |

The terrain's buffer reads tie the upload pass to the terrain pass, so the upload pass survives culling whenever it uploads anything, and the compiler places the `CopyDest` to `ShaderResource` and `IndexBuffer` barriers between them. An edited chunk's new buffers are copied and drawn in the same frame, and the replaced buffers stay alive through the release queue until that frame's fence passes. A frame therefore draws either the whole old mesh or the whole new mesh of a chunk. Chunks without an upload this frame are not imported, because their buffers are already in their read state from the frame that uploaded them.

The chunk meshes use the OpenGL winding, counterclockwise on screen for front faces, while the RHI treats clockwise faces as front-facing. The terrain pipeline therefore culls nothing, and depth testing hides the back faces of the closed voxel meshes.

### Pass constants

`SkyConstants` follow `SkyboxRenderer`. `MoonDirection` is the negated sun direction, `MoonColor` is (0.5, 0.6, 1.0), `MoonLuminance` is `Photometry.FullMoonLuminance` and `NightSkyLuminance` is `Photometry.NightSkyLuminance`, both times the pre-exposure. `SunIlluminance` is `DaylightModel.ExtraterrestrialIlluminanceLux` times the pre-exposure, or 0 without a sun. `MieG` is `AtmosphereSettings.MieG` and `Samples` is 16, the legacy `atmosphereSamples` default.

`TerrainConstants` take the chunk's `Origin`, its vertex view, the five atlas views, and the `PbrSettings` toggles and strengths. `MaterialFlags` sets bit 0 for `UseNormalMap`, bit 1 for `UseAoMap`, bit 2 for `UseMetallicMap`, and bit 3 for `UseRoughnessMap`.

`SunDiskConstants.Compute(sun)` returns null exactly where `SunRenderer` returns early: no sun, an illuminance of 0 or less, or a sun more than 0.03 below the horizon in the sine of its elevation. Otherwise `ToSun` is the normalized negated direction, `Elevation` is its Y component, `ElevationFade` rises linearly from 0 at -0.03 to 1 at the horizon, `Luminance` is `Photometry.SunDiskLuminance` of the pre-exposed illuminance capped at `Photometry.HalfPrecisionSceneCeiling`, and `Size` is `100 * tan(SunAngularRadiusRadians)`.

`OutputConstants.Exposure` is `ManualExposure.Compute(Sun.ElevationOf(sunDirection), PreExposure, ExposureSettings.Exposure)`, with the exposure setting as the compensation. `Underwater` is 1 when `IsUnderwater` is set, `Time` is `RenderContext.Time`, and `InverseScreenSize` is the reciprocal of the camera's screen size.

### Visibility

`ChunkVisibility.SelectVisible(meshes, viewProjection)` keeps, in input order, the meshes whose 16 by 256 by 16 box from `Origin` intersects the frustum, through the same `Frustum` test as `ChunkRendererBase`. The terrain pass selects at `Add` time from a snapshot of `GpuChunkMeshStore.Meshes` taken after `PrepareUploads`.

## Testing

`ChunkVisibilityTests` and `SunDiskConstantsTests` cover the pure pieces. `FrameConstantsUpload` and the pass constants other than the sun's are mappers and have no tests of their own.

`SyntheticScene` in the `RhiGpu` folder builds a fixed world from the real `World`, `Chunk`, and `BlockRegistry` types. It holds three by three chunks, a ground layer at Y 0 with a grass top and dirt sides, and five stone pillars. The atlas packs three 4 by 4 textures with `AtlasPacker`. The camera sits at (8, 6, -14) looking at (8, 3.5, 0) with a 70 degree reversed-Z infinite projection, and the sun stands at 45 degrees elevation and 30 degrees azimuth. It renders through `SceneRenderer` into a 160 by 96 `Rgba8Unorm` target. `RenderUntilMeshed` renders frames until two consecutive frames find no dirty chunk and no pending mesh, and returns the second.

| Test class | Proves | Tolerance |
|---|---|---|
| `SunPassTests` | The three legacy cases rendered through `SunGraphPass` into an imported `Rgba16Float` target over a cleared depth, with the legacy camera and `RenderContextBuilder` inputs. The pre-exposed disk luminance at 45 and 90 degrees, the half-precision headroom at 0.5, 5, 15, 20, 30, 45, and 90 degrees, and the solar angular diameter at zenith. | 1% for the luminance, 10% for the diameter |
| `CrossBackendEquivalenceTests` | The synthetic scene on Direct3D 12 and on Vulkan differs by more than 4/255 in some color channel in at most 0.5% of texels. On each backend the top row's mean color is more than 0.1 from the bottom row's, so the image holds both sky and terrain. | 4/255 per channel, 0.5% of texels |
| `BlockEditRemeshTests` | After three stone blocks are set in front of the camera and the chunk is marked dirty, every frame before the chunk's new mesh is resident matches the frame before the edit, the frame whose upload lands changes more than 1% of texels, and the next frame matches it. | 1/255 per channel |

The equivalence tolerance absorbs rasterization and transcendental differences between drivers, and a Y flip, a winding error, or a wrong exposure on one backend moves far more than 0.5% of the texels by more than 4/255. The measured largest difference is 2/255 on hardware devices and on WARP against lavapipe, with no texel beyond 4/255.

The cross-backend test is a fact rather than a theory over `GpuBackend`, because it compares the two backends' images. The sun pass reads depth through `ReadDepth`, so on Vulkan it runs into the read-only depth layout mismatch that the graph executor notes describe, which the validation layer reports on machines with the LunarG SDK.
