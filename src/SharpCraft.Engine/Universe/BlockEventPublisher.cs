using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Messaging;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Universe;

/// <summary>
/// Turns world block changes into the events mods subscribe to.
/// </summary>
public sealed class BlockEventPublisher(IBlockRegistry blocks, IChannelManager channels)
{
    private readonly IMessageChannel _channel = channels.GetChannel(WorldChannels.Blocks);

    /// <summary>
    /// Publishes the events for one block change.
    /// </summary>
    public void PublishTransition(BlockTransition transition)
    {
        if (transition.Previous.Id == transition.Current.Id)
        {
            return;
        }

        if (blocks.GetById(transition.Previous.Id) is { } removed)
        {
            _channel.Publish(new BlockRemoved(transition.Position, removed.Id, transition.Source));
        }

        if (blocks.GetById(transition.Current.Id) is { } placed)
        {
            _channel.Publish(new BlockPlaced(transition.Position, placed.Id, transition.Source));
        }
    }
}