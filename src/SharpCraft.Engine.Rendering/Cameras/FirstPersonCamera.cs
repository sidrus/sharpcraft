using SharpCraft.Sdk.Physics;
using System.Numerics;

namespace SharpCraft.Engine.Rendering.Cameras;

public sealed class FirstPersonCamera(IPhysicsEntity parent, Vector3 offset) : ICamera
{
    public float Pitch
    {
        get; set;
    }
    public float Zoom { get; set; } = 60f;
    public Vector3 Position => parent.Position + offset;
    public Vector3 GetInterpolatedPosition(float alpha) => Vector3.Lerp(parent.PreviousPosition, parent.Position, alpha) + offset;

    public Vector3 Forward => GetForward(1.0f);
    public Vector3 Right => GetRight(1.0f);

    public Vector3 GetForward(float alpha)
    {
        var pitchRad = Pitch * MathF.PI / 180f;
        var rotation = Quaternion.Lerp(parent.PreviousRotation, parent.Rotation, alpha);
        var right = Vector3.Normalize(Vector3.Transform(Vector3.UnitX, rotation));
        var forward = Vector3.Normalize(Vector3.Transform(-Vector3.UnitZ, rotation));
        var pitchRotation = Quaternion.CreateFromAxisAngle(right, pitchRad);
        return Vector3.Transform(forward, pitchRotation);
    }

    public Vector3 GetRight(float alpha)
    {
        var rotation = Quaternion.Lerp(parent.PreviousRotation, parent.Rotation, alpha);
        return Vector3.Normalize(Vector3.Transform(Vector3.UnitX, rotation));
    }

    public Vector3 Up => Vector3.UnitY;

    public Matrix4x4 GetViewMatrix(float alpha = 1.0f)
    {
        var pos = GetInterpolatedPosition(alpha);
        var fwd = GetForward(alpha);
        return Matrix4x4.CreateLookAt(pos, pos + fwd, Up);
    }

    // Reversed-Z infinite-far perspective (research §1, §12.2). Requires
    // glClipControl(LowerLeft, ZeroToOne), a GL_GREATER depth test and a depth clear of 0.0.
    public Matrix4x4 GetProjectionMatrix(float aspect) => ReversedZ.InfinitePerspective(Zoom * MathF.PI / 180f, aspect, 0.1f);

    public void HandleMouse(float xOffset, float yOffset)
    {
        // Pitch: Moving mouse up (negative yOffset in Y-down systems) should look up (increase pitch)
        Pitch = Math.Clamp(Pitch + yOffset, -89f, 89f);
    }
}