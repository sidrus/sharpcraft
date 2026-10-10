using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using Silk.NET.Windowing;

namespace SharpCraft.Client;

/// <summary>
/// The window, world, SDK and loaded mods shared by the game and its renderer.
/// </summary>
public sealed record GameSession(IWindow Window, World World, ISharpCraftSdk Sdk, ModLoader ModLoader);
