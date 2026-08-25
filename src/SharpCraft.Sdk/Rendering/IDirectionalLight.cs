using System.Numerics;

namespace SharpCraft.Sdk.Rendering;

/// <summary>A distant light source, measured on a surface facing it.</summary>
public interface IDirectionalLight
{
    Vector3 Color
    {
        get; set;
    }

    /// <summary>Illuminance in lux on a surface facing the light.</summary>
    float IlluminanceLux
    {
        get; set;
    }

    Vector3 Direction
    {
        get; set;
    }
}
