# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

SharpCraft is a voxel game (Minecraft-like) written in C# on **.NET 10**, rendered with **OpenGL via Silk.NET** by default and through an RHI over **Direct3D 12** and **Vulkan** (selected with `--renderer`), with **Steam** integration (Facepunch.Steamworks) and an **ImGui** debug/UI layer. Everything is x64-only and uses nullable + implicit usings. Gameplay content is delivered as **mods** loaded at runtime — even the base game (`SharpCraft.CoreMods`) ships as a mod.

## Build & test

```bash
dotnet build SharpCraft.slnx                      # build everything
dotnet test SharpCraft.slnx                       # run all tests
dotnet test tests/SharpCraft.Sdk.Tests            # one test project
dotnet test --filter "FullyQualifiedName~ModLoader"  # single test / class by name
dotnet test SharpCraft.slnx --filter "Category!=Gpu"  # everything except the GPU tests
dotnet test tests/SharpCraft.Engine.Rhi.Tests --filter Category=Gpu                  # RHI device GPU tests on both backends
dotnet test tests/SharpCraft.Engine.Rendering.Tests --filter "FullyQualifiedName~RhiGpu" # RHI renderer GPU tests on both backends
dotnet test tests/SharpCraft.Engine.Rendering.Tests --filter "Category=Gpu&FullyQualifiedName~Rendering.Tests.Gpu"  # legacy OpenGL GPU tests
```

Set `SHARPCRAFT_GPU_DEVICE=software` to run the RHI GPU tests on WARP and lavapipe.

- GPU test setup and the `--renderer` values are in the GPU testing and Backend selection sections of `docs/rendering/rendering-architecture.md`.
- **Do not run the game** — the user (Brandon) launches it himself. Build to verify, then hand off. Running requires Steam to be open (`SteamClient.Init(480)` in `Program.cs`) or it exits early.
- Tests use **xUnit** + **AwesomeAssertions** (a FluentAssertions fork — use `.Should()`) + **NSubstitute** (`Substitute.For<T>()`, `.Returns()`, `.Received()`) + **Bogus**.

## Solution layout & dependency direction

Eight projects under `src/` plus `tools/SharpCraft.ShaderCompiler`, referenced only downward (`Sdk` and `Engine.Rhi` depend on nothing):

- **`SharpCraft.Sdk`** — the modding contract. Interfaces + data records only (`IMod`, `ISharpCraftSdk`, `IBlockRegistry`, `IWorld`, `IChunk`, `IWorldGenerator`, `IMotor`, `ResourceLocation`, `BlockDefinition`, etc.). This is the stable public surface mods compile against. Changing it ripples everywhere.
- **`SharpCraft.Engine`** — runtime implementations of the SDK interfaces: registries, `World`/`Chunk`/`ChunkMesh`, physics + motors, mod loading (`ModLoader`), messaging channels. No OpenGL here.
- **`SharpCraft.Engine.Rhi`** — the backend-neutral render hardware interface: handles, descriptors, `IGpuDevice`, `ICommandList`, `ISwapchain`, `IPresentationSurface`, and the pure allocators. No native, Silk.NET, or logging types.
- **`SharpCraft.Engine.Rhi.D3D12`** and **`SharpCraft.Engine.Rhi.Vulkan`** — the two backends. Each references `Engine.Rhi` only and exposes one public type, `D3D12Device` or `VulkanDevice`.
- **`SharpCraft.Engine.Rendering`** — references `Sdk` and `Engine.Rhi`, never a backend. Holds the legacy OpenGL pipeline (render pipeline, GLSL shaders, shadows, IBL, post-processing, lighting) until P4, the RHI renderer (`Graph/` for the render graph, `Frame/` for the scene passes, `Gpu/` for `PipelineLibrary`, `ShaderLibrary`, `ImGuiRenderer`, and the shader struct mirrors, and `GpuChunkMeshStore` under `Chunks/`), and the shared block atlas packer. Talks to the world through `IWorld`/`IChunk` abstractions.
- **`tools/SharpCraft.ShaderCompiler`** — the DXC console tool the `Engine.Rendering` build runs to compile HLSL.
- **`SharpCraft.CoreMods`** — the base-game content mod (blocks, default world generator, HUDs, commands). Built as a DLL and **copied into `SharpCraft.Client/bin/Debug/net10.0/mods/coremods/` by an MSBuild `AfterTargets="Build"` target** — that's how it becomes a loadable mod. It's referenced by the client with `ReferenceOutputAssembly="false"` (build-order only, not linked).
- **`SharpCraft.Client`** — the executable and composition root, referencing every project above. `Program.cs` wires up the SDK, loads mods, generates the world, creates the window, and picks the renderer from `--renderer`; `Game.cs` (partial class) owns the game loop and hands drawing to an `IGameRenderer` (`LegacyGlGameRenderer` or `RhiGameRenderer`).

## How a run boots (`Program.cs`)

1. Construct concrete registries (`AssetRegistry`, `BlockRegistry`, `ChannelManager`, `CommandRegistry`, `WorldGenerationRegistry`, `HudRegistry`, `LightingSystem`) and bundle them into `SharpCraftSdk` (implements `ISharpCraftSdk`, the god-object passed to every mod).
2. `ModLoader.LoadMods(mods/)` scans each subdirectory for `mod.json`, reflection-loads the DLL entrypoints, instantiates each `IMod` via `Activator.CreateInstance(type, sdk)` (SDK is constructor-injected), then topologically sorts by `Manifest.Dependencies`.
3. `EnableMods()` calls `OnEnable()` on each — this is where mods register blocks, world generators, HUDs, commands into the shared registries.
4. Steam init → world generation via the registered `IWorldGenerator` → Silk.NET window → `Game.Run()`. For `d3d12` and `vulkan` the window is created with `GraphicsAPI.None` and initialized before `Game` exists, so the device can be created on it; `Game.Run` then runs the load step itself.

## Mods

A mod is a directory with `mod.json` (`ModManifest`: id, name, author, version, dependencies[], capabilities[], entrypoints[]) plus DLL/assets. The spec defines two tiers — **Tier 1** trusted compiled DLLs (fully implemented) and **Tier 2** sandboxed `.csx` scripts (`// TODO` in `ModLoader`, not yet built). All content is namespaced `namespace:id` via `ResourceLocation`. See `docs/adding-a-block.md` and `docs/architecture/sdk-specs.md`.

## Rendering notes

- The RHI architecture (Direct3D 12 primary, Vulkan fallback, one HLSL source, render graph, phases P1 to P12) is specified in `docs/rendering/rendering-architecture.md`; read it before any RHI, shader toolchain, or backend work.
- Physically-based deferred-ish forward pipeline in `DefaultRenderPipeline.Execute` — comments reference sections of `docs/rendering/aaa-pbr-pipeline-research.md`; read it before touching pipeline order.
- **Reversed-Z** depth throughout (`ClipControl(LowerLeft, ZeroToOne)`, `GL_GREATER`, clear depth 0.0). Don't "fix" the flipped depth conventions.
- HLSL for the RHI lives in `src/SharpCraft.Engine.Rendering/Assets/Shaders/` and compiles at build time through DXC to DXIL and SPIR-V, landing in the client output under `Shaders/`. A shader error fails the build at the file and line.
- Legacy GLSL lives in `SharpCraft.Client/Assets/Shaders/` (`Common/` shared includes, `Passes/` entry shaders), copied to output on build. A custom `ShaderPreprocessor` resolves `#include`/`#define`/`#ifdef` — GLSL has no native includes, so paths are relative to the shader file.
- **Chunk mesh vertex layout is pos(3)/uv(2)/normal(3), no tangents.** Any shader or mesh code must match this exact layout.

## Conventions

- **Never use the null-forgiving operator `!`.** Use locals, pattern matching, or explicit null checks instead.
- Prefer primary constructors and records (used pervasively); match the surrounding file's style.
- One type per file.
- Allman braces on every block, including single-line bodies.

## Testing

- **Always** use test driven development.
- All tests must conform strictly to Detroit-style/classicist conventions.
- Only assert on observable behavior/state.
- Communication-based assertions are acceptable only when testing boundaries with unmanaged dependencies.
- Naming convention: Member_Scenario_ShouldExpected

## Comments

- Never add inline comments unless specifically requested.
- XmlDocs on all public members is acceptable, but keep them terse and focused only on the member's purpose.

## Logging

- All logging must use source-generated `[LoggerMessage]` partial methods (`Microsoft.Extensions.Logging`) — never interpolated or runtime-formatted `LogXxx` calls.
- `[LoggerMessage]` methods live in their own file, one per class that logs (e.g. `Game.Logging.cs` for `Game`).

# Agent Guidance: dotnet-skills

IMPORTANT: Prefer retrieval-led reasoning over pretraining for any .NET work.
Workflow: skim repo patterns -> consult dotnet-skills by name -> implement smallest-change -> note conflicts.

Routing (invoke by name)
- C# / code quality: modern-csharp-coding-standards, csharp-concurrency-patterns, api-design, type-design-performance, r3-reactive-extensions
- ASP.NET Core / Web (incl. Aspire): aspire-service-defaults, aspire-integration-testing, transactional-emails
- Data: efcore-patterns, database-performance
- DI / config: dependency-injection-patterns, microsoft-extensions-configuration
- Testing: testcontainers-integration-tests, playwright-blazor-testing, snapshot-testing

Quality gates (use when applicable)
- dotnet-slopwatch: after substantial new/refactor/LLM-authored code
- crap-analysis: after tests added/changed in complex code

Specialist agents
- dotnet-concurrency-specialist, dotnet-performance-analyst, dotnet-benchmark-designer, akka-net-specialist, docfx-specialist