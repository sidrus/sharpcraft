namespace SharpCraft.Engine.Lifecycle;

internal sealed class ModSubscription(IDisposable subscription, ModChannelManager owner) : IDisposable
{
    public void Dispose()
    {
        subscription.Dispose();
        owner.ForgetSubscription(this);
    }
}