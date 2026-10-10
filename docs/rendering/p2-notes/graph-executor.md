# Render graph executor and transient pool

These notes cover `TransientPool` and `RenderGraphExecutor` in `SharpCraft.Engine.Rendering.Graph`. They fold into the Execute section of `rendering-architecture.md`.

## Transient pool

`TransientPool<TDesc, TResource>(create, destroy, maxIdleFrames)` is pure and owns no GPU code. `Acquire(desc)` returns an idle resource whose descriptor is equal under default equality, or calls `create`. A resource acquired in a frame is in use until the next `BeginFrame`, so two acquires of one descriptor in one frame return two resources. `BeginFrame` returns the previous frame's resources to idle and calls `destroy` on every idle resource last acquired more than `maxIdleFrames` frames before the frame it starts. A resource therefore survives `maxIdleFrames` unused frames and is destroyed at the start of the next one. `DestroyAll` destroys every idle and in-use resource and empties the pool, so a second call destroys nothing.

## Executor

`RenderGraphExecutor(IGpuDevice device)` keeps one pool of textures and one of buffers, each with three idle frames. The pool key is `TransientKey<TDesc>(Name, Desc)`, so a reused resource always carries the debug name it was created with. `Execute(graph, commands)` runs once per device frame, between `BeginFrame` and `EndFrame`, and advances the executor's own frame count.

1. It compiles `graph.Describe()` with `RenderGraphCompiler.Compile`.
2. It throws `NotSupportedException` when any surviving pass attaches a color mip other than 0, because `ColorAttachment` has no mip. Mip-chain attachments arrive with bloom in P4. The check runs before any resource is acquired or command recorded.
3. It starts a frame on both pools, which destroys transients idle for more than three frames through `IGpuDevice.Release`.
4. It fills a `GraphResourceTable` with every import's handle and with a pooled resource for every transient in `TransientTextures` and `TransientBuffers`. A texture created by the pool gets its descriptor and name.
5. Each texture that any pass of the description uses in the `ShaderResource` layout, which is a `ReadTexture` use, gets a whole-texture shader resource view over every mip in the texture's format. Transient views are cached per `TextureHandle` and released with their texture when the pool destroys it. Import views are cached per `TextureHandle` and released once that handle has gone more than three executions without being imported.
6. For each compiled pass, it records one `ICommandList.Barrier` call for the pass's batch, skipped when the batch is empty, then `BeginEvent` with the pass name. A pass with attachments opens `BeginRendering` with a `ColorAttachment` per compiled color and a `DepthAttachment` for the compiled depth, all with `StoreOp.Store` and their load operations and clear values, over the render area from `(0, 0)` at `PassAttachments.Size`. The execute lambda then runs with a `PassContext` over the command list and the table, followed by `EndRendering` for a graphics pass and `EndEvent`.
7. After the last pass it records the final barriers in one more `Barrier` call.
8. It records the end state of every import listed in `TextureEndStates` and `BufferEndStates`, keyed by the imported handle.

`EndState(TextureHandle)` and `EndState(BufferHandle)` return the state the last `Execute` left an import with a null final state in, and null for any other handle. Each `Execute` replaces the whole set. Callers pass `EndState(handle)` as the next frame's initial state for history and other persistent resources.

`Dispose` destroys every pooled transient with its cached view and releases every cached import view. Releases go through the device's release queue, so disposing while a frame is in flight is safe.

## Testing

`TransientPoolTests` cover reuse in the next frame, distinct resources within a frame, a new resource for a different descriptor, reuse after exactly `maxIdleFrames` idle frames, destruction after one more, and a single destruction per resource from `DestroyAll`. `RenderGraphExecutorAttachmentTests` covers the mip check with a substituted device and `NullCommandList`, a no-op command list, because NSubstitute cannot proxy the span parameters of `ICommandList.Barrier`.

`GraphProbe.hlsl` draws a full-screen triangle at the depth in its pass constants. `PSFill` writes the constant color and `PSSample` loads the texture at the bindless index in its constants at the pixel position. `GraphProbeConstants` mirrors the constants.

| `RenderGraphExecutorTests` test | Proves |
|---|---|
| `Execute_WhenAPassSamplesATransientAnEarlierPassCleared_ShouldDrawTheClearColor` | A transient `Rgba16Float` texture cleared to a random color in one pass and sampled into an imported target by the next reads back that color within 1e-3. |
| `Execute_WhenAPassIsCulled_ShouldRunOnlyTheSurvivingPassOncePerExecution` | Over several frames a culled pass's lambda never runs and the surviving pass's lambda runs once per `Execute`. |
| `Execute_WhenConsecutiveFramesDeclareTheSameTransient_ShouldKeepItsTexture` | A transient with the same name and descriptor resolves to the same `TextureHandle` in consecutive frames. |
| `EndState_WhenAnImportHasNoFinalState_ShouldSeedTheNextFrame` | An import written as a render target with a null final state reports the render-target state, and importing it with that state the next frame samples the written color. |
| `Execute_WhenAPassTestsAgainstDepthAnEarlierPassWrote_ShouldKeepTheNearerColor` | A pass that clears and writes a transient depth texture and a later pass that reads it with `ReadDepth` and a non-writing `Greater` test leave the nearer quad's color. |

## Read-only depth on Vulkan

`ReadDepth` moves the texture into `DepthStencilRead`, but `DepthAttachment` has no read-only flag, so the Vulkan backend's `BeginRendering` declares the attachment in `DEPTH_ATTACHMENT_OPTIMAL` while the image is in `DEPTH_READ_ONLY_OPTIMAL`. The Khronos validation layer reports that mismatch. The depth GPU test passes on both backends and is validation-clean on Direct3D 12, but it runs unvalidated on Vulkan on machines without the LunarG SDK. The fix belongs to the RHI: `DepthAttachment` gains a read-only flag, which Vulkan maps to `DEPTH_READ_ONLY_OPTIMAL` and Direct3D 12 to a DSV with `D3D12_DSV_FLAG_READ_ONLY_DEPTH`, and the executor passes `GraphDepthAttachment.ReadOnly` through.
