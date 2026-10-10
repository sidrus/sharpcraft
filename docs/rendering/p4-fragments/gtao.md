# GTAO and depth prepass for P4

## New rows for the top Decisions table

| Topic | Decision | Reason |
|---|---|---|
| Depth prepass | The depth prepass draws the frustum-visible opaque chunk meshes with `shadow_vs` and `shadow_ps` into a transient `D32Float` texture of its own, binding a `ShadowViewConstants` allocation that holds the camera's view-projection. Its pipeline does not clamp depth. | The caster shaders already pull the position from the chunk vertex and write depth only, so a second position-only shader would duplicate them. The camera's near plane must clip geometry, where clamping would write geometry in front of it at depth 1. |

## New section, after the Water section

## Ambient occlusion

`GtaoGraphPass` in `SharpCraft.Engine.Rendering.Frame` computes screen-space ambient occlusion from the depth that `DepthPrepassGraphPass` renders, into a one-channel texture that the ambient term multiplies by. It ports the legacy `DepthPrepassPass`, `GtaoPass`, `GtaoRenderer`, and `gtao.frag`.

The top Decisions table holds the depth prepass's shaders and depth state.

| Decision | Reason |
|---|---|
| The prepass renders into its own "Prepass depth" rather than reusing the scene depth. | The forward pass multiplies the occlusion into its ambient term, so GTAO runs before the terrain pass that writes the scene depth. |
| The prepass culls the meshes with `ChunkVisibility.SelectVisible` under the camera's `ViewProjection`. | A mesh outside the frustum writes no texel of a screen-sized target. |
| The caller writes the prepass's `ShadowViewConstants` and passes the allocation in `DepthPrepassDraw.ViewConstants`. | The execute lambda has no device, and `ShadowMap.WriteViewConstants` belongs to the cascade array. |
| `gtao_ps` reconstructs view-space positions through `FrameConstants.InverseViewProjection` followed by `FrameConstants.View`. | The pass constants already use 32 of the 64 push constant bytes, so they have no room for an inverse projection, and the frame constants carry both matrices. |
| `gtao_ps` reads depth through `SamplerPointClamp` with `SampleLevel`. | The legacy depth texture uses nearest filtering and clamps to the edge, so the neighbor and sample reads at the border return the edge texel as before, and `SampleLevel` is required inside the sample loop's non-uniform control flow. |
| `FrameJitter` is `(FrameIndex % 8) / 8`, as `GtaoRenderer` computes it. | It keeps parity with the legacy renderer. A jitter of a whole eighth of a turn maps the eight evenly spaced directions onto each other, so every frame samples the same directions, which full GTAO in P8 replaces. |
| The AO texture is a transient `R16Float` render target. | It holds one value in [0, 1], the legacy `R16f` target. |

| Type | Contents |
|---|---|
| `DepthPrepassDraw(Meshes, Uploads, ViewConstants)` | Every resident opaque `GpuChunkMesh`, this frame's `ChunkUploadBuffers`, and the `ShadowViewConstants` allocation holding the camera's view-projection. |
| `GtaoDraw(Depth, FrameIndex)` | The prepass depth and the frame counter that sets `FrameJitter`. |

### Passes/Gtao.hlsl

`PSMain` takes `FullscreenVaryings` on `fullscreen_vs`, binds `GtaoConstants` as its pass constants and `FrameConstants` at `b1`, and returns one float.

- A depth of 0 or less is the sky and returns exactly 1.
- The view position of a uv is `mul(float4(ScreenUvToNdc(uv), depth, 1), InverseViewProjection)`, divided by w and multiplied by `View`.
- The geometric normal is the cross product of one difference per axis, each taken toward the neighbor whose view Z is nearer the center's, and it is flipped to face the camera.
- The screen radius is `Radius * 0.5 * ProjectionScale / max(-z, 1e-3)`, capped at 0.08 of the screen uv on each axis.
- The rotation is `(GtaoHash(SV_Position.xy) + FrameJitter) * TWO_PI`, where `GtaoHash` is the legacy `hash`.
- Each of 8 directions takes 4 steps at `(s + 1) / 4` of the screen radius. A step outside [0, 1] in uv, on the sky, or within 1e-4 of the center adds nothing. Every other step adds `saturate(1 - distance / Radius)` times `max(dot(normal, direction), 0)`.
- The result is `saturate(1 - occlusion / 32 * Intensity)`.

| Deviation from the GLSL | Reason |
|---|---|
| The view position goes through `InverseViewProjection` and `View` instead of `invProjection`. | The push constants have no room for an inverse projection, as the decisions above describe. The result is the same view position. |
| The uvs have a top-left origin, so the second neighbor on the Y axis is the row below. | The normal's sign flips with the axis, and the camera-facing flip restores it, so the normal is unchanged. |
| The hash reads `SV_Position.xy` with a top-left origin. | The rotation pattern is mirrored vertically against the legacy one and has the same statistics. |
| The positions come from the unjittered `ViewProjection` in the frame constants, where the legacy pass uses the jittered projection. | The RHI renderer has no TAA jitter yet. |
| The pass constants carry `DepthIndex`, and the texel size comes from the camera's screen size. | The bindless model replaces the `depthTexture` sampler uniform. |

### Graph passes

`DepthPrepassGraphPass.Add(scene, draw)` returns the prepass depth, and `GtaoGraphPass.Add(scene, draw)` returns the ambient occlusion.

| Pass | Uses | Pipeline | Draw |
|---|---|---|---|
| Depth prepass | Creates "Prepass depth", a `D32Float` texture at the camera's screen size with `DepthStencil` and `ShaderResource` usage. `ReadBuffer` at `VertexShading` on every uploaded vertex buffer, `ReadIndexBuffer` on every uploaded index buffer, and `WriteDepth` with `Clear` to 0. | `shadow_vs`, `shadow_ps`, `Format.Unknown`, `CullMode.None`, `Opaque`, `DepthTest(D32Float, Greater, true)` | `ViewConstants` bound with `SetConstantBuffer`, then per visible mesh `ShadowCasterConstants`, `SetIndexBuffer` with `UInt32`, and `DrawIndexed`. |
| GTAO | Creates "Ambient occlusion", an `R16Float` texture at the camera's screen size with `RenderTarget` and `ShaderResource` usage. `ReadTexture` on the prepass depth and `WriteColor` on the occlusion with `DontCare`. | `fullscreen_vs`, `gtao_ps`, `R16Float`, `CullMode.None`, `Opaque`, no depth | The frame constants at `b1` and one full-screen triangle with `GtaoConstants`, where `Radius` and `Intensity` are `Effects.SsaoRadius` and `Effects.SsaoIntensity` and `ProjectionScale` is the camera projection's `M11` and `M22`. |

### Ambient occlusion tests

`GtaoScene` in `RhiGpu` uploads a 32 by 32 meter ground quad at Y 0 centered on the origin and a unit block standing on it over the origin as two chunk meshes through `ChunkUpload` and `ChunkUploadGraphPass`. The camera sits at (0, 6, 14) looking at the origin with a 70 degree reversed-Z infinite projection at 320 by 180, and the context takes the default `GraphicsSettings`, an SSAO radius of 1.5 and an intensity of 2.5. `Render(frameIndex)` adds the depth prepass and GTAO, copies both textures through `GraphProbe.hlsl`'s `PSSample` into `Rgba32Float` targets, and reads them back as a `GtaoFrame(Depth, Occlusion)`.

`GtaoTests` run on both backends with a Faker frame index.

| Case | Proves | Tolerance |
|---|---|---|
| Ground depth | The prepass depth at the texel of a Faker ground point between the camera and the block equals the depth of the point where that texel's center ray meets the ground. | 1e-4 |
| Sky depth | Every texel of the top row, which shows the sky, holds the cleared 0. | exact |
| Sky occlusion | Every texel whose depth is 0 holds exactly 1. | exact |
| Open ground | Ground at a Faker point 3 to 5 meters to the side of the block reads at least 0.95. It reads about 0.98 on the hardware devices. | none |
| Block base | The mean occlusion of the ground texels along the block's front face, at a Faker gap of 0.02 to 0.1 meters, is below 0.9. It reads about 0.83 on the hardware devices. | none |

## Changes to existing text

### Shader toolchain, Source layout

Add this row to the manifest table after the `copy_ps` row.

> \| `gtao_ps` \| `Passes/Gtao.hlsl` \| `PSMain` \| Pixel \|

Replace

> `sky_ps`, `output_ps`, and `copy_ps` run on `fullscreen_vs`. Every pass that reads the frame declares `CONSTANT_BUFFER(FrameConstants, g_Frame)` at `b1` and its own `PASS_CONSTANTS` at `b0`, which are the sky, sun, terrain, static mesh, and water shaders.

with

> `sky_ps`, `output_ps`, `copy_ps`, and `gtao_ps` run on `fullscreen_vs`. Every pass that reads the frame declares `CONSTANT_BUFFER(FrameConstants, g_Frame)` at `b1` and its own `PASS_CONSTANTS` at `b0`, which are the sky, sun, terrain, static mesh, water, and GTAO shaders.

### Shader toolchain, Shared structs

Add after the `CopyConstants` table.

> `GtaoConstants`, 32 bytes, pass constants of `gtao_ps`. `ProjectionScale` holds the projection's `M11` and `M22`, and `TexelSize` is the reciprocal of the screen size.
>
> \| Offset \| Member \| Type \|
> \|---\|---\|---\|
> \| 0 \| `DepthIndex` \| `uint` \|
> \| 4 \| `Radius` \| `float` \|
> \| 8 \| `Intensity` \| `float` \|
> \| 12 \| `FrameJitter` \| `float` \|
> \| 16 \| `ProjectionScale` \| `float2` \|
> \| 24 \| `TexelSize` \| `float2` \|

### Shader toolchain, Passes

Add this bullet after the `water_vs` and `water_ps` bullet.

> - `gtao_ps` computes the ambient occlusion from the prepass depth, as Ambient occlusion describes.

Replace the deviation row

> \| Terrain has no contact shadows and no GTAO. \| Contact shadows arrive with the screen-space passes in P8 and GTAO in P4, and neither has a pass to read from yet. \|

with

> \| Terrain has no contact shadows and does not read the ambient occlusion. \| Contact shadows arrive with the screen-space passes in P8, and `SceneRenderer` does not add the depth prepass or the GTAO pass. \|

### Scene renderer

Add these rows to the type table after the `WaterDraw` row.

> \| `DepthPrepassDraw(Meshes, Uploads, ViewConstants)` \| The depth prepass's inputs, described in Ambient occlusion. \|
> \| `GtaoDraw(Depth, FrameIndex)` \| The GTAO pass's inputs, described in Ambient occlusion. \|

### GPU testing, Renderer GPU tests

Add this row to the table of feature GPU test classes after the `WaterPassTests` row.

> \| `GtaoTests` \| Ambient occlusion tests \|
