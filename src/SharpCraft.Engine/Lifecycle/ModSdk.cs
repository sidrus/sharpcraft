using Microsoft.Extensions.Logging;
using SharpCraft.Engine.UI;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Commands;
using SharpCraft.Sdk.Messaging;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Lifecycle;

/// <summary>
/// One mod's view of the SDK, which ties the mod's subscriptions, world changes, and HUDs to that mod.
/// </summary>
public sealed class ModSdk(string modId, ISharpCraftSdk host, WorldCommandQueue worldCommands, HudRegistry huds) : ISharpCraftSdk
{
    private readonly ModChannelManager _channels = new(host.Channels);

    public IRegistry<BlockMaterial> Materials => host.Materials;

    public IBlockRegistry Blocks => host.Blocks;

    public IChannelManager Channels => _channels;

    public ICommandRegistry Commands => host.Commands;

    public IRegistry<IWorldGenerator> World => host.World;

    public IWorldCommandQueue WorldCommands { get; } = new ModWorldCommandQueue(modId, worldCommands);

    public IHudRegistry Huds => field ??= new ModHudRegistry(huds, this);

    public ILightingSystem Lighting => host.Lighting;

    public IGraphicsSettings GraphicsSettings => host.GraphicsSettings;

    public ILoggerFactory LoggerFactory => host.LoggerFactory;

    /// <summary>
    /// Removes every channel subscription the mod still holds.
    /// </summary>
    public void ReleaseSubscriptions()
    {
        _channels.ReleaseSubscriptions();
    }
}