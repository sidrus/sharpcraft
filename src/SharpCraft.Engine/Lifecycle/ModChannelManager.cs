using SharpCraft.Sdk.Messaging;
using System.Collections.Concurrent;

namespace SharpCraft.Engine.Lifecycle;

internal sealed class ModChannelManager(IChannelManager channels) : IChannelManager
{
    private readonly ConcurrentDictionary<ModSubscription, byte> _subscriptions = new();

    public IMessageChannel GetChannel(string name) => new ModMessageChannel(channels.GetChannel(name), this);

    public IDisposable TrackSubscription(IDisposable subscription)
    {
        var tracked = new ModSubscription(subscription, this);
        _subscriptions.TryAdd(tracked, default);
        return tracked;
    }

    public void ForgetSubscription(ModSubscription subscription)
    {
        _subscriptions.TryRemove(subscription, out _);
    }

    public void ReleaseSubscriptions()
    {
        foreach (var subscription in _subscriptions.Keys)
        {
            subscription.Dispose();
        }
    }
}