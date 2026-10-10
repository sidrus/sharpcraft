# Fragment: OpenGL test removal

Changes to merge into `docs/rendering/rendering-architecture.md`. `tests/SharpCraft.Engine.Rendering.Tests` no longer holds an OpenGL test, fixture, GLSL test shader, or OpenGL package reference. Every OpenGL GPU test case has a counterpart of the same class name in `RhiGpu`, so this fragment ports no test.

## Projects

In the `tests/SharpCraft.Engine.Rendering.Tests` bullet, replace

> the RHI GPU tests on both backends in `RhiGpu/`, and the legacy OpenGL GPU tests in `Gpu/`.

with

> the GPU-free `ClipRectScissor`, `PassTimings`, and `PipelineLibrary` cache tests (`Gpu/`), and the RHI GPU tests on both backends in `RhiGpu/`.

## GPU testing

Remove this row from the command table.

> \| `dotnet test tests/SharpCraft.Engine.Rendering.Tests --filter "Category=Gpu&FullyQualifiedName~Rendering.Tests.Gpu"` \| The legacy OpenGL GPU tests, until P4. \|

## Renderer GPU tests

Replace

> They port the legacy OpenGL shader tests in `Gpu/` with the same class names, assertions, and expected values, and add the convention probes.

with

> The shader invariant classes keep the legacy renderer's assertions and expected values, and the convention probes check the screen, matrix, and winding conventions.

In the paragraph after the feature test class table, replace

> The legacy bloom case has no port, because `output_ps` does not composite bloom.

with the scene wiring fragment's replacement sentence

> Its bloom case is the legacy bloom-strength case, with the scene and bloom textures uniform so the comparison depends on the composite alone.

In the list of GPU-free tests, replace

> `PassTimingsTests`, `PipelineLibraryCacheTests`,

with

> `ClipRectScissorTests`, `PassTimingsTests`, `PipelineLibraryCacheTests`,
