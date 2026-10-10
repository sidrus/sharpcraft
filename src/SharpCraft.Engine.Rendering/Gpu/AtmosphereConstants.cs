using System.Numerics;
using System.Runtime.InteropServices;

namespace SharpCraft.Engine.Rendering.Gpu;

/// <summary>
/// The pass constants of the atmosphere LUT passes, mirroring <c>Shared/AtmosphereConstants.hlsli</c>.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct AtmosphereConstants
{
    /// <summary>
    /// The normalized direction toward the sun.
    /// </summary>
    public Vector3 ToSun;

    /// <summary>
    /// The Mie phase asymmetry.
    /// </summary>
    public float MieG;

    /// <summary>
    /// The sun's color times the extraterrestrial illuminance in lux and the pre-exposure, or 0 without a sun.
    /// </summary>
    public Vector3 SunIlluminance;

    /// <summary>
    /// The scale on Rayleigh scattering.
    /// </summary>
    public float RayleighScale;

    /// <summary>
    /// The scale on Mie scattering and extinction.
    /// </summary>
    public float MieScale;

    /// <summary>
    /// The scale on ozone absorption.
    /// </summary>
    public float OzoneScale;

    /// <summary>
    /// The bindless index of the transmittance LUT, or 0 before it exists.
    /// </summary>
    public uint TransmittanceIndex;

    /// <summary>
    /// The bindless index of the multiple-scattering LUT, or 0 before it exists.
    /// </summary>
    public uint MultipleScatteringIndex;
}
