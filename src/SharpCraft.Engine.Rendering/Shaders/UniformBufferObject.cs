namespace SharpCraft.Engine.Rendering.Shaders;

public sealed unsafe class UniformBufferObject<T> : IDisposable where T : unmanaged
{
    private readonly GL _gl;
    private readonly uint _handle;

    public UniformBufferObject(GL gl, uint bindingPoint)
    {
        _gl = gl;
        _handle = _gl.GenBuffer();

        _gl.BindBuffer(BufferTargetARB.UniformBuffer, _handle);
        _gl.BufferData(BufferTargetARB.UniformBuffer, (nuint)sizeof(T), null, BufferUsageARB.DynamicDraw);
        _gl.BindBufferBase(BufferTargetARB.UniformBuffer, bindingPoint, _handle);
        _gl.BindBuffer(BufferTargetARB.UniformBuffer, 0);
    }

    public void Update(T data)
    {
        _gl.BindBuffer(BufferTargetARB.UniformBuffer, _handle);
        _gl.BufferSubData(BufferTargetARB.UniformBuffer, 0, (nuint)sizeof(T), &data);
        _gl.BindBuffer(BufferTargetARB.UniformBuffer, 0);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _gl.DeleteBuffer(_handle);
        _disposed = true;
    }

    private bool _disposed;
}