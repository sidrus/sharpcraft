using SharpCraft.Client.Gameplay;
using SharpCraft.Engine.Physics;
using SharpCraft.Engine.Physics.Motors;
using SharpCraft.Engine.Physics.Sensors.Spatial;
using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk.Blocks;
using SharpCraft.Sdk.Input;
using SharpCraft.Sdk.Numerics;
using SharpCraft.Sdk.Physics;
using SharpCraft.Sdk.Physics.Collision;
using SharpCraft.Sdk.Universe;
using System.Numerics;

namespace SharpCraft.Client.Controllers;

public sealed class LocalPlayerController(PhysicsEntity entity, ICamera camera, World world, IInputProvider inputProvider, IBlockRegistry blocks, Hotbar hotbar) : IPlayer
{
    private const float ReachDistance = 6f;

    private readonly GeospatialSensor _sensor = new();
    private readonly MaterialSensor _material = new(blocks);
    private readonly DefaultPlayerMotor _motor = new();

    /// <summary>
    /// Gets the player's block palette.
    /// </summary>
    public Hotbar Hotbar => hotbar;

    public Transform Transform => entity.Transform;
    public string Name => nameof(LocalPlayerController);
    public string Id { get; } = Guid.NewGuid().ToString();
    public PhysicsEntity Entity => entity;
    IPhysicsEntity IPlayer.Entity => entity;
    public Block BlockBelow => _sensor.LastSense?.BlockBelow ?? default;
    public Block BlockAbove => _sensor.LastSense?.BlockAbove ?? default;
    public bool IsSwimming => _sensor.LastSense?.IsSwimming ?? false;
    public bool IsUnderwater => _sensor.LastSense?.IsSubmerged ?? false;
    public bool IsOnWaterSurface => _sensor.LastSense?.IsOnFluidSurface ?? false;
    public float SubmersionDepth => _sensor.LastSense?.SubmersionDepth ?? 0f;

    public bool IsFlying
    {
        get; set;
    }
    public bool UseDevSpeedBoost { get; set; } = true;

    public bool IsGrounded => _sensor.LastSense?.IsGrounded ?? false;
    public float Friction => _motor.Friction;

    /// <summary>
    /// Gets the current yaw angle in degrees (0 = North, 90 = East).
    /// </summary>
    public float Yaw
    {
        get;
        private set;
    }

    /// <summary>
    /// Gets the current pitch angle in degrees.
    /// </summary>
    public float Pitch => camera is FirstPersonCamera fpc ? fpc.Pitch : (_sensor.LastSense?.Pitch ?? 0f);

    /// <summary>
    /// Gets the yaw angle normalized to [0, 360) degrees.
    /// </summary>
    public float NormalizedYaw => (Yaw % 360 + 360) % 360;

    /// <summary>
    /// Gets the compass heading based on the current yaw.
    /// </summary>
    public string Heading => MathUtils.GetHeading(Yaw);

    /// <summary>
    /// Gets the last movement intent processed by the controller.
    /// </summary>
    public MovementIntent LastIntent
    {
        get;
        private set;
    }

    public void OnUpdate(double deltaTime)
    {
        SensorPass();

        // Gather input and handle look immediately for responsiveness
        HandleLook(inputProvider.GetLookDelta());

        LastIntent = inputProvider.GetMovementIntent(camera.Forward, camera.Right);
        LastIntent = LastIntent with
        {
            IsFlying = IsFlying,
            UseDevSpeedBoost = UseDevSpeedBoost,
        };
    }

    public void OnFixedUpdate(double fixedDeltaTime)
    {
        var deltaTime = (float)fixedDeltaTime;

        _motor.SensorData = _sensor.LastSense;
        _motor.Material = _sensor.LastSense is { } sense ? _material.Sense(sense) : null;
        _motor.ApplyForces(entity, LastIntent, deltaTime);

        entity.Update(deltaTime);
    }

    /// <summary>
    /// Removes the block under the crosshair.
    /// </summary>
    public void BreakBlock()
    {
        if (!VoxelRaycast.TryHit(world, camera.Position, camera.Forward, ReachDistance, out var hit))
        {
            return;
        }

        world.ApplyChange(new BlockChange(new BlockPosition(hit.X, hit.Y, hit.Z), null, new PlayerSource(this)));
    }

    /// <summary>
    /// Places the held block against the face under the crosshair.
    /// </summary>
    public void PlaceBlock()
    {
        if (hotbar.Selected is not { } held)
        {
            return;
        }

        if (!VoxelRaycast.TryHit(world, camera.Position, camera.Forward, ReachDistance, out var hit))
        {
            return;
        }

        var (x, y, z) = hit.Adjacent;
        var bounds = Aabb.FromPositionSize(entity.Position, entity.Size);

        if (!BlockPlacement.CanPlace(world.GetBlock(x, y, z), bounds, x, y, z))
        {
            return;
        }

        world.ApplyChange(new BlockChange(new BlockPosition(x, y, z), held, new PlayerSource(this)));
    }

    private void SensorPass()
    {
        _sensor.Sense(world, entity);

        // Sync _yaw from entity rotation if it's the first time or if external change occurred
        // Rotation is applied as -_yaw, so Heading from sensor (rotation angle) is -_yaw
        var rotationHeading = _sensor.LastSense?.Heading ?? 0f;
        Yaw = -rotationHeading;
    }

    private void HandleLook(LookDelta lookDelta)
    {
        if (lookDelta == default)
        {
            return;
        }

        // Yaw: 0 = North (-Z), 90 = East (+X)
        // Mouse X-offset positive (moving right) should increase yaw (turning East)
        Yaw += lookDelta.Yaw;

        // Apply rotation. 
        // In a right-handed system, a positive rotation around Y moves +Z toward +X.
        // Since Forward is -Z, a positive rotation around Y moves -Z toward -X (West).
        // To make a positive yaw (turning East) work, we need a negative rotation around Y.
        entity.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Yaw * MathF.PI / 180f);

        if (camera is FirstPersonCamera fpc)
        {
            fpc.HandleMouse(0, lookDelta.Pitch);
        }
    }
}