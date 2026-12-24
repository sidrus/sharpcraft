using Microsoft.Extensions.Logging;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Commands;
using SharpCraft.Sdk.Messaging;
using SharpCraft.Sdk.Rendering;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Sdk;

/// <summary>
/// The main entry point for interacting with the SharpCraft SDK.
/// </summary>
public interface ISharpCraftSdk
{
    /// <summary>
    /// Gets the registry of LabPBR block materials that block definitions name per face.
    /// </summary>
    IRegistry<BlockMaterial> Materials
    {
        get;
    }

    /// <summary>
    /// Gets the block registry.
    /// </summary>
    IBlockRegistry Blocks
    {
        get;
    }

    /// <summary>
    /// Gets the channel manager for pub/sub communication.
    /// </summary>
    IChannelManager Channels
    {
        get;
    }

    /// <summary>
    /// Gets the command registry.
    /// </summary>
    ICommandRegistry Commands
    {
        get;
    }

    /// <summary>
    /// Gets the world and terrain generation registry.
    /// </summary>
    IRegistry<IWorldGenerator> World
    {
        get;
    }

    /// <summary>
    /// Gets the queue mods use to change blocks in the running world.
    /// </summary>
    IWorldCommandQueue WorldCommands
    {
        get;
    }

    /// <summary>
    /// Gets the HUD registry.
    /// </summary>
    IHudRegistry Huds
    {
        get;
    }

    /// <summary>
    /// Gets the lighting system.
    /// </summary>
    ILightingSystem Lighting
    {
        get;
    }

    /// <summary>
    /// Gets the shared graphics settings state, edited by the settings panel and read by the pipeline.
    /// </summary>
    IGraphicsSettings GraphicsSettings
    {
        get;
    }

    /// <summary>
    /// Gets the factory mods use to create loggers.
    /// </summary>
    ILoggerFactory LoggerFactory
    {
        get;
    }
}