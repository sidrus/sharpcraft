# Rendering Architecture

SharpCraft renders through one backend-neutral render hardware interface (RHI) with two implementations. Direct3D 12 is the primary backend on Windows. Vulkan is the permanent fallback on Windows and the only backend on Linux and Steam Deck. Both backends consume the same HLSL source, compiled by DXC to DXIL for Direct3D 12 and to SPIR-V for Vulkan.

The legacy OpenGL renderer (`DefaultRenderPipeline`, the raw-GL renderers, GLSL, `ShaderPreprocessor`, `RenderTargets`) stays the default until both RHI backends reach parity at the end of P4. It receives no new features. At the end of P4 it is deleted along with every OpenGL package and test fixture.

## Decisions

| Topic | Decision | Reason |
|---|---|---|
| Backends | Direct3D 12 primary on Windows, Vulkan fallback everywhere and sole backend on Linux. | Both are explicit APIs with the same execution model, so one RHI shape fits both without emulation. |
| OpenGL | Retired after P4 parity. | A GL backend would force the RHI down to GL's binding and barrier model and block bindless. |
| Vulkan binding library | Vortice.Vulkan, not Silk.NET.Vulkan. | Current Vulkan 1.4 headers, and VMA plus SPIRV-Reflect bindings versioned together by the same maintainer as the Direct3D 12 bindings. Silk.NET.Vulkan 2.23.0 is on the maintenance 2.x line and has no VMA binding. |
| Vulkan baseline | Vulkan 1.3 with dynamic rendering, synchronization2, descriptor indexing, timeline semaphores, scalar block layout, and `VK_EXT_mutable_descriptor_type`. | This is the minimum that runs the one-heap bindless model from unmodified HLSL. |
| Direct3D 12 baseline | Shader Model 6.6, resource binding tier 3, enhanced barriers, through the Agility SDK runtime. | SM 6.6 `ResourceDescriptorHeap` is the bindless model, and enhanced barriers map 1:1 onto Vulkan synchronization2. |
| Agility SDK | Always shipped, loaded through `ID3D12SDKConfiguration1.CreateDeviceFactory`. | The .NET apphost cannot export `D3D12SDKVersion`. The device factory path needs no export and no Developer Mode, and it pins the runtime and debug layer independently of Windows Update. |
| Bindless on Vulkan | DXC's emulated descriptor heap over `VK_EXT_mutable_descriptor_type`. | Keeps `ResourceDescriptorHeap[i]` as the single shader idiom on both backends with one index space. Explicit `[[vk::binding]]` arrays per type would fork the shader source or the index space. |
| Shader compiler | DXC through Vortice.Dxc with Vortice.Dxc.Native, one package graph for the offline build and Debug hot reload. | Ships `dxcompiler` for win-x64 and linux-x64 in the standard `runtimes/` layout. Microsoft.Direct3D.DXC is Windows-only native layout that needs manual copying. |
| Shader language | HLSL 2021, Shader Model 6.6. Slang is a future option only. | DXC emits both targets from one source today. |
| Render graph | Lambda-based `AddPass(name, declare, execute)` with a pure compile step. No pass class hierarchy. | Barriers are derived in one tested place instead of hand-placed per pass. |
| Texture filtering | Full linear with 16x anisotropic filtering for block materials, from P5. | Brandon's call. |
| HDR | HDR output (P9) comes before GPU-driven terrain (P10). | Brandon has an HDR monitor. |
| GPU tests | Every GPU test runs on both backends. Hardware devices by default, WARP and lavapipe as software devices. | Proves backend equivalence continuously and runs on machines without a GPU. |
| Frames in flight | Two frames in flight, three swapchain buffers. | Lowest latency that keeps the GPU fed. |
| Device loss | Logged and the game exits. No recovery. | No current requirement for recovery. |
| RHI namespace | Every RHI type lives in `SharpCraft.Engine.Rhi` in the project root. The RHI defines its own `Rectangle` and `Extent2D`. | The contract carries no Silk.NET, `System.Drawing`, or native type, so backends and tests depend on nothing but the RHI. |
| Descriptor scope | Descriptors carry only the fields P1 uses. `TextureDimension`, `DepthOrLayers`, primitive topology, depth state, and a full blend description join in the phase that first needs them. An enum with one member is not created. | YAGNI. A one-member enum carries no information. |
| Pipeline caching | Pipelines are not cached. A cache keyed by descriptor equality arrives with hot reload. | Nothing creates a pipeline twice until hot reload does. |
| Timestamps | `WriteTimestamp` joins `ICommandList` in P2 with the GPU timing overlay. | P1 has no consumer for timestamps. |
| Readback | Readback goes through `MemoryKind.Readback` buffers, `CopyTextureToBuffer`, and the persistent span from `MapBuffer`. | One path serves GPU tests and later CPU-side queries, with no staging API. |
| Copy row pitch | Every buffer-to-texture and texture-to-buffer copy lays rows out at `TextureCopy.RowPitch`, the row bytes rounded up to 256. | Direct3D 12 requires 256-byte row alignment. Vulkan accepts it, so one layout serves both backends and the readback helpers. |
| Device creation | Each backend exposes `static Create(GpuDeviceOptions options, ILoggerFactory loggerFactory)` on its device class. `GpuDeviceOptions` carries the adapter kind, the validation switch, and the optional presentation surface. | The composition root and the GPU test fixture create devices the same way, and the RHI stays free of logging types. |
| lavapipe packaging | `Stride.Dependencies.Lavapipe` is referenced with `ExcludeAssets="all"` and `GeneratePathProperty`. `SharpCraft.Rendering.TestSupport` copies the `win-x64` and `linux-x64` natives to `runtimes/<rid>/native/` in the output. | The package's `linux-x64-nodmabuf` folder makes NuGet asset resolution raise NETSDK1206, which fails the build under `TreatWarningsAsErrors`. |

## Projects

References point downward only.

| Project | References | Packages | Holds |
|---|---|---|---|
| `SharpCraft.Sdk` | none | StbImageSharp until P5 | The modding contract. |
| `SharpCraft.Engine` | Sdk | ImGui.NET, Microsoft.Extensions.Logging | World, physics, mods. |
| `SharpCraft.Engine.Rhi` | none | none | Handles, descriptor records, enums, `IGpuDevice`, `ICommandList`, `ISwapchain`, `IPresentationSurface`, `IShaderCompiler`, the shader manifest model, the binding-model validator, `TextureCopy`, and the pure allocators. No native, Silk.NET, or logging types. |
| `SharpCraft.Engine.Rhi.D3D12` | Rhi | Vortice.Direct3D12, Vortice.DXGI, Microsoft.Direct3D.D3D12, Microsoft.Extensions.Logging.Abstractions | The Direct3D 12 device, swapchain, and command list. The Agility runtime is copied to `D3D12\` beside the executable. |
| `SharpCraft.Engine.Rhi.Vulkan` | Rhi | Vortice.Vulkan, Vortice.VulkanMemoryAllocator, Microsoft.Extensions.Logging.Abstractions | The Vulkan device, swapchain, and command list. |
| `SharpCraft.Engine.Rendering` | Sdk, Rhi | ImGui.NET, Microsoft.Extensions.Logging, Silk.NET.Maths, StbImageSharp, and Silk.NET.OpenGL until P4 | The render graph, passes, mesh upload, lighting, the ImGui renderer, and the HLSL sources under `Assets/Shaders/`. It never references a backend project. |
| `tools/SharpCraft.ShaderCompiler` | Rhi | Vortice.Dxc, Vortice.Dxc.Native, Vortice.SPIRV.Reflect | `DxcShaderCompiler` (implements `IShaderCompiler`) and the console entry point the build runs. |
| `SharpCraft.CoreMods` | Sdk | none | Base-game content. |
| `SharpCraft.Client` | everything above | Silk.NET.Windowing, Silk.NET.Input, Facepunch.Steamworks | The composition root. It picks the backend, creates the window, and wires hot reload in Debug. |

The backends, the shader compiler, `SharpCraft.Rendering.TestSupport`, and `SharpCraft.Engine.Rhi.Tests` carry native dependencies and build for x64 only, like the client.

`SharpCraft.Engine.Rendering` holds a build-order-only reference to the shader compiler (`ReferenceOutputAssembly="false"`) so the tool exists before the shader build step runs. The client references `SharpCraft.ShaderCompiler` as an assembly only in the Debug configuration.

Test projects:

- `tests/SharpCraft.Engine.Rhi.Tests` holds the pure RHI logic tests and the device-level GPU tests on both backends.
- `tests/SharpCraft.Engine.Rendering.Tests` holds the pure render graph tests, the shader layout reflection test, and the GPU probes on both backends. It references `SharpCraft.ShaderCompiler` for DXC and SPIR-V reflection.
- `tests/SharpCraft.Rendering.TestSupport` holds `GpuDeviceFixture`, `GpuProbe` (readback helpers over `IGpuDevice`), and the software-device natives. Both test projects above reference it.

During P1 to P4 the legacy GL code stays where it is in `SharpCraft.Engine.Rendering`. New RHI code in that project never touches a `Silk.NET.OpenGL` type, and the pure math the two renderers share (cameras, frustum, cascade splits, photometry, daylight model) is reused rather than copied.

## Backend selection

The client accepts `--renderer`.

| Value | Before P4 | After P4 |
|---|---|---|
| `legacy-gl` | The default. | Removed. |
| `d3d12` | Direct3D 12 only. A failure exits with the reason. | Same. |
| `vulkan` | Vulkan only. A failure exits with the reason. | Same. |
| `auto` | Not offered. | The default. Windows tries Direct3D 12 and falls back to Vulkan. Linux uses Vulkan. |

`RendererArguments.Parse` in the client reads `--renderer` into a `RendererChoice` (`LegacyGl`, `D3D12`, `Vulkan`). With no flag it returns `LegacyGl`. A flag with no value or an unknown value throws `ArgumentException`, which `Program.cs` logs before exiting.

For `d3d12` and `vulkan`, `Program.cs` maps the choice to a `RendererRequest`, creates and initializes the window, and asks `RendererSelection.Candidates` for the backends on the current operating system. An empty list logs `RendererUnsupportedOnPlatform` and exits. Otherwise it creates each candidate's device in order with `GpuAdapterKind.Hardware`, validation enabled in Debug builds, and a `SilkPresentationSurface` over the window, and uses the first device that succeeds. Each `GpuDeviceUnavailableException` logs its backend, reason, and missing capabilities through `ProgramLog.GpuDeviceUnavailable`. When every candidate fails the client shuts Steam down and exits. A named backend yields one candidate, so it never falls back.

`RendererSelection.Candidates(RendererRequest, OSPlatform)` in `SharpCraft.Engine.Rhi` is a pure function from the requested backend and the operating system to an ordered candidate list, and it is unit tested.

| Request | Windows | Linux |
|---|---|---|
| `RendererRequest.D3D12` | `[D3D12]` | `[]` |
| `RendererRequest.Vulkan` | `[Vulkan]` | `[Vulkan]` |

`RendererRequest.Auto` joins at the P4 cutover with `[D3D12, Vulkan]` on Windows and `[Vulkan]` on Linux. An empty list means the request cannot run on that platform.

Device creation throws `GpuDeviceUnavailableException`, which carries a `Reason` (`NoAdapter`, `MissingCapabilities`, `CreationFailed`) and the list of missing capabilities. The composition root classifies on that type. Under `auto` it logs the failure through `[LoggerMessage]` and tries the next candidate. An explicitly named backend never falls back.

### Game renderer seam

Until P4 the client has two game renderers behind `IGameRenderer`, the legacy GL one (`LegacyGlGameRenderer`) and the RHI one. The seam is deleted with the GL renderer, because one implementation no longer earns an interface.

`Program.cs` builds a `GameSession` (window, world, SDK, mod loader), constructs the renderer from it, and hands both to `Game`. `Game` owns the renderer and disposes it.

| Member | Purpose |
|---|---|
| `Load(GameRendererSetup)` | Creates every GPU resource. The legacy renderer also creates its GL context here, while the RHI renderer receives its device from `Program.cs`. The setup carries the input context (for the ImGui backend), the `HudManager`, and the `Hotbar`. The renderer registers `HotbarHud`, because the hotbar draws from the renderer's atlas texture. |
| `Render(GameFrame)` | Draws one frame. `GameFrame` carries the camera, the interpolation alpha between the last two fixed steps, the frame delta time, and the game-owned part of the `HudContext`. |
| `Resize(Vector2D<int>)` | Adapts to a new framebuffer size. |
| `PlaceTorch(Vector3)` | Adds a torch model at a base position. |
| `ReloadContent()` | Rebuilds content-derived GPU resources after the mods re-register. |
| `PendingChunkMeshes` | The chunk count waiting for a mesh build or upload, shown in diagnostics. |
| `Dispose()` | Releases every GPU resource and the device. |

`Game` owns the window events, input, the player and camera, the fixed-step loop, the lifecycle manager, HUD update, world streaming, `WorldTime` and `Sun`, torch light registration and the torch count, mod re-registration and chunk re-marking on reload, and diagnostics. It references no `Silk.NET.OpenGL` type.

A renderer owns the graphics device and context, ImGui frame begin and end, VSync from `GraphicsSettings` applied at the start of each frame, the avatar texture upload (`AvatarLoader`), the block atlas, chunk meshing and upload, every pass and resource, the torch model, and resize. Each frame it adds what it owns to the `HudContext` (`MeshManager`, `PostProcessing`, `Avatar`) and calls `HudManager.Draw` inside its own ImGui frame, so every HUD draws exactly once per frame after the scene.

`LegacyGlGameRenderer.Render` runs in this order: VSync, render context build, clear color, `DefaultRenderPipeline.Execute`, avatar upload, ImGui begin, HUD draw, ImGui render.

`RhiGameRenderer` takes the session and the created device and owns the device from then on. `Load` creates the swapchain from the window's framebuffer size and `GraphicsSettings.VSync`, creates and selects its own ImGui context with the default font, builds `ImGuiRenderer` over the swapchain format with the client's compiled `Shaders` directory, and subscribes `ImGuiInputBridge`. It packs the block atlas with `AtlasPacker`, uploads the diffuse layer in a frame of its own, and registers `HotbarHud` with the `PackedAtlas` and the atlas `GuiTextureId`. `ReloadContent` repacks and uploads the atlas the same way, releases the previous one, and registers a new `HotbarHud`, which replaces the old one by name.

`RhiGameRenderer.Render` skips the frame while the framebuffer has a zero width or height. Otherwise it runs in this order.

1. Set `ISwapchain.VSync` from `GraphicsSettings.VSync`.
2. `BeginFrame`, then the pending avatar upload and `ImGuiRenderer.PrepareFrame`.
3. `AcquireNextImage` and a barrier from `Present` to `RenderTarget`. `BackBufferTransitions` makes an image's first barrier start from `Undefined` with `Discard`, since a new swapchain image has no defined layout to keep.
4. `BeginRendering` with a clear to the sky color `(0.53, 0.81, 0.92)`, the legacy clear color.
5. `ImGuiInputBridge.PrepareFrame`, `ImGui.NewFrame`, `HudManager.Draw`, `ImGui.Render`, and `ImGuiRenderer.Render`.
6. `EndRendering`, a barrier from `RenderTarget` to `Present`, `EndFrame`, and `Present`.

It draws no chunk meshes and no torch models until later phases, so `PlaceTorch` does nothing and `PendingChunkMeshes` is 0. `Game` still registers torch lights. The HUD context carries the avatar but no `MeshManager` or `PostProcessing`, so the HUDs that read them skip what depends on them. `Resize` passes the window's framebuffer size to `ISwapchain.Resize`. `Dispose` waits for the device to idle, releases the atlas, the avatar, and the ImGui font, destroys the ImGui context, and disposes the swapchain and the device.

### GUI textures

HUDs draw images through `GuiTextureId`, and `IGuiTextureStore` in the client uploads an `RgbaImage` into one and releases it. `GlGuiTextureStore` creates a GL texture with linear filtering and clamped edges and wraps its name. `RhiGuiTextureStore` uploads through `TextureUploader`, wraps the sampled view's `BindlessIndex`, and releases the view and the texture through `IGpuDevice.Release`. It records into the command list in its `Commands` property, which the renderer sets for the duration of each frame, and throws `InvalidOperationException` when no frame is open. `AvatarLoader` depends only on `IGuiTextureStore`, so each renderer hands it its own store.

## Window and presentation

Every RHI backend creates its Silk.NET window with `GraphicsAPI.None` and the same size, title, VSync, and unlimited update and frame rates as the legacy window. Silk's GLFW backend sets `GLFW_NO_API` for both `None` and `Vulkan`, and exposes `IVkSurface` either way.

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

One type per file. Every RHI type lives in the `SharpCraft.Engine.Rhi` namespace in the project root.

### Handles and descriptors

```csharp
public readonly record struct TextureHandle(uint Index, uint Generation);
public readonly record struct BufferHandle(uint Index, uint Generation);
public readonly record struct PipelineHandle(uint Index, uint Generation);
public readonly record struct BindlessIndex(uint Value);

public readonly record struct Extent2D(int Width, int Height);
public readonly record struct Rectangle(int X, int Y, int Width, int Height);
public readonly record struct Viewport(float X, float Y, float Width, float Height, float MinDepth, float MaxDepth);
public readonly record struct TextureRegion(int MipLevel, int X, int Y, int Width, int Height);
public readonly record struct SubresourceRange(int FirstMip, int MipCount);
public readonly record struct UploadAllocation(BufferHandle Buffer, long Offset, int Size, BindlessIndex RawView, nint CpuAddress);

public sealed record TextureDesc(int Width, int Height, int MipLevels, Format Format, TextureUsage Usage);
public sealed record BufferDesc(long Size, int Stride, BufferUsage Usage, MemoryKind Memory);
public sealed record ShaderBytecode(byte[] Code, string EntryPoint);
public sealed record GraphicsPipelineDesc(ShaderBytecode Vertex, ShaderBytecode Pixel, IReadOnlyList<Format> ColorFormats, CullMode Cull, BlendMode Blend);
public sealed record ComputePipelineDesc(ShaderBytecode Compute);
public sealed record TextureViewDesc(Format Format, int MostDetailedMip, int MipCount);
public sealed record BufferViewDesc(BufferViewKind Kind, long Offset, long Size);
public sealed record SwapchainDesc(Extent2D Size, bool VSync);
public sealed record ColorAttachment(TextureHandle Texture, LoadOp Load, StoreOp Store, Vector4 ClearColor);
public sealed record RenderingDesc(IReadOnlyList<ColorAttachment> Colors, Rectangle Area);
public sealed record GpuCapabilities(string AdapterName, GpuBackend Backend, bool IsSoftware, int MaxAnisotropy, double TimestampPeriodNanoseconds);
public sealed record GpuDeviceOptions(GpuAdapterKind Adapter, bool EnableValidation, IPresentationSurface? Surface);
```

| Enum | Members |
|---|---|
| `GpuBackend` | `D3D12`, `Vulkan` |
| `GpuAdapterKind` | `Hardware`, `Software` |
| `Format` | `Unknown`, `Rgba8Unorm`, `Rgba8UnormSrgb`, `Bgra8Unorm`, `Rgba16Float`, `Rgba32Float`, `D32Float` |
| `TextureUsage` (flags) | `None`, `ShaderResource`, `UnorderedAccess`, `RenderTarget`, `CopySource`, `CopyDest` |
| `BufferUsage` (flags) | `None`, `ShaderResource`, `UnorderedAccess`, `Index`, `CopySource`, `CopyDest` |
| `MemoryKind` | `DeviceLocal`, `Upload`, `Readback` |
| `IndexFormat` | `UInt16`, `UInt32` |
| `LoadOp` | `Load`, `Clear`, `DontCare` |
| `StoreOp` | `Store`, `DontCare` |
| `CullMode` | `None`, `Back` |
| `BlendMode` | `Opaque`, `AlphaBlend` |
| `BufferViewKind` | `Structured`, `Raw` |
| `GpuDeviceUnavailableReason` | `NoAdapter`, `MissingCapabilities`, `CreationFailed` |

Handles are generation-checked through `HandlePool<T>`, so a released handle is rejected rather than aliasing a new resource. Graphics pipelines are described against formats, not render targets, draw triangle lists, and have no vertex input layout because all geometry is vertex-pulled from structured buffers. Descriptors carry only the fields P1 uses. `TextureDimension`, `DepthOrLayers`, the depth format and depth state, primitive topology, and a full blend description join the descriptors in the phase that first needs them. Pipelines are not cached until hot reload needs a cache keyed by descriptor equality. `Format` starts with the formats the current renderer uses and grows by need.

`UploadAllocation` exposes its mapped bytes through a `Span` property over `CpuAddress` and `Size`. `RawView` is a `ByteAddressBuffer` view of the whole upload ring, so a shader reads an allocation at `RawView` plus `Offset`.

`TextureCopy.RowPitch(format, width)` is the row width in bytes rounded up to `TextureCopy.RowPitchAlignment` (256). Every copy between a buffer and a texture lays rows out at that pitch on both backends. An upload allocation that a copy into a texture starts from is aligned to `TextureCopy.PlacementAlignment` (512), the Direct3D 12 texture placement alignment.

`D32Float` is a sampled depth texture that is filled by copies and read through the `ShadowCompare` sampler. Depth attachments join the descriptors in P3.

`GpuDiagnostics` counts validation errors with `Interlocked`, because driver callbacks arrive on other threads. `GpuDeviceUnavailableException` carries `Reason` and `MissingCapabilities`, and its message names both.

### Device, command list, swapchain

```csharp
public interface IGpuDevice : IDisposable
{
    GpuBackend Backend { get; }

    GpuCapabilities Capabilities { get; }

    GpuDiagnostics Diagnostics { get; }

    TextureHandle CreateTexture(TextureDesc desc, string debugName);

    BufferHandle CreateBuffer(BufferDesc desc, string debugName);

    PipelineHandle CreateGraphicsPipeline(GraphicsPipelineDesc desc, string debugName);

    PipelineHandle CreateComputePipeline(ComputePipelineDesc desc, string debugName);

    BindlessIndex CreateShaderResourceView(TextureHandle texture, TextureViewDesc view);

    BindlessIndex CreateUnorderedAccessView(TextureHandle texture, TextureViewDesc view);

    BindlessIndex CreateBufferView(BufferHandle buffer, BufferViewDesc view);

    void Release(TextureHandle texture);

    void Release(BufferHandle buffer);

    void Release(BindlessIndex view);

    Span<byte> MapBuffer(BufferHandle buffer);

    ISwapchain CreateSwapchain(SwapchainDesc desc);

    ICommandList BeginFrame();

    void EndFrame(ICommandList commands);

    UploadAllocation AllocateUpload(int size, int alignment);

    void WaitIdle();
}
```

```csharp
public interface ICommandList
{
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

Each backend creates its device through a static factory on its device class, `Create(GpuDeviceOptions options, ILoggerFactory loggerFactory)`. `GpuDeviceOptions` carries the adapter kind, the validation switch, and the optional presentation surface. A failure throws `GpuDeviceUnavailableException`.

Readback goes through a `MemoryKind.Readback` buffer. `CopyTextureToBuffer` writes the region from offset 0 at `TextureCopy.RowPitch`, and the CPU reads it through the persistent span `MapBuffer` returns once the frame's fence has passed. `MapBuffer` serves `Upload` and `Readback` buffers.

`WriteTimestamp` joins `ICommandList` in P2 with the GPU timing overlay. Commands added by later phases (`DrawIndexedIndirectCount` and `DispatchIndirect` in P10, ray tracing in P12) join `ICommandList` when their phase needs them.

### Frame lifecycle and memory

- `BeginFrame` waits on the fence value of the frame two frames back, resets that frame's command allocator and upload ring, and retires the release queue up to the completed fence value.
- `Release` never destroys immediately. It enqueues the resource with the current fence value, and the `ReleaseQueue` frees it once the GPU has passed that value. `Release(BindlessIndex)` returns the descriptor to the `DescriptorAllocator` through the same queue, so a heap index is never reused while an in-flight frame can still read it.
- Both backends use one graphics queue. Direct3D 12 uses an `ID3D12Fence` and Vulkan uses a timeline semaphore, so fence values mean the same thing on both.
- Each frame owns a 64 MB slice of a persistently mapped upload ring of two slices. `UploadRing` is pure logic that hands out aligned offsets, wraps, and refuses to overwrite a slice whose fence has not completed.
- Direct3D 12 uses committed resources. Vulkan uses VMA. Transient aliasing and placed resources wait until a profile asks for them.

`HandlePool<T>`, `DescriptorAllocator`, `UploadRing`, `ReleaseQueue<T>`, and `RendererSelection` are the pure pieces, each developed red-first.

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

`UploadRing.BeginFrame(signalValue, completedValue)` advances to the next slice, and the first call enters slice 0. It throws `UploadSlicePendingException`, carrying `Slice` and `PendingFenceValue`, when the fence value recorded for that slice is greater than `completedValue`, and leaves the ring on its current slice. Otherwise it records `signalValue` for the slice and resets the slice's cursor. `Allocate` returns an absolute offset into the ring, the slice index times the slice size plus the cursor rounded up to `alignment`. It throws `InvalidOperationException` before the first `BeginFrame`, `ArgumentException` for an alignment that is not a power of two, and `UploadRingExhaustedException`, carrying `Requested` and `Available`, when the slice lacks room.

Each device owns one `ReleaseQueue`. `Retire(completedFenceValue)` removes and returns, in enqueue order, every item whose fence value is less than or equal to `completedFenceValue`.

### Direct3D 12 backend

`D3D12Device` in `SharpCraft.Engine.Rhi.D3D12` is the only public type of the backend. Everything else in the project is internal.

**Runtime loading.** `Create` gets `ID3D12SDKConfiguration1` through `D3D12GetInterface` and calls `CreateDeviceFactory(619, ".\\D3D12\\")`, a path relative to the executable. The factory carries `DISALLOW_STORING_NEW_DEVICE_AS_SINGLETON`, so every `Create` returns an independent device and the GPU tests can hold several at once. When the configuration interface or the factory is unavailable, the device logs a warning and creates the device through the inbox `D3D12CreateDevice`. The backend's project file copies `D3D12Core.dll` and `d3d12SDKLayers.dll` from the package's `build/native/bin/x64` folder as `Content` into `D3D12\`, and MSBuild carries that content into the output of every project that references the backend, which includes the client and both test projects.

**Adapter and capabilities.** The DXGI factory is created without the DXGI debug flag, because that flag fails on machines without the Graphics Tools feature. `Hardware` takes the first adapter from `EnumAdapterByGpuPreference(HIGH_PERFORMANCE)` that lacks `DXGI_ADAPTER_FLAG_SOFTWARE`, and `Software` takes `EnumWarpAdapter`. The device is created at feature level 11_0 and then checked, so an adapter that falls short reports every missing item instead of a bare creation failure. `D3D12Requirements.FindMissing` is the pure check behind `MissingCapabilities`, and the exception lists the `D3D12Requirement` names `FeatureLevel12_0`, `ShaderModel6_6`, `ResourceBindingTier3`, and `EnhancedBarriers`. Any other failure is logged with its exception and thrown as `CreationFailed`. The timestamp period is one second divided by the direct queue's timestamp frequency.

**Validation.** With `EnableValidation`, the debug layer is enabled through the device factory's `ID3D12Debug` configuration interface, or through `D3D12GetDebugInterface` on the inbox runtime. When the layer is missing, the device logs a warning and continues. An `ID3D12InfoQueue1` callback logs corruption and error messages at `Error` and counts them in `GpuDiagnostics`, logs warnings at `Warning`, and logs everything else at `Debug`. A storage filter denies `CLEARRENDERTARGETVIEW_MISMATCHINGCLEARVALUE`, because render targets are created without an optimized clear value and every clear would otherwise log a warning. Every queue, fence, allocator, list, heap, resource, pipeline, and swapchain buffer gets a debug name.

**Heaps and root signature.**

| Object | Contents |
|---|---|
| Resource heap | Shader-visible CBV/SRV/UAV heap of 262,144 descriptors, indexed by `DescriptorAllocator`. |
| Sampler heap | Shader-visible heap of exactly the six `SamplerSlot` entries. `ShadowCompare` uses `COMPARISON_MIN_MAG_LINEAR_MIP_POINT`. Every sampler has an LOD range of 0 to `FLT_MAX`. |
| RTV heap | Non-shader-visible heap of 1,024 descriptors with its own `DescriptorAllocator`, for render-target textures and swapchain buffers. |
| Root signature | Version 1.1 with `CBV_SRV_UAV_HEAP_DIRECTLY_INDEXED` and `SAMPLER_HEAP_DIRECTLY_INDEXED`. Parameter 0 is 16 root constants at `b0, space0`. Parameter 1 is a root CBV at `b1, space0` with `DATA_STATIC_WHILE_SET_AT_EXECUTE`. No static samplers and no input assembler. |

Graphics pipelines draw triangle lists with no input layout and no depth. `CullMode.Back` is `D3D12_CULL_MODE_BACK` with clockwise front faces. `BlendMode.AlphaBlend` blends color with `SRC_ALPHA` and `INV_SRC_ALPHA` and alpha with `ONE` and `INV_SRC_ALPHA`.

**Resources.** Every resource is committed through `ID3D12Device10::CreateCommittedResource3`. Textures start in the `COMMON` layout, which is also `PRESENT`, and buffers start `UNDEFINED`. `D32Float` textures are `R32_FLOAT` resources with `R32_FLOAT` views and copy footprints, which supports comparison sampling. Upload and readback buffers stay mapped for their lifetime. A texture with `TextureUsage.RenderTarget` gets its RTV at creation. `CreateBufferView` writes a UAV when the buffer has `BufferUsage.UnorderedAccess` and an SRV otherwise, so shaders load writable buffers as `RWStructuredBuffer` or `RWByteAddressBuffer` and every other buffer as `StructuredBuffer` or `ByteAddressBuffer`. A raw view uses `R32_TYPELESS` elements, and a structured view throws `ArgumentException` for a buffer created with a zero stride. The upload ring is one 128 MB upload buffer of two 64 MB slices, created with `ShaderResource` and `Index` usage, and its raw SRV is `UploadAllocation.RawView`.

**Frames and fences.** The direct queue signals one `ID3D12Fence` with strictly increasing values.

- `Release` enqueues the resource or descriptor at the value the next signal will carry.
- `BeginFrame` waits for the fence value that the frame two back signaled, retires the release queue up to the completed value, enters the frame's upload slice, resets the frame's allocator and the list, and binds the two heaps and then the root signature for graphics and compute. The heaps go first because directly indexed heaps require it.
- `EndFrame` closes the list, executes it, and signals the next value.
- `WaitIdle` signals a new value and waits for it, which also covers the present operations queued after the last frame's signal. It throws `InvalidOperationException` while a frame is recording, so fence values always follow submission order. Swapchain resize and disposal call it, so they also run between frames.
- `DXGI_ERROR_DEVICE_REMOVED`, `DEVICE_RESET`, or `DEVICE_HUNG` from submission, a fence wait, `Present`, or `ResizeBuffers` logs `GetDeviceRemovedReason` at `Critical` and rethrows.

**Command list.** The list is an `ID3D12GraphicsCommandList7`. `Barrier` records one `Barrier` call with a group for each non-empty span, and a buffer barrier always covers the whole buffer. `BeginRendering` binds the attachments' RTVs, clears each attachment whose load operation is `Clear`, and sets the viewport and scissor to the render area. `EndRendering` records nothing, and `StoreOp` and `LoadOp.DontCare` have no Direct3D 12 effect. `SetPipeline` sets the triangle-list topology for graphics pipelines and decides whether `PushConstants` and `SetConstantBuffer` write the graphics or the compute root arguments. `PushConstants` pads the struct to whole dwords and throws `ArgumentException` above 64 bytes. Copies between buffers and textures use placed footprints at `TextureCopy.RowPitch`. `BeginEvent` and `EndEvent` write PIX-compatible markers.

**Swapchain.**

| Behavior | Direct3D 12 |
|---|---|
| Creation | `CreateSwapChainForHwnd` on `IPresentationSurface.Win32Handle`, three `B8G8R8A8_UNORM` buffers, `FLIP_DISCARD`, `ALLOW_TEARING` when `IDXGIFactory5` reports tearing support. A device created without a surface throws `InvalidOperationException`. |
| Back buffers | Registered as `TextureHandle`s with `RenderTarget` and `CopySource` usage and an RTV each. `AcquireNextImage` returns the handle at `CurrentBackBufferIndex`. |
| Present | Sync interval 1 with VSync. Sync interval 0 with `ALLOW_TEARING`, when supported, without it. |
| Resize | Waits idle, destroys the buffer handles, calls `ResizeBuffers`, and registers the new buffers. A zero width or height records the size and skips `ResizeBuffers` until a non-zero size arrives. |

### Barriers

The RHI expresses barriers in synchronization, access, and layout terms, which map 1:1 onto Direct3D 12 enhanced barriers and Vulkan synchronization2. The mapping tables are plain lookups and carry no tests of their own. The graph compiler's barrier derivation is where barrier behavior is tested.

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

**Physical device.** `PhysicalDeviceRanking.Select(types, adapter)` is pure and unit tested. `Hardware` takes the first discrete device, then the first integrated device, then the first CPU device when nothing else exists. `Software` takes the first CPU device. No match throws `GpuDeviceUnavailableException` with `NoAdapter`. The chosen device is then checked against the required capabilities, which are the list in Capabilities plus `shaderStorageImageReadWithoutFormat` and `shaderStorageImageWriteWithoutFormat`, because DXC emits heap-loaded `RWTexture2D` images with an unknown format. `VK_KHR_swapchain` and a queue that can present are required only when a surface is given. Every missing item is collected into one `MissingCapabilities` exception, and a failing Vulkan call during creation is logged with its `VkResult` and rethrown as `CreationFailed`. The device uses one queue from the first family with graphics and compute that can present to the surface.

**Memory.** VMA backs every image and buffer. `Upload` buffers are host-coherent, sequential-write, and persistently mapped. `Readback` buffers are host-coherent, random-access, and persistently mapped. `MapBuffer` returns the persistent mapping and throws `InvalidOperationException` for a device-local buffer.

**Descriptor layouts.** `VulkanBindingModel` owns the layouts in the Binding model table below.

| Set | Binding | Contents | Flags |
|---|---|---|---|
| 0 | 0 | 262,144 `MUTABLE_EXT` descriptors over `SAMPLED_IMAGE`, `STORAGE_IMAGE`, and `STORAGE_BUFFER` | `PARTIALLY_BOUND`, `UPDATE_AFTER_BIND` |
| 0 | 1 | The six `SamplerSlot` samplers as immutable samplers | none |
| 1 | 0 | One `UNIFORM_BUFFER_DYNAMIC` over the upload ring, 64 KB from the dynamic offset, capped at `maxUniformBufferRange` | none |

Set 0's layout and the shared descriptor pool are created update-after-bind. One pipeline layout holds both sets and a 64-byte push-constant range for all stages, and every pipeline uses it. `CreateShaderResourceView` writes a sampled image in `SHADER_READ_ONLY_OPTIMAL`, `CreateUnorderedAccessView` a storage image in `GENERAL`, and `CreateBufferView` a storage buffer range, each at the index `DescriptorAllocator` returns, so an index names the same slot as on Direct3D 12. `AnisotropicWrap` uses 16x anisotropy capped at the device limit, and `ShadowCompare` uses point mip filtering.

**Pipelines.** Graphics pipelines have no vertex input, draw triangle lists, take `ColorFormats` through `VkPipelineRenderingCreateInfo`, and set viewport and scissor dynamically. `AlphaBlend` is `SRC_ALPHA, ONE_MINUS_SRC_ALPHA` for color and `ONE, ONE_MINUS_SRC_ALPHA` for alpha. The front face is `VK_FRONT_FACE_CLOCKWISE`, because the negative-height viewport puts framebuffer coordinates in the same top-left orientation as Direct3D, so a triangle that is clockwise on screen is front-facing on both backends.

**Command list.** `SetViewport` sets `y + height` as the origin and a negative height. `PushConstants` throws `ArgumentException` above 64 bytes. `SetConstantBuffer` rebinds set 1 for graphics and compute with the allocation's offset as the dynamic offset. Copies between buffers and textures set `bufferRowLength` to `TextureCopy.RowPitch` divided by the texel size. `D32Float` is `VK_FORMAT_D32_SFLOAT`, and its views, barriers, and copies address the depth aspect while every other format addresses the color aspect. Render-target textures carry a mip 0 image view that `BeginRendering` attaches.

**Frames and the timeline.** One timeline semaphore is the frame fence, and frame N signals value N. Each of the two frame slots owns a command pool with one command buffer. The upload ring is one persistently mapped buffer of two 64 MB slices plus 64 KB of padding, so the constant buffer descriptor's range never runs past the end. It is usable as an index, storage, and uniform buffer and as a copy source, and its `RawView` covers the two slices. `BeginFrame` waits for the value two frames back, resets the slot's pool, calls `UploadRing.BeginFrame`, runs every retired `ReleaseQueue` entry (destroying objects and freeing descriptors), begins the command buffer, and binds both sets for graphics and compute. `Release` removes the handle at once and queues the destruction at the value of the next submission. `EndFrame` records a global barrier from every command's memory writes to host reads, so a `Readback` buffer holds the frame's copies once the timeline passes its value, and then submits with `vkQueueSubmit2`. `VK_ERROR_DEVICE_LOST` from any frame, wait, acquire, or present call logs a critical message and throws.

**Swapchain.** `VulkanSwapchain` creates its swapchain on the device's surface with `B8G8R8A8_UNORM`, `SRGB_NONLINEAR`, three images clamped to the surface's image count limits, the surface's current extent, and the present mode from `PresentModeSelection.Select(vsync, available)`, which is pure and unit tested. VSync takes `FIFO`. Without VSync it takes `MAILBOX` when offered, then `IMMEDIATE`, then `FIFO`. Each image becomes a `TextureHandle` with an attachment view, and new images are transitioned to `PRESENT_SRC_KHR` before first use, so every acquired image is in the `Present` layout on both backends. Each frame slot owns an image-acquired semaphore and each image owns a render-finished semaphore. `AcquireNextImage` hands both to the device, and the next `EndFrame` waits on the first and signals the second along with the timeline value. `AcquireNextImage` recreates and retries once on `VK_ERROR_OUT_OF_DATE_KHR`. `Present` recreates on `VK_ERROR_OUT_OF_DATE_KHR` or `VK_SUBOPTIMAL_KHR`. Setting `VSync` or calling `Resize` recreates the swapchain after the device idles. A zero size, requested or reported by the surface, records the size and skips recreation until a non-zero size arrives.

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
- The frame constants buffer lives in its own Vulkan set because Vulkan forbids dynamic uniform buffers in an update-after-bind set.

DXC's SPIR-V backend implements `ResourceDescriptorHeap` as one unbounded runtime array per loaded type, all aliased at the same binding, which is legal only with `VK_EXT_mutable_descriptor_type`. The build pins the heaps with `-fvk-bind-resource-heap 0 0` and `-fvk-bind-sampler-heap 1 0`. UAV counters would add a third binding, so `Append`/`Consume` buffers and `IncrementCounter` are not used, and counters are explicit atomics on a `RWByteAddressBuffer`. Buffers in the heap are always `StructuredBuffer` or `ByteAddressBuffer` (and their `RW` forms). Typed `Buffer<T>` and heap-loaded `ConstantBuffer<T>` are not used, because texel and uniform buffers are outside the mutable type list. The shader compiler reflects every SPIR-V module with SPIRV-Reflect into a `ShaderBindingLayout` and fails the build on any binding outside this table. `BindingModelValidator.Validate` in the RHI is pure logic and is unit tested. It accepts set 0 binding 0 as a sampled image, storage image, or storage buffer (DXC's aliased heap arrays), set 0 binding 1 as a sampler, set 1 binding 0 as a uniform buffer, and a push-constant block of at most 64 bytes. DXC names a UAV counter's binding `counter.var.<resource>`, which is `counter.var.ResourceDescriptorHeap` for a buffer loaded from the heap, so the validator reports any binding with the `counter.var.` prefix as a `CounterBinding` wherever it sits. Every other binding is a `StrayBinding`, and a larger push-constant block is `OversizedPushConstants` with the block's name.

`VK_EXT_descriptor_heap` with DXC's `-fspv-use-descriptor-heap` is the native replacement for the emulated heap. It replaces the emulation in P12 once the Steam Deck's stable Mesa enables it by default.

### Capabilities

`GpuCapabilities` reports the adapter name, backend, whether the device is software, maximum anisotropy, timestamp period, and the optional features. Required features are checked at device creation and throw `GpuDeviceUnavailableException` when absent.

| Requirement | Direct3D 12 | Vulkan |
|---|---|---|
| Required | Feature level 12_0, SM 6.6, resource binding tier 3, `EnhancedBarriersSupported`. | Vulkan 1.3, `dynamicRendering`, `synchronization2`, `timelineSemaphore`, `scalarBlockLayout`, `runtimeDescriptorArray`, `descriptorBindingPartiallyBound`, update-after-bind for sampled images, storage images, and storage buffers, non-uniform indexing for those types, `samplerAnisotropy`, `VK_KHR_swapchain`, `VK_EXT_mutable_descriptor_type`. |
| HDR output (P9) | `IDXGIOutput6` color space support. | `VK_EXT_swapchain_colorspace`, optionally `VK_EXT_hdr_metadata`. |
| Indirect draw count (P10) | `ExecuteIndirect` with a count buffer. | `drawIndirectCount` (core 1.2). |
| Ray query (P12) | DXR tier 1.1. | `VK_KHR_ray_query` and `VK_KHR_acceleration_structure`. |
| Mesh shaders (P12) | Mesh shader tier 1. | `VK_EXT_mesh_shader`. |

### Diagnostics

- In Debug builds and in GPU tests, Direct3D 12 enables the Agility SDK's debug layer and registers an `ID3D12InfoQueue1` message callback. Vulkan enables `VK_LAYER_KHRONOS_validation` when the loader reports it, with a `VK_EXT_debug_utils` messenger. When the layer is missing, Vulkan logs one warning and continues.
- Messages route to `[LoggerMessage]` methods in `D3D12Device.Logging.cs` and `VulkanDevice.Logging.cs`. Errors also increment `GpuDiagnostics.ValidationErrorCount`, and every GPU test asserts that count stays zero.
- Objects get debug names (`SetName`, `vkSetDebugUtilsObjectNameEXT`). Command lists carry events (`BeginEvent`, `vkCmdBeginDebugUtilsLabelEXT`) and per-pass timestamps, which the ImGui overlay shows.
- The Khronos validation layer for Windows ships only in the LunarG Vulkan SDK, so the SDK is a developer prerequisite on Brandon's machine.

## Shader toolchain

### Source layout

HLSL lives in `src/SharpCraft.Engine.Rendering/Assets/Shaders/`.

- `Common/` holds shared functions, `Bindless.hlsli`, `Samplers.hlsli`, and the screen-space helpers. `Samplers.hlsli` declares a `static const uint` per `SamplerSlot`, named `SamplerPointClamp` through `SamplerTrilinearClamp`.
- `Shared/` holds one `.hlsli` per GPU struct. Each struct has exactly one C# mirror declared `[StructLayout(LayoutKind.Sequential, Pack = 4)]`.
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

`Passes/ImGui.hlsl` holds `VSMain` (`imgui_vs`) and `PSMain` (`imgui_ps`). Its pass constants are `ImGuiConstants` from `Shared/ImGuiConstants.hlsli`, 28 bytes with no padding.

| Offset | Member | Type |
|---|---|---|
| 0 | `Scale` | `float2` |
| 8 | `Translate` | `float2` |
| 16 | `VertexBufferIndex` | `uint` |
| 20 | `VertexByteOffset` | `uint` |
| 24 | `TextureIndex` | `uint` |

The vertex shader pulls the 20-byte `ImDrawVert` (position `float2`, uv `float2`, RGBA8 color with red in the low byte) from the `ByteAddressBuffer` at `VertexBufferIndex`, at `VertexByteOffset + SV_VertexID * 20`, and outputs `position * Scale + Translate`. The pixel shader multiplies the vertex color by the `Texture2D<float4>` at `TextureIndex`, sampled with `SamplerLinearClamp`.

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
- **Memory layout.** `-fvk-use-dx-layout` gives SPIR-V the Direct3D packing rules for constant and structured buffers, which needs `scalarBlockLayout`. A GPU-free test compiles a probe per shared struct, reads member offsets and sizes from DXIL reflection (`ID3D12ShaderReflection` through DXC) and from SPIR-V reflection (SPIRV-Reflect), and asserts both equal `Marshal.OffsetOf` and `Marshal.SizeOf` of the C# mirror.
- **Y direction.** NDC +Y points up and texture and framebuffer origins are top-left on both backends. The Vulkan backend flips its viewport with a negative height (core since Vulkan 1.1), so shaders never branch on backend and `-fvk-invert-y` is not used. `Common/Screen.hlsli` holds `ScreenUvToNdc` and `NdcToScreenUv`. GLSL ports that reconstructed screen UVs with GL's bottom-left origin are flipped once in those helpers.
- **Winding.** Front faces are clockwise in the RHI's Direct3D terms. A GPU winding probe on both backends pins the Vulkan front-face mapping under the flipped viewport.
- **Depth.** `[0, 1]` depth on both, reversed-Z with an infinite far plane, `D32_FLOAT`, clear to 0, compare `GREATER`.
- **System values.** `-fvk-support-nonzero-base-instance` makes `SV_InstanceID` exclude the first instance as on Direct3D. `-fvk-use-dx-position-w` makes `SV_Position.w` in pixel shaders match Direct3D.
- **Control flow.** Only `SampleLevel`, `SampleCmpLevelZero`, and `Load` inside non-uniform control flow. Divergent heap indices are wrapped in `NonUniformResourceIndex`.
- **Vertex data.** All geometry is vertex-pulled from `StructuredBuffer` through the resource heap. The terrain vertex stays pos(3)/uv(2)/normal(3) at a 32-byte stride until the P10 amendment.

### Offline build

`SharpCraft.ShaderCompiler` is a console tool over `DxcShaderCompiler`, the `IShaderCompiler` implementation on Vortice.Dxc.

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

In Debug, the client wires `DxcShaderCompiler` into a hot reloader that watches the source tree with a `FileSystemWatcher`. DXC's include handler records which files each entry includes, so an edit to a `.hlsli` recompiles every entry that depends on it. The reloader compiles only for the active backend. New pipelines swap in at the next frame boundary, and a failed compile logs the error through `[LoggerMessage]` and keeps the previous pipeline.

### Future option

Slang can replace DXC behind `IShaderCompiler` if a later feature needs it. Nothing depends on that.

## Render graph

The graph lives in `SharpCraft.Engine.Rendering/Graph`. It is rebuilt every frame from lambdas. There is no pass class hierarchy.

```csharp
var sceneColor = default(TextureRef);

graph.AddPass(
    "Sky",
    pass =>
    {
        sceneColor = pass.CreateTexture("SceneColor", sceneColorDesc);
        pass.WriteColor(sceneColor, LoadOp.DontCare);
    },
    context =>
    {
        context.Commands.SetPipeline(skyPipeline);
        context.Commands.PushConstants(new SkyConstants(context.Bindless(skyViewLut)));
        context.Commands.Draw(3, 1, 0, 0);
    });
```

- `AddPass` runs the declare lambda immediately, so a reference captured in one pass is set before the next `AddPass` reads it. The execute lambda runs later inside the executor.
- `PassBuilder` declares usage: `CreateTexture`, `CreateBuffer`, `ReadTexture`, `ReadDepth`, `WriteColor`, `WriteDepth`, `ReadWriteStorage`, `ReadBuffer`, `WriteBuffer`, `CopySource`, `CopyDest`, `ReadIndirectArguments`, and `HasSideEffects`. A `TextureRef` narrows to subresources with `.Mip(level)` and `.Layer(index)`, which mip-chain passes such as the bloom pyramid need.
- `RenderGraph.ImportTexture` and `ImportBuffer` bring in persistent resources with an initial state and a required final state. The swapchain image is imported each frame with a final `Present` layout. History textures are imported with the state the executor recorded at the end of the previous frame.
- Graphics passes need no rendering boilerplate. The executor opens `BeginRendering` with the declared color and depth attachments, their load operations, and clear values, and sets the full-target viewport and scissor before calling execute.

### Compile

`RenderGraphCompiler.Compile(GraphDescription) -> CompiledGraph` is a static pure function with no GPU dependency.

- **Order.** Declaration order is execution order. The compiler checks that it is a topological order of the dependency graph and rejects any read whose resource has no earlier writer and is not imported. Reordering waits until a profile asks for it.
- **Culling.** A pass is culled when nothing it writes reaches an imported resource or a pass with side effects, followed transitively back through its producers.
- **Barriers.** The compiler tracks the synchronization, access, and layout of every subresource across the surviving passes. Before each pass it emits one batch with the minimal barriers. A read after a read in the same layout emits nothing. A storage write after a storage write emits an access barrier. A layout change emits a texture barrier. A transient's first use transitions from `Undefined` with `Discard`. Imported resources get final barriers into their required end state.
- **Transients.** The compiled graph lists every transient's descriptor and its first and last use.

### Execute

`RenderGraphExecutor` walks the compiled graph. It takes transient textures and buffers from a pool keyed by descriptor, which reuses them across frames and frees entries unused for several frames. It issues each barrier batch, wraps each pass in a debug event and timestamp pair, runs the execute lambda, and records the final states of imported resources for the next frame.

A frame-start upload pass copies pending chunk meshes and buffer updates before any pass reads them, so an edited block never renders a frame of stale geometry, shadow, or occlusion.

Transient memory aliasing and async compute are not part of the graph until a profile asks for them.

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

`TextureUploader.Upload(commands, RgbaImage)` creates an `Rgba8Unorm` texture with `ShaderResource` and `CopyDest` usage and copies the image rows into an upload allocation at `TextureCopy.RowPitch`. The allocation is aligned to 512 bytes, the Direct3D 12 texture placement alignment. It records a barrier from `Undefined` with `Discard` to `CopyDest`, the copy, and a barrier from `CopyDest` to `ShaderResource` for pixel shading, then creates the sampled view. It returns `UploadedTexture(Texture, View)`, and the caller releases both. The client uploads the HUD avatar and the block atlas's diffuse layer through it.

`AtlasPacker.Pack` is the one CPU packer for block textures, and both renderers upload its result. It lays textures out in a square grid of tiles sized to the largest texture and returns a `PackedAtlas` that holds the width, height, six RGBA8 layers (diffuse, normal, ambient occlusion, specular, metallic, roughness), and the UV rectangle of each texture through `IAtlasUvs`. A texture without a material map gets a constant tile in that layer: flat normal `(128, 128, 255, 255)`, white ambient occlusion and roughness, and black specular and metallic. The OpenGL `TextureAtlas` uploads a `PackedAtlas` and keeps its public behavior.

## GPU testing

The harness lives in `tests/SharpCraft.Rendering.TestSupport`. Run the GPU tests with `dotnet test tests/SharpCraft.Engine.Rhi.Tests --filter Category=Gpu`, and the rest of the suite with `--filter "Category!=Gpu"`.

- GPU tests carry `[Trait("Category", "Gpu")]` and join the `rhi-gpu` collection (`RhiGpuCollection` in `SharpCraft.Engine.Rhi.Tests`), which sets `DisableParallelization` and shares one `GpuDeviceFixture`. Every GPU test is a theory over `GpuBackend`, so it runs on both backends, and it ends by asserting that `Diagnostics.ValidationErrorCount` is 0.
- `GpuDeviceFixture.GetDevice(backend)` creates each backend's device on first use, headless and with validation enabled. A `Lazy` holds each device, so a device that cannot be created fails every test on that backend with its `GpuDeviceUnavailableException` reason. GPU tests never skip.
- `SHARPCRAFT_GPU_DEVICE` selects the adapter. Unset or `hardware` picks the hardware adapter and `software` picks WARP for Direct3D 12 and lavapipe for Vulkan, ignoring case. Any other value throws `ArgumentException`. `GpuDeviceSelection` falls back to the software adapter when hardware is requested and the backend throws `NoAdapter`, and logs a warning. Any other failure is not retried.
- The fixture takes xUnit's `IMessageSink` and routes every device log at `Information` and above to it, so validation messages appear in the test output. `tests/SharpCraft.Engine.Rhi.Tests/xunit.runner.json` turns on `diagnosticMessages`, which also shows the adapter each backend chose.
- WARP comes from Microsoft.Direct3D.WARP. Its build targets sit under `build/native` and NuGet never imports them into a .NET project, so TestSupport references the package with `GeneratePathProperty` and copies `build/native/bin/x64/d3d10warp.dll` beside every test assembly that references TestSupport.
- lavapipe comes from Stride.Dependencies.Lavapipe, referenced with `ExcludeAssets="all"` and `GeneratePathProperty`, so its loader hook never runs. TestSupport copies `runtimes/win-x64/native` and `runtimes/linux-x64/native` (`vulkan_lvp.dll` or `libvulkan_lvp.so` with `lvp_icd.json`) to the same paths in the test output. Before creating the Vulkan device the fixture sets `VK_ADD_DRIVER_FILES` to the `lvp_icd.json` for the current operating system, so the loader offers lavapipe as a CPU device beside any hardware device. This lavapipe build covers the full Vulkan baseline.
- `GpuProbe(device)` holds the helpers. `CreateTexture(desc)` returns a `ProbeTexture`, which keeps the handle, the description, and the `TextureState` (synchronization, access, layout) its next barrier starts from. `ProbeTexture.TransitionTo(state)` returns the barrier over every mip and discards the contents when the texture was undefined. `WriteTexture(texture, mips)` fills every mip through upload allocations at `TextureCopy.RowPitch` and `CopyBufferToTexture` in a frame of its own. `ReadTexture(texture, region)` transitions the texture to `CopySource`, copies the region into a `Readback` buffer at `TextureCopy.RowPitch` in a frame of its own, waits idle, and decodes each texel with `TexelDecoder`, as values for float formats and as normalized values for 8-bit formats, in red, green, blue, alpha order.
- `GpuProbe.CompileShader(entry)` compiles a `ShaderManifestEntry` through `DxcShaderCompiler` to DXIL or SPIR-V for the device's backend, with the same flags as the offline build in Release. Probe sources live in `tests/SharpCraft.Rendering.TestSupport/Shaders/` and are copied to `ProbeShaders/` in the test output, which is the source root. The `.hlsl` and `.hlsli` files of `src/SharpCraft.Engine.Rendering/Assets/Shaders/` are copied to `RenderingShaders/`, which is the include directory, so probes include `Common/Bindless.hlsli` exactly as the renderer's shaders do. Each probe's pass constants have a C# mirror in the test project declared `[StructLayout(LayoutKind.Sequential, Pack = 4)]`.
- Probes assert values read back within a stated tolerance through `TexelAssertions.ShouldBeApproximately`, never bit-exact output, because hardware and software devices differ in the last bits.

| Test class | Proves |
|---|---|
| `ClearReadbackTests` | A render target cleared to a random color reads back that color within 1/255. |
| `ComputeStorageTextureTests` | A compute shader writes a function of the thread id through a storage texture's UAV index, and every texel reads back within 1e-4. |
| `UploadRingSampleTests` | A texture filled through the upload ring and `CopyBufferToTexture` is read by a compute shader through its bindless index and returns the uploaded texels within 1e-5. |
| `SamplerSlotTests` | Each `SamplerSlot` filters as named, sampling a 2x1 texture with two mips through `SampleLevel` within 0.01. Point and linear filtering, clamp and wrap, and nearest versus linear mip selection have exact expected values. Anisotropic filtering blends the mips strictly between their values, because the hardware's anisotropic blend weights are implementation-defined. `ShadowCompare` samples a `D32Float` texture with `SampleCmpLevelZero` and passes only where the reference is strictly greater, with linear filtering between texels. |
| `ReleaseQueueGpuTests` | A view released while its frame is in flight keeps its index, so a view created before the fence passes gets a different index, and the first view created after the fence passes gets the released index back. |

Vulkan validation needs `VK_LAYER_KHRONOS_validation`. Without it the device logs one warning and the GPU tests on Vulkan run unvalidated, so the LunarG Vulkan SDK belongs on every machine that runs them.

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
- SDK. `GuiTextureId` (an opaque `readonly record struct`) replaces raw texture ids in `IGui.DrawImage` and `IAvatarProvider.AvatarTextureId`. The legacy renderer wraps GL texture names in it and the RHI renderer wraps `BindlessIndex` values. The enums in `IGui.cs` move to their own files.
- Client. `--renderer d3d12|vulkan|legacy-gl` with `legacy-gl` the default, the `IGameRenderer` seam, and window creation with `GraphicsAPI.None` for the RHI backends. The RHI path draws a clear color and every HUD.

**Exit.** Both RHI backends draw the HUDs over a clear screen. Resize, minimize, VSync on and off, and tearing work on both. Validation stays clean for five minutes on both. The legacy GL path is unchanged and still the default.

**TDD.** Handle reuse bumps the generation and a stale handle is rejected. The descriptor allocator reuses freed indices and throws at capacity. The upload ring wraps, aligns, and refuses a slice whose fence is pending. The release queue frees only what the completed fence covers. The binding-model validator rejects a stray binding, a counter binding, and an oversized push-constant block. Renderer selection returns the right ordered candidates for each option and operating system. Clip-rectangle to scissor conversion clamps to the framebuffer.

**GPU tests, both backends.** Clear and read back. A compute shader writes a storage texture that reads back correctly. A texture written through the upload ring reads back through a bindless index. Each fixed sampler slot filters as named. A released resource survives until its fence passes.

**Visual.** HUDs under `--renderer d3d12` and `--renderer vulkan`.

### P2: Render graph, full shader toolchain, first lit frame on both backends

**Scope**

- Graph. `RenderGraph`, `PassBuilder`, `RenderGraphCompiler`, `RenderGraphExecutor`, and the transient pool.
- Toolchain. `Shared/` structs with C# mirrors and the DXIL plus SPIR-V layout reflection test, Debug shader symbols, hot reload on both backends, and the screen-space helpers.
- Frame plumbing. Frame constants through the upload ring, chunk mesh upload into GPU buffers in the current vertex layout with 32-bit index buffers, the frame-start upload pass, and per-pass GPU timings in the ImGui overlay.
- Ports, 1:1 with the legacy renderer. Sky, terrain lit by the unshadowed sun, and the output transform with the manual physical-camera exposure. Terrain keeps the legacy atlas filtering so the side-by-side comparison means something.
- Cross-backend equivalence. A GPU test renders a fixed synthetic scene (deterministic chunks, fixed camera and time) through the real renderer on both backends and compares the display-referred images within tolerance.

**Exit.** On both backends the first lit frame matches the legacy GL renderer side by side. The equivalence test passes. Block edits remesh with no stale frame. Hot reload works on both. Validation stays clean.

**TDD.** Graph compile behavior: a read with no earlier writer is rejected, an unconsumed pass and its producer chain are culled, a side-effect pass survives, a render-target write followed by a sampled read emits exactly one transition, two sampled reads emit nothing between them, storage write after storage write emits an access barrier, a per-mip downsample transitions each mip separately, a transient's first use discards from `Undefined`, an imported resource ends in its required state, and history state carries into the next frame. Struct layouts match on both targets. **GPU probes, both backends:** the matrix-order probe, the Y-flip probe, the winding probe, and the ported `SkyIlluminance`, `SunDisk`, `SunPass`, `TwilightSky`, and `OutputTransform` tests.

**Visual.** Legacy GL against Direct3D 12 against Vulkan.

### P3: Parity part 1

**Scope.** Cascaded shadow maps with PCSS into a `D32_FLOAT` texture array sampled through the comparison sampler. The IBL bake (sky capture, prefiltered specular, irradiance, DFG LUT) in compute. Clustered lights with the cluster build in compute and light lists in structured buffers. Water with SSR as it renders today. The torch's model draw folds into the opaque pass and its light is a point light in the cluster lists.

**Exit.** Comparable to the legacy renderer on both backends, with validation clean.

**TDD.** Cascade split and fit math, cluster index math, and the cluster light-list bounds. **GPU probes, both backends:** the ported `ShadowPenumbraShader`, `Furnace`, and `IblSkyCapture` tests.

**Visual.** Shadows at several sun angles, torches, and water.

### P4: Parity part 2, scene presets, cutover, OpenGL deletion

**Scope**

- Ports. GTAO, volumetrics, TAA, histogram auto-exposure, local exposure, and bloom. FXAA is dropped because TAA is always on.
- Scene presets. A debug `--scene noon|dawn|night|cave|underwater` option fixes the time of day, camera pose, and world seed so the legacy renderer and both backends can be compared frame for frame.
- Sign-off. Brandon compares the five presets across legacy GL, Direct3D 12, and Vulkan.
- Cutover. `--renderer` drops `legacy-gl` and defaults to `auto`.
- Deletion. `DefaultRenderPipeline`, every GL pass and renderer, `ShaderProgram`, `ComputeProgram`, `ShaderStorageBuffer`, `UniformBufferObject`, `UniformData`, `Shaders`, `ShaderPreprocessor`, `Texture2d`, `Framebuffer`, `ColorTarget`, `FullscreenQuad`, `RenderTargets`, the GLSL directory, the legacy `IGameRenderer` implementation and the seam itself, `GlContextFixture`, the GL `GpuCollection` and `ShaderProbe`, `ShaderCompilationTests` (the shader build step replaces it), and the `Silk.NET.OpenGL` and `Silk.NET.OpenGL.Extensions.ImGui` packages. Every remaining GL-based GPU test is ported to `GpuProbe` first. `CLAUDE.md` and the rendering docs drop their OpenGL content in the same change.

**Exit.** No OpenGL reference in any project. The full suite is green on both backends with hardware devices and with software devices. Brandon plays a full day and night cycle on each backend.

**TDD.** Ported invariants from `TemporalAa`, `AutoExposureConvergence`, and `BloomPyramid` on both backends, plus the cross-backend equivalence test extended to all five presets.

**Visual.** The five presets on both backends.

### Later phases

- **P5: PBR materials and physical lights.** The `BlockMaterial` SDK break, LabPBR texture arrays with full linear plus 16x anisotropic filtering, Toksvig-adjusted mips, POM, lumen-based point lights, and emissives.
- **P6: Atmosphere LUTs and exposure.** Hillaire sky and aerial-perspective LUTs, percentile metering, and previous-frame pre-exposure.
- **P7: Sky visibility.** The occupancy clipmap and traced sky visibility that darkens caves and interiors.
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
| Stride.Dependencies.Lavapipe | 2026.5.30 | Rendering.TestSupport, which copies the `win-x64` and `linux-x64` natives itself | P1 |
| Silk.NET.Windowing, Silk.NET.Input, Silk.NET.Core, Silk.NET.Maths | 2.23.0 | Client, Rendering | kept |
| ImGui.NET | 1.91.6.1 | Engine, Rendering, Client | kept |
| Microsoft.Extensions.Logging, .Abstractions, .Console | 10.0.10 | all | kept |
| Silk.NET.OpenGL, Silk.NET.OpenGL.Extensions.ImGui | 2.23.0 | legacy renderer | removed in P4 |

The LunarG Vulkan SDK 1.4.363.0 provides `VK_LAYER_KHRONOS_validation` on Windows and is a developer prerequisite, not a package. Vortice.D3D12MemoryAllocator 3.8.3 joins only when transient aliasing is needed.
