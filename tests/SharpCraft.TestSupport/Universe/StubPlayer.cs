using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.Universe;

namespace SharpCraft.TestSupport.Universe;

/// <summary>
/// A player that only stands for an identity, for tests that check who a change is credited to.
/// </summary>
public sealed class StubPlayer : IPlayer
{
    public IPhysicsEntity Entity => throw new NotSupportedException();

    public string Heading => string.Empty;

    public float Yaw => 0f;

    public float NormalizedYaw => 0f;

    public float Pitch => 0f;

    public bool IsGrounded => false;

    public bool IsFlying { get; set; }

    public bool IsSwimming => false;

    public bool IsUnderwater => false;

    public float Friction => 0f;

    public bool UseDevSpeedBoost { get; set; }
}