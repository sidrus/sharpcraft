# Render graph front end and compiler

These notes cover `SharpCraft.Engine.Rendering.Graph` up to the compiled graph. They fold into the Render graph section of `rendering-architecture.md`.

## Declaration

`RenderGraph` owns the texture, buffer, and pass lists. `ImportTexture`, `ImportBuffer`, and `PassBuilder.CreateTexture` and `CreateBuffer` append to them, and the returned `TextureRef` or `BufferRef` holds the index into that list. A new `TextureRef` covers every mip (`MipLevel` is `TextureRef.AllMips`, -1), and `Mip(level)` narrows it to one mip. `Describe()` copies the lists into a `GraphDescription(Textures, Buffers, Passes)`, which is everything the compiler reads.

| Description type | Contents |
|---|---|
| `GraphTexture(Name, Desc, Import)` | `Import` is a `TextureImport(Texture, Initial, Final)`, or null for a transient. |
| `GraphBuffer(Name, Desc, Import)` | `Import` is a `BufferImport(Buffer, Initial, Final)`, or null for a transient. |
| `GraphPass(Name, Textures, Buffers, Colors, Depth, HasSideEffects, Execute)` | `Textures` and `Buffers` are `GraphTextureUse(TextureRef, TextureAccess)` and `GraphBufferUse(BufferRef, BufferAccess)` in declaration order. |

`PassBuilder` maps each call to a state as the architecture's table lists. Attachment calls bind one mip. `WriteColor` attaches the referenced mip, and mip 0 when the reference covers every mip, so its barrier covers only that mip. `WriteDepth` and `ReadDepth` attach mip 0 and throw `ArgumentOutOfRangeException` for a reference narrowed to any other mip. `ReadDepth` attaches with `LoadOp.Load`, a clear depth of 0, and `ReadOnly` set. A second depth call in one pass replaces the first attachment.

## Compile

`RenderGraphCompiler.Compile` validates and culls in one walk over the passes in declaration order, then walks the survivors to derive barriers, attachments, and transient lifetimes.

**Reads and writes.** A use writes when its access includes `RenderTarget`, `DepthStencilWrite`, `UnorderedAccess`, or `CopyDest`. Every other use reads. `ReadWriteStorage` therefore counts as a write, so a compute pass may start a fresh storage texture.

**Validation.** Writers are tracked per mip. A read of a transient mip that no earlier pass writes throws `UnwrittenResourceException` with `Pass` and `Resource`, whether or not the reading pass survives culling. A pass that uses the same mip, or the same buffer, more than once throws `InvalidOperationException`, because one barrier batch cannot move a subresource into two states.

**Culling.** A pass depends on the last earlier writer of every subresource it uses. The exceptions are a color or depth attachment write with `LoadOp.Clear` or `LoadOp.DontCare`, which replaces the contents and so depends on nothing. The roots are passes with side effects and passes that write an imported resource. Every pass reachable from a root through its dependencies survives, and the rest are culled.

**Subresource state.** The compiler tracks each texture mip and each buffer as a producer state and a reader state. The producer is the last write, the last layout transition, or the import's initial state. The readers are the union of the read stages and accesses made visible since the producer, and they are empty when both are none. A transient starts with both in `Undefined` with no stages. An import starts with its initial state as the producer, and also as the readers when the initial access is a read.

| Next use | Barrier | New state |
|---|---|---|
| Read in the current layout, stages and accesses already among the readers | none | unchanged |
| Read in the current layout, otherwise | from the producer | readers gain the use |
| Read in another layout | from the readers, or the producer when there are none | producer and readers become the use |
| Write | from the readers, or the producer when there are none | producer becomes the use, readers empty |

A layout transition counts as the producer, so a later read in the same layout waits on the stage that performed the transition rather than on the original writer. That keeps an unbroken execution dependency chain on Vulkan, where a barrier whose source stage is the writer's stage does not wait for a transition that a later barrier performed. Every write after a write emits a barrier, which covers storage after storage, render target after render target, and copy after copy.

**Barrier batches.** Each surviving pass gets one `GraphBarriers` batch, ordered by the pass's declared uses. Adjacent mips of one texture that make the same transition merge into one `GraphTextureBarrier` over their `SubresourceRange`. `Discard` is set whenever the layout before is `Undefined`, which is every transient's first use. Buffer barriers whose before state has no stages and no access are dropped, so a transient buffer's first use emits nothing.

**Final barriers.** After the last pass, an import with a final state moves every mip into it, emitting nothing for a mip already in exactly that state or a read state its readers cover. An import with a null final state whose mips all end in one state reports that state in `TextureEndStates` or `BufferEndStates` and emits nothing. That state is the readers when there are any, so a texture read at pixel and compute stages reports both. When its mips end in different states, the compiler moves every mip into the state of the texture's last declared use in the last surviving pass that uses it, and reports that state. Final barriers list textures, then buffers, in graph order.

**Attachments.** A surviving pass with color or depth attachments gets `PassAttachments` with the colors in declaration order, the depth attachment, and the size of the attached mip of the first color, or of the depth texture when there is no color. Any other pass has null attachments.

**Transients.** `TransientTextures` and `TransientBuffers` list every transient that a surviving pass uses, in graph order, with the compiled indices of the first and last pass that use it. Transients used only by culled passes are left out.

## Execution inputs

`PassContext(Commands, Resources)` hands the execute lambda the command list and a `GraphResourceTable`. The executor builds the table from the description and fills it with `SetTexture(index, texture, shaderResourceView)` and `SetBuffer(index, buffer)`. `Texture`, `Buffer`, and `Bindless` throw `InvalidOperationException` naming the resource when the entry or the whole-texture view was never set. `Bindless` returns the whole-texture view even for a reference narrowed to one mip. Imported handles come from the description's `TextureImport` and `BufferImport`.
