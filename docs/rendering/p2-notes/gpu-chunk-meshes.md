# GPU chunk meshes

## Chunk meshes on the RHI

`GpuChunkMeshStore(IGpuDevice, ChunkMeshManager)` in `SharpCraft.Engine.Rendering.Chunks` keeps the opaque mesh of every loaded chunk in GPU buffers. It is the RHI counterpart of `ChunkRenderCache` and the upload half of `RenderableChunk`, which stay with the OpenGL renderer until P4. Transparent (water) meshes are not uploaded until water is ported in P3.

| Type | Role |
|---|---|
| `GpuChunkMesh(Vertices, VertexView, Indices, IndexCount, Origin)` | One chunk's opaque mesh. `Origin` is the chunk's `WorldPosition`. |
| `ChunkUpload(Mesh, Vertices, IndexData)` | A mesh's data staged in the upload ring. `Record(commands)` records the two `CopyBuffer` calls into the mesh's buffers. |
| `ChunkResidency<T>` | Pure bookkeeping of which chunks hold GPU data. `Set` returns the value it replaced, `Remove` returns the removed value, and `Retain(loadedChunks)` removes and returns the values of every chunk not in the list. |
| `ChunkUploadBudget.CountFitting(sizes, budget)` | Pure. Counts the leading queued uploads whose sizes sum to at most the budget, and returns at least one when any are queued. |

**Buffers.** The vertex buffer is `DeviceLocal` with `ShaderResource` and `CopyDest` usage, a stride of 32, and a raw (`ByteAddressBuffer`) view over the whole buffer. `terrain_vs` loads vertex `SV_VertexID` at `VertexView` plus `SV_VertexID * 32` in the pos(3)/uv(2)/normal(3) layout. The index buffer is `DeviceLocal` with `Index` and `CopyDest` usage and is bound as `IndexFormat.UInt32`. Debug names are `Chunk {X},{Z} vertices` and `Chunk {X},{Z} indices`.

**Update.** `Update(loadedChunks)` releases the buffers and view of every chunk that is no longer loaded, drops such chunks from the meshed queue, and enqueues every loaded chunk whose `IsDirty` is set into `ChunkMeshManager`.

**PrepareUploads.** `PrepareUploads()` must run between `BeginFrame` and `EndFrame`, because it allocates from the frame's upload slice. It calls `ChunkMeshManager.Process`, moves every completed chunk into the store's meshed queue, and reads each queued chunk's `OpaqueMesh` under `lock (chunk)`. `ChunkUploadBudget` then picks the leading chunks whose vertex and index bytes fit in 32 MB, half of the 64 MB upload slice, and the rest stay queued for the next frame. A single chunk larger than the budget is still uploaded alone, so the queue always advances. For each picked chunk with a non-empty mesh, the store stages the vertices and indices in 16-byte-aligned upload allocations, creates new buffers and the view, stores the new mesh, and releases the mesh it replaced. An empty mesh removes and releases the chunk's entry. Release is deferred by the device's release queue, so a frame in flight keeps drawing the old buffers.

**Recording.** The frame-start upload pass records every returned `ChunkUpload` before any pass reads the meshes, and owns the barriers from `CopyDest` to `IndexBuffer` and `ShaderResource` reads.

**Counters.** `Meshes` holds every resident `GpuChunkMesh`. `PendingMeshes` is `ChunkMeshManager.ProcessingChunksCount`, which already includes the dirty chunks, plus the meshed chunks waiting for upload. A chunk that finishes meshing after a `PrepareUploads` call is counted again at the next call, because `ChunkMeshManager` does not expose its completed queue.

**Dispose.** `Dispose` releases every buffer and view the store holds.

## GPU tests in the rendering tests

RHI GPU tests in `SharpCraft.Engine.Rendering.Tests` live in the `RhiGpu` folder and join the `rendering-gpu` collection (`RenderingGpuCollection`), which sets `DisableParallelization` and shares one `GpuDeviceFixture`, like `rhi-gpu` in `SharpCraft.Engine.Rhi.Tests`. The `Gpu` folder holds the OpenGL tests of the legacy renderer. The project's `xunit.runner.json` turns on `diagnosticMessages`, so the adapter each backend chose appears in the output. Run them with `dotnet test tests/SharpCraft.Engine.Rendering.Tests --filter "FullyQualifiedName~RhiGpu"`.

| Test class | Proves |
|---|---|
| `GpuChunkMeshStoreTests` | A dirty chunk goes through `Update` and `PrepareUploads`, polled across frames until the background meshing completes, and its recorded uploads leave the vertex and index buffers holding exactly the mesh's floats and indices. After `Update` without the chunk, `Meshes` is empty and validation stays clean across two more frames. |
