# Temporal antialiasing for P4

## New rows for the top Decisions table

| Topic | Decision | Reason |
|---|---|---|
| Antialiasing | Temporal antialiasing is always on in the RHI renderer, and the RHI renderer has no FXAA. | TAA already resolves the edges over frames, so FXAA would only soften the resolved image. The legacy pipeline also skips FXAA whenever TAA is on. |
| TAA history lifetime | `TemporalHistory` owns the two history textures outside the graph, and the graph imports both every frame with fixed states. | The history must outlive the frame, and both textures end every frame in the same read state, so the next frame states their layout without asking the executor. |

## New section

Place this section after the Volumetrics section.

> ## Temporal antialiasing
>
> `TaaGraphPass` in `SharpCraft.Engine.Rendering.Frame` resolves the jittered scene color against a reprojected history into the next history texture. It ports the legacy `TemporalAa` and `taa_resolve.frag`. The scene renders with a projection jittered by `TemporalJitter`, and the resolve reprojects the history through the depth and the previous view-projection, clamps it to the current 3 by 3 neighborhood in YCoCg, and blends it with the current frame. The voxel world is static, so the reprojection needs only the depth and no velocity target. Exposure metering, local exposure, bloom, and the output pass read the resolved texture.
>
> | Decision | Reason |
> |---|---|
> | `TemporalJitter.Apply` subtracts the offset from `M31` and `M32`. | Under the reversed-Z infinite projection clip w is the negated view-space z, so subtracting moves clip x and y by the offset times w and every NDC position by exactly the offset `CalculateOffset` returns. The legacy renderer adds the offset, which moves NDC by the negated offset and samples the same pattern mirrored about the pixel center. |
> | The resolve's constants live in a constant buffer at `b1`. | `TaaConstants` is 156 bytes, and pass constants hold at most 64. |
> | `TemporalHistory.WriteConstants` allocates the resolve's constants. | The execute lambda has no device, and the history already holds the device that owns it, as `ShadowMap.WriteViewConstants` does. |
> | `Add` captures `PreviousViewProjection` and the history's validity into the constants and then advances the history while it declares the pass. The execute lambda only resolves the three views. | The declare lambda runs inside `AddPass` and the execute lambda runs later inside the executor, so the history must already point at the next frame's textures when `Add` returns, while the resolve must still read the state it had before. Every graph the renderer builds executes in the same frame, so the advance always matches a recorded resolve. |
> | The resolve writes its target with `LoadOp.DontCare`, and the target is imported from `Undefined`. | The resolve writes every texel, and the target's previous contents are a history two frames old that nothing reads. |
> | The read history is imported in the resolved read state, or from `Undefined` while the history is invalid. | A valid history ends the previous frame in the resolved read state. An invalid history holds nothing, and the resolve does not read it, so its first barrier discards. |
> | Both imports end in `TextureAccess(PixelShading \| ComputeShading, ShaderResource, ShaderResource)`. | Exposure metering and local exposure read the resolved texture from compute shaders and bloom and the output pass from pixel shaders, and the texture the next frame reads must already be in the state its import names. |
> | `Add` prepares the history at the camera's screen size every frame. A new size releases both textures through the release queue, creates new ones, and invalidates the history. | A history at another size cannot be reprojected texel for texel, and the release queue keeps the old textures alive for the frames still reading them. |
> | The blend weight of the current frame is 0.1. | It is the legacy weight, so the history averages about the last 10 frames. |
>
> ### Jitter
>
> `TemporalJitter` in `SharpCraft.Engine.Rendering.Temporal` is pure.
>
> | Member | Behavior |
> |---|---|
> | `CalculateOffset(frameIndex, width, height)` | Returns the NDC offset `((Halton(s, 2) - 0.5) * 2 / width, (Halton(s, 3) - 0.5) * 2 / height)` with `s = frameIndex % 8 + 1`. Frame 0 gives (0, -1 / (3 * height)), the sequence repeats every 8 frames, and every offset lies within half a pixel of the pixel center. |
> | `Apply(projection, offset)` | Returns the projection with `offset.X` subtracted from `M31` and `offset.Y` from `M32`, which shifts clip x and y by the offset times w. |
>
> ### TemporalHistory
>
> `TemporalHistory(IGpuDevice device)` in `SharpCraft.Engine.Rendering.Temporal` owns the two history textures for the renderer's lifetime.
>
> | Member | Behavior |
> |---|---|
> | `Prepare(size)` | Creates two `Rgba16Float` textures with `RenderTarget` and `ShaderResource` usage at the size, named "TAA history 0" and "TAA history 1", on the first call. A later call at another size releases both through `IGpuDevice.Release`, creates new ones, makes texture 0 the next write target, and invalidates the history. A call at the same size does nothing. |
> | `Desc` | The description both textures were created from. |
> | `ReadTexture`, `WriteTexture` | The texture the next resolve reads and the one it writes. |
> | `PreviousViewProjection` | The jittered view-projection of the frame that wrote `ReadTexture`. |
> | `IsValid` | Whether `ReadTexture` holds a resolved frame. It is false until the first `Advance` and after every size change. |
> | `Advance(viewProjection)` | Swaps the read and write textures, records the view-projection, and marks the history valid. |
> | `WriteConstants(constants)` | Writes `TaaConstants` into a 256-byte-aligned upload allocation of the current frame. |
> | `Dispose()` | Releases both textures through the device's release queue. |
>
> `Desc`, `ReadTexture`, and `WriteTexture` throw `InvalidOperationException` before the first `Prepare`.
>
> ### TAA graph pass
>
> `TaaDraw(SceneColor, SceneDepth, History, ViewProjection)` holds the jittered scene color, the depth, which needs `ShaderResource` usage, the `TemporalHistory`, and the current jittered view-projection. `TaaGraphPass.Add(scene, draw)` returns the `TextureRef` of the texture the resolve writes.
>
> 1. It calls `History.Prepare` with the camera's screen size and inverts `ViewProjection`, throwing `ArgumentException` when the matrix has no inverse.
> 2. It imports `ReadTexture` as "TAA history", from the resolved read state when the history is valid and from `Undefined` otherwise, and `WriteTexture` as "TAA resolved" from `Undefined`. Both end in the resolved read state.
> 3. It adds the pass and then calls `History.Advance(ViewProjection)`.
>
> | Pass | Uses | Pipeline | Draw |
> |---|---|---|---|
> | TAA resolve | `ReadTexture` on the scene color, the depth, and the read history, and `WriteColor` on the write target with `DontCare`. | `fullscreen_vs`, `taa_resolve_ps`, `Rgba16Float`, `CullMode.None`, `Opaque`, no depth | One full-screen triangle with `TaaConstants` bound at `b1` through `SetConstantBuffer`. |
>
> The constants carry the inverse of `ViewProjection`, the previous view-projection and validity from before the advance, the resolved views of the scene color, the history, and the depth, the texel size from the camera's screen size, and a `BlendFactor` of 0.1.
>
> ### Passes/TaaResolve.hlsl
>
> `PSMain` takes `FullscreenVaryings` and `TaaConstants` at `b1` and returns the resolved color with alpha 1.
>
> - It reads the current color at `Uv` and returns it when `HistoryValid` is 0.
> - It raises the depth to at least 1e-4, so a sky texel reconstructs at a large finite distance and reprojects by the camera's rotation alone, reconstructs the world position from `Ndc` and that depth through `InverseViewProjection`, and projects it through `PreviousViewProjection` to a top-left uv with `NdcToScreenUv`.
> - A reprojected uv outside [0, 1] returns the current color.
> - Otherwise it samples the history at the reprojected uv, clamps it in YCoCg to the minimum and maximum of the 3 by 3 neighborhood of current texels, converts it back to RGB, and returns `lerp(history, current, BlendFactor)`.
>
> | Deviation from the GLSL | Reason |
> |---|---|
> | The current color and its neighborhood are read through `SamplerPointClamp` at the pixel center and at whole-texel offsets. | The legacy shader reads its linear-filtered, clamp-to-edge framebuffer at the same positions, which returns the exact texels, so point sampling with clamping gives the same values. |
> | The depth is read through `SamplerPointClamp` and the history through `SamplerLinearClamp`. | They match the legacy nearest depth and linear history filtering. |
> | Every read uses `SampleLevel`. | The early returns put the reads in non-uniform control flow. |
> | The NDC comes from `FullscreenVaryings.Ndc` and the reprojected uv from `NdcToScreenUv`. | The legacy uvs have a bottom-left origin. The helpers use the top-left convention of both backends and address the same texels. |
> | `HistoryValid` is a `uint` compared with 0. | Constant buffers carry no `bool` that both targets lay out the same way. |
>
> ### TAA tests
>
> `TemporalJitterTests` and `TemporalHistoryTests` in `tests/SharpCraft.Engine.Rendering.Tests/Temporal` need no GPU. The jitter tests check frame 0's offset of (0, -1 / (3 * height)), that frame `i + 8` repeats frame `i`, that one cycle gives eight distinct offsets within half a pixel of the center, and that a Faker view-space point in the frustum lands exactly the offset away in NDC under the jittered reversed-Z projection, within 1e-6. The history tests run on a substituted `IGpuDevice` and check that the first `Prepare` creates two distinct textures with no valid history, that `Advance` swaps them and records the view-projection, that `Prepare` at the same size keeps the textures and the history, and that `Prepare` at a new size releases both textures, creates new ones, and invalidates the history.
>
> `TemporalAaTests` in `RhiGpu` run on both backends through `TaaResolveRig`, which renders each frame between `BeginFrame` and `EndFrame` with its own graph and executor run. Each frame clears a depth with `ShaderResource` usage to 0, adds the resolve with an identity view-projection, and copies the resolved texture through `GraphProbe.hlsl`'s `PSSample` into an `Rgba32Float` target for readback.
>
> | Case | Proves | Tolerance |
> |---|---|---|
> | Convergence | After 64 frames of a uniform 16 by 16 current frame at luminance 1, 1000, and 32000, the center texel holds that luminance. | 5% |
> | No valid history | The first frame's resolve of a Faker-sized current frame of Faker half-precision colors equals that frame. | 1e-3 |
> | New size | After 1 to 4 frames at one Faker size, the first frame at a taller size equals its current frame. | 1e-3 |

## Projects

Replace the `SharpCraft.Engine.Rendering` row's "Holds" cell, quoted here,

> The render graph (`Graph/`), the scene passes (`Frame/`), the pipeline and shader libraries, shader struct mirrors, and ImGui renderer (`Gpu/`), chunk mesh upload (`Chunks/`), the block atlas (`Textures/`), the shadow map and cascade math (`Shadows/`), the light clusters and photometry (`Lighting/`), the IBL bake (`IBL/`), static meshes (`Meshes/`), and the HLSL sources under `Assets/Shaders/`. It never references a backend project.

with

> The render graph (`Graph/`), the scene passes (`Frame/`), the pipeline and shader libraries, shader struct mirrors, and ImGui renderer (`Gpu/`), chunk mesh upload (`Chunks/`), the block atlas (`Textures/`), the shadow map and cascade math (`Shadows/`), the light clusters and photometry (`Lighting/`), the IBL bake (`IBL/`), the TAA jitter and history (`Temporal/`), static meshes (`Meshes/`), and the HLSL sources under `Assets/Shaders/`. It never references a backend project.

In the test projects list, replace

> and IBL (`IBL/`) tests,

with

> IBL (`IBL/`), and temporal antialiasing (`Temporal/`) tests,

## Shader toolchain

Add this row to the manifest table, after the `copy_ps` row.

| Name | Source | Entry | Stage |
|---|---|---|---|
| `taa_resolve_ps` | `Passes/TaaResolve.hlsl` | `PSMain` | Pixel |

Replace

> `sky_ps`, `output_ps`, and `copy_ps` run on `fullscreen_vs`.

with

> `sky_ps`, `output_ps`, `copy_ps`, and `taa_resolve_ps` run on `fullscreen_vs`.

Replace

> `Shadow.hlsl` binds `ShadowViewConstants` and `cluster_cull_cs` binds `ClusterCullConstants` at `b1` instead.

with

> `Shadow.hlsl` binds `ShadowViewConstants`, `cluster_cull_cs` binds `ClusterCullConstants`, and `taa_resolve_ps` binds `TaaConstants` at `b1` instead.

In Shared structs, add this after the `CopyConstants` table.

> `TaaConstants`, 156 bytes, the constant buffer of `taa_resolve_ps` at `b1`, written into a 256-byte-aligned upload allocation. `InverseViewProjection` inverts the current jittered view-projection, and `PreviousViewProjection` is the jittered view-projection of the frame that wrote the history.
>
> | Offset | Member | Type |
> |---|---|---|
> | 0 | `InverseViewProjection` | `float4x4` |
> | 64 | `PreviousViewProjection` | `float4x4` |
> | 128 | `CurrentIndex` | `uint` |
> | 132 | `HistoryIndex` | `uint` |
> | 136 | `DepthIndex` | `uint` |
> | 140 | `HistoryValid` | `uint` |
> | 144 | `TexelSize` | `float2` |
> | 152 | `BlendFactor` | `float` |

In Passes, add this bullet after the `water_vs` bullet.

> - `taa_resolve_ps` resolves the jittered scene color against the reprojected history, as Temporal antialiasing describes.

## GPU testing

Add this row to the feature test class table.

| Test classes | Section |
|---|---|
| `TemporalAaTests` | TAA tests |

In the list of GPU-free tests, replace

> `IblBakeScheduleTests`, `IblBakeInputsTests`,

with

> `IblBakeScheduleTests`, `IblBakeInputsTests`, `TemporalJitterTests`, `TemporalHistoryTests`,
