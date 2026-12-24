using SharpCraft.CoreMods.Universe;
using SharpCraft.Sdk;
using SharpCraft.Sdk.Commands;
using SharpCraft.Sdk.Resources;
using SharpCraft.Sdk.UI;
using SharpCraft.Sdk.Universe;
using System.Numerics;

namespace SharpCraft.CoreMods.Commands;

internal static class DefaultCommands
{
    public static void Register(ISharpCraftSdk sdk)
    {
        sdk.Commands.RegisterCommand("tp", ctx => HandleTeleport(sdk, ctx));
        sdk.Commands.RegisterCommand("teleport", ctx => HandleTeleport(sdk, ctx));
        sdk.Commands.RegisterCommand("give", ctx => HandleGive(sdk, ctx));
        sdk.Commands.RegisterCommand("gamemode", ctx => HandleGameMode(sdk, ctx));
        sdk.Commands.RegisterCommand("sun", ctx => HandleSun(sdk, ctx));
        sdk.Commands.RegisterCommand("setblock", ctx => HandleSetBlock(sdk, ctx));
    }

    private static void HandleSun(ISharpCraftSdk sdk, CommandContext ctx)
    {
        if (ctx.Args.Count < 1)
        {
            SendChat(sdk, "Usage: /sun <intensity> or /sun color <r> <g> <b>", new Vector4(1, 0.3f, 0.3f, 1));
            return;
        }

        if (ctx.Args[0] == "color" && ctx.Args.Count == 4)
        {
            if (float.TryParse(ctx.Args[1], out var r) &&
                float.TryParse(ctx.Args[2], out var g) &&
                float.TryParse(ctx.Args[3], out var b))
            {
                sdk.Lighting.Sun.Color = new Vector3(r, g, b);
                SendChat(sdk, $"Sun color set to {r}, {g}, {b}", new Vector4(0.3f, 1, 0.3f, 1));
            }
        }
        else if (float.TryParse(ctx.Args[0], out var illuminanceLux))
        {
            sdk.Lighting.Sun.IlluminanceLux = illuminanceLux;
            SendChat(sdk, $"Sun illuminance set to {illuminanceLux} lux", new Vector4(0.3f, 1, 0.3f, 1));
        }
    }

    private static void HandleTeleport(ISharpCraftSdk sdk, CommandContext ctx)
    {
        if (ctx.Player == null)
        {
            return;
        }

        if (ctx.Args.Count != 3)
        {
            SendChat(sdk, "Usage: /teleport <x> <y> <z>", new Vector4(1, 0.3f, 0.3f, 1));
            return;
        }

        if (float.TryParse(ctx.Args[0], out var x) &&
            float.TryParse(ctx.Args[1], out var y) &&
            float.TryParse(ctx.Args[2], out var z))
        {
            ctx.Player.Entity.SetPosition(new Vector3(x, y, z));
            SendChat(sdk, $"Teleported to {x}, {y}, {z}", new Vector4(0.3f, 1, 0.3f, 1));
        }
        else
        {
            SendChat(sdk, "Invalid coordinates", new Vector4(1, 0.3f, 0.3f, 1));
        }
    }

    private static void HandleSetBlock(ISharpCraftSdk sdk, CommandContext ctx)
    {
        if (ctx.Args.Count != 4 ||
            !int.TryParse(ctx.Args[0], out var x) ||
            !int.TryParse(ctx.Args[1], out var y) ||
            !int.TryParse(ctx.Args[2], out var z) ||
            !ResourceLocation.TryParse(ctx.Args[3], out var parsed) ||
            parsed is not { } blockId)
        {
            SendChat(sdk, "Usage: /setblock <x> <y> <z> <namespace:block>", new Vector4(1, 0.3f, 0.3f, 1));
            return;
        }

        var position = new BlockPosition(x, y, z);
        if (blockId == DefaultWorldGenerator.Air)
        {
            sdk.WorldCommands.RemoveBlock(position, ctx.Player);
        }
        else if (!sdk.Blocks.TryGet(blockId, out _))
        {
            SendChat(sdk, $"Unknown block {blockId}", new Vector4(1, 0.3f, 0.3f, 1));
            return;
        }
        else
        {
            sdk.WorldCommands.PlaceBlock(position, blockId, ctx.Player);
        }

        SendChat(sdk, $"Setting {x}, {y}, {z} to {blockId}", new Vector4(0.3f, 1, 0.3f, 1));
    }

    private static void HandleGive(ISharpCraftSdk sdk, CommandContext ctx)
    {
        SendChat(sdk, "The /give command is not yet implemented.", new Vector4(1, 1, 0, 1));
    }

    private static void HandleGameMode(ISharpCraftSdk sdk, CommandContext ctx)
    {
        SendChat(sdk, "The /gamemode command is not yet implemented.", new Vector4(1, 1, 0, 1));
    }

    private static void SendChat(ISharpCraftSdk sdk, string text, Vector4 color)
    {
        sdk.Channels.GetChannel("chat").Publish(new ChatMessage(text, color));
    }
}