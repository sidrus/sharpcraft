# Client RHI wiring

These notes cover `RhiGameRenderer`, `SwapchainImageStates`, `GameRenderContextBuilder`, and `RhiBlockContent` in `SharpCraft.Client.Rendering`. They replace the `RhiGameRenderer` paragraphs of the Game renderer seam section of `rendering-architecture.md` and fold into it.

## Render context

`GameRenderContextBuilder(World, ISharpCraftSdk)` builds a frame's `RenderContext` for both renderers. `Build(GameFrame, screenSize)` takes the camera position from `FirstPersonCamera.GetInterpolatedPosition` at the frame's alpha, or `ICamera.Position` for any other camera. The camera is underwater when the block containing that position is a fluid. The fog color is the underwater tint (0, 0.4, 0.8) or the sky tint (0.53, 0.81, 0.92) times the luminance of a white Lambertian surface under `DaylightModel.HorizontalIlluminance` at the sun's elevation. The view distance is `World.Size * World.ChunkSize`. The screen size sets the camera's screen width and height and the projection's aspect ratio. The atmosphere is the default (1, 1, 1, 0.8).

`LegacyGlGameRenderer` passes the window size and replaces the atmosphere with the scales of its `PostProcessingRenderer`, which `AtmosphereControlHud` edits. `RhiGameRenderer` passes the framebuffer size and keeps the default atmosphere.

## Swapchain image states

`SwapchainImageStates.ResolveInitialState(image)` returns the state a frame imports its acquired swapchain image in, and records the image as used. The first use of an image starts in `Undefined`, so the compiler discards its contents. Every later use starts in `Present`. Both states synchronize at `BarrierSync.RenderTarget` with no access, which falls inside the scope of Vulkan's image-acquired semaphore wait, so the first barrier waits for the presentation engine to release the image. Every import ends in `SwapchainImageStates.Presented`, `Present` with no stages and no access, so the compiler's final barrier hands the image to presentation.

## Load

`RhiGameRenderer.Load` runs in this order.

1. Create the swapchain from the framebuffer size and `GraphicsSettings.VSync`.
2. Create a `ShaderLibrary` over the client's compiled `Shaders` directory, create and select the ImGui context with the default font, build `ImGuiRenderer` over the swapchain format, and subscribe `ImGuiInputBridge`.
3. Start the Steam avatar load through `AvatarLoader` over `RhiGuiTextureStore`.
4. Pack the registered block textures with `AtlasPacker` and upload the block content in a frame of its own. An empty texture registry throws `InvalidOperationException`, because the scene cannot draw terrain without an atlas.
5. Create the `PipelineLibrary` over the same `ShaderLibrary`, the `ChunkMeshManager`, the `GpuChunkMeshStore`, the `SceneRenderer`, and the `RenderGraphExecutor`.
6. Register `GpuTimingsHud` over the executor's `LastTimings`.
7. In Debug, create `ShaderHotReloader` for the device's backend with `ShaderSourceRoot.Read()` and start it.

## Block content

`RhiBlockContent(Uvs, Atlas, HotbarTexture)` holds the resources derived from the registered block textures. `Uvs` is a `BlockAtlas` over the `PackedAtlas`, `Atlas` is the `GpuBlockAtlas` the terrain samples, and `HotbarTexture` is the atlas albedo uploaded through `RhiGuiTextureStore` as an `Rgba8Unorm` GUI texture. Both textures upload in one frame of their own, and the renderer then registers a `HotbarHud` over the packed atlas and the GUI texture, which replaces the previous one by name.

The `ChunkMeshManager`'s UV resolver reads `Uvs` from the current content on every call. The renderer swaps the whole record in one reference assignment, so a content reload changes the UVs that later meshing uses without recreating the manager, and a meshing thread never sees a half-swapped atlas.

`ReloadContent` repacks and uploads new content, releases the previous `GpuBlockAtlas` and GUI texture through the device's release queue, and swaps the record. With an empty texture registry it keeps the current content. `Game` re-marks every chunk after a reload, so the next frames remesh against the new UVs.

## Frame order

`RhiGameRenderer.Render` skips the frame while the framebuffer has a zero width or height. Otherwise it runs in this order.

1. Set `ISwapchain.VSync` from `GraphicsSettings.VSync`.
2. Call `PipelineLibrary.ApplyPendingReplacements`, which swaps in the shaders the Debug hot reloader compiled since the last frame and does nothing when none are pending.
3. `BeginFrame`, then the pending avatar upload and `ImGuiRenderer.PrepareFrame`.
4. `AcquireNextImage`.
5. Build a new `RenderGraph` and import the swapchain image as "Swapchain" with the swapchain's size and format, `RenderTarget` usage, the initial state from `SwapchainImageStates`, and the final state `Present`.
6. Build the render context through `GameRenderContextBuilder` at the framebuffer size.
7. `SceneRenderer.AddPasses` with the context, the atlas materials, the world's loaded chunks, and the swapchain image as the output in the swapchain format. This adds the chunk upload, sky, terrain, sun, and output passes.
8. `ImGuiInputBridge.PrepareFrame`, `ImGui.NewFrame`, `HudManager.Draw`, and `ImGui.Render`. The HUD context carries the chunk mesh manager as `MeshManager` and the avatar, and no `PostProcessing`.
9. Add the "ImGui" pass, which writes the swapchain image with `LoadOp.Load` and records `ImGuiRenderer.Render` with the frame's draw data.
10. `RenderGraphExecutor.Execute`, `EndFrame`, and `Present`.

The ImGui pass writes the imported swapchain image, so it always survives culling and draws over the output pass's tone-mapped scene. The compiler emits the render-target barrier between the two writes and the final barrier to `Present`.

`PendingChunkMeshes` is `GpuChunkMeshStore.PendingMeshes`. `PlaceTorch` does nothing, because the torch model draw folds into the opaque pass in P3. `Game` still registers torch lights.

## Resize

`Resize` passes the size to `ISwapchain.Resize`. The swapchain image import takes the swapchain's size after `AcquireNextImage`, and the scene's transient color and depth targets take the camera's screen size. A new size changes their descriptors, so the transient pool creates targets at the new size and destroys the old ones after three idle frames.

## Dispose

`Dispose` stops the Debug hot reloader first, so no compile hands bytecode to the library afterwards, then waits for the device to idle. It then disposes the executor with its pooled transients, the chunk store, the block content's atlas and GUI texture, the pipeline library, the avatar, the ImGui renderer and input bridge, the ImGui context, the swapchain, and the device. Every release before the device's disposal goes through the release queue.

## Testing

| Test class | Proves |
|---|---|
| `SwapchainImageStatesTests` | An image's first use starts in `Undefined`, a later use starts in `Present`, and the first use of another image starts in `Undefined`, all at `BarrierSync.RenderTarget` with no access. |
| `GameRenderContextBuilderTests` | A camera inside a fluid block gets the underwater fog range. The screen size sets the camera's screen width and height and selects the projection the camera returns for that aspect ratio. A first-person camera sits at its interpolated position. |

The renderer itself is glue, verified by the Debug and Release builds and by the scene GPU tests over `SceneRenderer`.

## In-game checks

Brandon runs each check under `--renderer legacy-gl`, `--renderer d3d12`, and `--renderer vulkan`.

- The first lit frame matches across the three renderers side by side: sky color and gradient, sun disk, terrain lighting, and exposure at a few times of day.
- Placing and breaking blocks remeshes the chunk with no frame of stale geometry on both RHI backends.
- In a Debug build, editing and saving a shader under `src/SharpCraft.Engine.Rendering/Assets/Shaders`, such as a color change in `Passes/Output.hlsl`, changes the image within a second on Direct3D 12 and on Vulkan. A syntax error logs the compile error and keeps the previous image, and fixing it reloads.
- The GPU Timings window lists the Sky, Terrain, Sun, Output, and ImGui passes with plausible milliseconds and a total, plus Chunk upload in frames that upload meshes, such as right after a block edit.
- Resizing the window keeps the scene filling it at the new size with no stretching.
- Minimizing and restoring the window pauses and resumes rendering without errors.
- Toggling VSync in the graphics settings changes the frame rate between the refresh rate and unlimited.
- Validation output stays clean during all of the above in a Debug build.
