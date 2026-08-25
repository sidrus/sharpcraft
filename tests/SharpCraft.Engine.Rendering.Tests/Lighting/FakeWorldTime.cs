using SharpCraft.Sdk.Universe;

namespace SharpCraft.Engine.Rendering.Tests.Lighting;

/// <summary>Sets the solar angle directly, which the real clock only reaches by advancing time.</summary>
internal sealed class FakeWorldTime : IWorldTime
{
    public float Time
    {
        get; set;
    }

    public float DayDurationInMinutes { get; set; } = 20.0f;

    public bool IsPaused
    {
        get; set;
    }

    public float SunAngle
    {
        get; set;
    }

    public string FormattedTime => string.Empty;

    public float NormalizedTime
    {
        get; set;
    }
}
