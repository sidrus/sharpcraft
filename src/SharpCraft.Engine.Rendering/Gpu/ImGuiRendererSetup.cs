using RhiFormat = SharpCraft.Engine.Rhi.Format;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// What <see cref="ImGuiRenderer"/> needs to build its pipeline.
/// </summary>
/// <param name="Shaders">The compiled shaders for the device's backend.</param>
/// <param name="TargetFormat">The format of the color target ImGui draws into.</param>
public sealed record ImGuiRendererSetup(ShaderLibrary Shaders, RhiFormat TargetFormat);
