using SharpCraft.Sdk.Messaging;

namespace SharpCraft.Engine.Lifecycle;

internal sealed class ModMessageChannel(IMessageChannel channel, ModChannelManager owner) : IMessageChannel
{
    public string Name => channel.Name;

    public void Publish(object message)
    {
        channel.Publish(message);
    }

    public IDisposable Subscribe<T>(Action<T> handler) => owner.TrackSubscription(channel.Subscribe(handler));
}