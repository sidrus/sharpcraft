# Pipeline library and shader hot reload

These notes fold into the Pipeline caching decision row and the Debug hot reload section of `rendering-architecture.md`.

## Pipeline caching decision

The Pipeline caching row reads as follows. Pipelines are cached by key in `PipelineLibrary`, because hot reload rebuilds them and every pass asks for its pipeline each frame.

## Pipeline library

`PipelineLibrary(IGpuDevice, ShaderLibrary)` in `SharpCraft.Engine.Rendering.Gpu` owns every pipeline the renderer draws with. Keys name manifest entries rather than holding bytecode, so a key stays equal across a shader replacement.

| Key | Pipeline it creates |
|---|---|
| `GraphicsPipelineKey(VertexShader, PixelShader, ColorFormat, Cull, Blend, Depth)` | `GraphicsPipelineDesc` with the two shaders, the single color format, the cull mode, the blend mode, and the optional `DepthTest`. Every P2 pass has one color attachment. The debug name is `vertex + pixel`. |
| `ComputePipelineKey(ComputeShader)` | `ComputePipelineDesc` with the shader. The debug name is the shader name. |

- `Get(key)` creates the pipeline on the first request and returns the cached handle for every equal key afterwards. Keys are records, so equality is by value, and the graphics and compute caches share one dictionary.
- A shader loads from the latest applied replacement when one exists, and from `ShaderLibrary.Load` otherwise.
- `Replace(shaderName, bytecode)` queues bytecode under a lock and is safe from any thread. A second replacement of the same shader before the next apply overwrites the first.
- `ApplyPendingReplacements()` runs on the render thread at a frame boundary. It takes the queued replacements, makes them the shaders' current bytecode, and rebuilds every cached pipeline whose key names a replaced shader. Each rebuilt pipeline is created before the old one is released through `IGpuDevice.Release`, so a creation failure leaves the old pipeline cached and propagates the exception. Pipelines that use no replaced shader keep their handles, and with nothing queued the call does nothing.
- Callers ask for their pipeline every frame instead of holding the handle, so a rebuilt pipeline draws from the next frame on. A frame already recording keeps drawing with the released pipeline, which the release queue destroys after that frame's fence.
- `Dispose` releases every cached pipeline.

## Debug hot reload

The client references `SharpCraft.ShaderCompiler` as an assembly only in the Debug configuration. In every other configuration `SharpCraft.Client.csproj` removes `Shaders/**` from compilation, so Release builds contain neither the reloader, the compiler assembly, nor `dxcompiler`. Debug builds stamp the source root, `src/SharpCraft.Engine.Rendering/Assets/Shaders` as a full path, into the client assembly as the `ShaderSourceRoot` `AssemblyMetadata` item, and `ShaderSourceRoot.Read()` in `SharpCraft.Client.Shaders` returns it.

`ShaderHotReloader(PipelineLibrary, GpuBackend, sourceRoot, ILogger<ShaderHotReloader>)` in `SharpCraft.Client.Shaders` drives reloads.

- `Start()` creates a `FileSystemWatcher` over the source root and its subdirectories for `*.hlsl`, `*.hlsli`, and `shaders.json`, listening to `Changed`, `Created`, and `Renamed`. It then starts one background task that loads the manifest and compiles every entry once to seed a `ShaderDependencyIndex`. Seeding hands no bytecode to the library, because the build already compiled the same sources.
- Watcher events queue the full path on an unbounded channel. The background task reads the queue one batch at a time. It waits 100 ms after the first path so an editor's burst of events for one save lands in one batch, then drains the queue.
- A batch that contains `shaders.json` reloads the manifest and recompiles every entry. Any other batch recompiles the union of `ShaderDependencyIndex.EntriesAffectedBy` over its paths. Names that the current manifest no longer lists are skipped.
- Compiles target only the active backend, DXIL for Direct3D 12 and SPIR-V for Vulkan, through `DxcShaderCompiler` with the source root as the only include directory and Debug settings. Every compile records the entry's source and includes in the index, including a failed one, so editing the file that broke the compile triggers the next attempt.
- A successful compile goes to `PipelineLibrary.Replace` and is logged at Information. A failed compile logs each diagnostic at Error with the entry name, file, line, column, and message, and the previous pipeline stays in use.
- An `IOException` while reading a source, such as an editor still holding the file, is logged at Error and the entry keeps its previous pipeline until the next change. Any other exception in a batch is logged at Error and the reloader keeps running. Watcher errors, including a buffer overflow that drops events, are logged at Error.
- `Dispose` stops the watcher, completes the queue, cancels the background task, and waits for an in-flight compile to finish before returning.

The client calls `ApplyPendingReplacements` once per frame at the frame boundary and constructs the reloader with `ShaderSourceRoot.Read()`.

## Testing

| Test class | Proves |
|---|---|
| `PipelineLibraryCacheTests` | GPU-free, over a substituted `IGpuDevice` and a `ShaderLibrary` in a temporary directory. Equal keys create one pipeline. A pending replacement leaves the cached handle in place until the apply. The apply rebuilds exactly the graphics and compute pipelines that name the replaced shader, from the replacement bytecode, and releases the pipelines it replaced. The latest of two replacements wins. A key first requested after an apply uses the replacement. `Dispose` releases every pipeline. |
| `PipelineLibraryTests` | On both backends, equal keys return the same handle, and an apply with nothing pending keeps the handle. A `fullscreen_vs` and `output_ps` pipeline whose pixel shader is replaced twice by `DefinedColor.hlsl` variants draws each variant's color across the whole target. |

`DefinedColor.hlsl` returns its `FILL_COLOR` define times a `float4` pass constant, and the test pushes one. WARP leaves 4-pixel blocks of the target unwritten for a pixel shader whose output is a compile-time constant, and reading the constant makes it fill every pixel.

The watcher has no automated test. Its logic is the dependency index, and the rest is glue that the Debug and Release builds verify.
