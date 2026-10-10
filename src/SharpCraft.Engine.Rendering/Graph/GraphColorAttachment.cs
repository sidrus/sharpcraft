using System.Numerics;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// A color attachment of a graphics pass.
/// </summary>
/// <param name="Texture">The texture's index in the graph.</param>
/// <param name="MipLevel">The attached mip level.</param>
/// <param name="Load">The load operation.</param>
/// <param name="ClearColor">The clear color used with <see cref="LoadOp.Clear"/>.</param>
public readonly record struct GraphColorAttachment(int Texture, int MipLevel, LoadOp Load, Vector4 ClearColor);
