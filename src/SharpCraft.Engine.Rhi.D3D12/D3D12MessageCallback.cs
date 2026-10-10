using System.Runtime.InteropServices;
using SharpGen.Runtime;
using Vortice.Direct3D12.Debug;

namespace SharpCraft.Engine.Rhi.D3D12;

/// <summary>
/// Registers the debug layer message callback as an unmanaged entry point whose context is a handle to the reporting device.
/// </summary>
internal static unsafe class D3D12MessageCallback
{
    private const int RegisterSlot = 38;
    private const int UnregisterSlot = 39;

    /// <summary>
    /// Registers the callback on <paramref name="infoQueue"/> with <paramref name="device"/>, a handle to a <see cref="D3D12Device"/>, as its context.
    /// </summary>
    /// <returns>The cookie that unregisters the callback.</returns>
    public static uint Register(ID3D12InfoQueue1 infoQueue, nint device)
    {
        var register = (delegate* unmanaged<nint, delegate* unmanaged<MessageCategory, MessageSeverity, MessageId, sbyte*, void*, void>, MessageCallbackFlags, void*, uint*, int>)ReadSlot(infoQueue, RegisterSlot);
        uint cookie;
        new Result(register(infoQueue.NativePointer, &OnMessage, MessageCallbackFlags.FlagNone, (void*)device, &cookie)).CheckError();
        return cookie;
    }

    /// <summary>
    /// Unregisters the callback that <paramref name="cookie"/> names.
    /// </summary>
    public static void Unregister(ID3D12InfoQueue1 infoQueue, uint cookie)
    {
        var unregister = (delegate* unmanaged<nint, uint, int>)ReadSlot(infoQueue, UnregisterSlot);
        new Result(unregister(infoQueue.NativePointer, cookie)).CheckError();
    }

    private static void* ReadSlot(ID3D12InfoQueue1 infoQueue, int slot) => (*(void***)infoQueue.NativePointer)[slot];

    [UnmanagedCallersOnly]
    private static void OnMessage(MessageCategory _, MessageSeverity severity, MessageId id, sbyte* description, void* context)
    {
        if (GCHandle.FromIntPtr((nint)context).Target is D3D12Device device)
        {
            device.RouteValidationMessage(severity, id, new string(description));
        }
    }
}
