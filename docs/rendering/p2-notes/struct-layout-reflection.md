# Struct layout reflection

`ShaderStructReflector` in `tools/SharpCraft.ShaderCompiler` reads the struct members of a `ConstantBuffer<T>` from compiled bytecode and returns them in declaration order as `ReflectedMember(Name, Offset, Size)`.

| Call | Source |
|---|---|
| `ReflectDxil(dxil, bufferName)` | Creates an `ID3D12ShaderReflection` from the DXIL container with `IDxcUtils.CreateReflection`, takes the constant buffer named `bufferName`, and reads the members of its single struct variable from the variable's type. |
| `ReflectSpirv(spirv, bufferName)` | Finds the descriptor binding named `bufferName` with SPIRV-Reflect and reads its block's members. |

- DXC keeps every member of the struct in DXIL reflection under `-O3`, even when the shader reads only one of them, because the reflection comes from the struct type rather than from the used variables. No extra compiler flag is needed.
- SPIR-V keeps every member because the block's struct type declares them all.
- Offsets are bytes from the start of the struct under Direct3D constant-buffer packing on both targets, which `-fvk-use-dx-layout` gives SPIR-V.
- A scalar or vector member's size is its component count times 4 bytes, or 8 for `double`.
- Every array element and every matrix row (column for a column-major matrix) occupies a whole 16-byte register in the size. `float Weights[3]` is 48 bytes and a row-major `float3x2` is 48 bytes. This matches SPIRV-Reflect and matches `Marshal.SizeOf` of a C# mirror built from 16-byte elements, such as `Matrix4x4` or an inline array of `Vector4`.
- A member whose type is a struct, or a component type other than 32-bit float, int, uint, bool, or `double`, throws `NotSupportedException` naming the member.
- A missing SPIR-V binding throws `InvalidOperationException` naming it. A DXIL constant buffer that does not hold exactly one variable throws `InvalidOperationException`.

## Shared struct layout test

`SharedStructLayoutTests` in `tests/SharpCraft.Engine.Rendering.Tests/Shaders` needs no GPU and has no `Gpu` trait. It is a theory over every `Shared/*.hlsli` in the test output's `RenderingShaders/Shared` and over `ShaderTarget.Dxil` and `ShaderTarget.Spirv`, so a new shared header is checked with no test change.

- The C# mirror of `Shared/X.hlsli` is the value type named `X` in the `SharpCraft.Engine.Rendering` assembly. A header with no mirror fails with an `InvalidOperationException` naming the header and the expected struct.
- For each case the test writes a compute probe into a temporary directory. The probe includes `Common/Bindless.hlsli` and the header, binds the struct with `CONSTANT_BUFFER(X, g_Probe)`, and stores only the mirror's first field to a `RWByteAddressBuffer` from the resource heap. Reading one member proves the reflection keeps the rest.
- `DxcShaderCompiler` compiles the probe in Release with `RenderingShaders` as the include directory. The test asserts that compilation reports no diagnostics, then that the reflected members equal the mirror's instance fields in declaration order, each with `Marshal.OffsetOf` as the offset and `Marshal.SizeOf` of the field type as the size.
- A mirror with a renamed, reordered, missing, extra, or resized field yields a different member list, so the sequence equality fails and prints both lists.

`ShaderStructReflectorTests` covers the sizing rules with a probe struct holding a `float4x4`, a `float3`, a `float`, a `float4[4]`, a `float[3]`, and a `float3x2`, with the same expected offsets and sizes on both targets.
