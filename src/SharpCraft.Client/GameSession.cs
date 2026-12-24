using SharpCraft.Engine.Lifecycle;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Jobs;
using Silk.NET.Windowing;

namespace SharpCraft.Client;

/// <summary>
/// The window, world, queued world changes, SDK, loaded mods and job scheduler shared by the game and its renderer.
/// </summary>
public sealed record GameSession(IWindow Window, World World, WorldCommandQueue WorldCommands, ISharpCraftSdk Sdk, ModLoader ModLoader, IJobScheduler Jobs);
