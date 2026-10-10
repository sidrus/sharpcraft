using SharpCraft.Engine.Rendering.Cameras;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Universe;
using SharpCraft.Sdk;
using Silk.NET.Maths;
using System.Numerics;

namespace SharpCraft.Client.Rendering;

/// <summary>
/// Builds a frame's <see cref="RenderContext"/> from the game state both renderers share.
/// </summary>
/// <param name="world">The world, which decides whether the camera is underwater and how far fog reaches.</param>
/// <param name="sdk">The SDK holding the lighting system and the graphics settings.</param>
public sealed class GameRenderContextBuilder(World world, ISharpCraftSdk sdk)
{
    private static readonly Vector3 _underwaterFog = new(0.0f, 0.4f, 0.8f);
    private static readonly Vector3 _skyFog = new(0.53f, 0.81f, 0.92f);
    private static readonly AtmosphereSettings _defaultAtmosphere = new(1.0f, 1.0f, 1.0f, 0.8f);

    private readonly LightingSystem _lighting = (LightingSystem)sdk.Lighting;

    /// <summary>
    /// Builds the render context for one frame with the default atmosphere, pre-exposed by <paramref name="adaptedExposure"/> when it is positive and finite.
    /// </summary>
    /// <param name="frame">The camera and interpolation alpha.</param>
    /// <param name="screenSize">The render target size in pixels, which also sets the projection's aspect ratio.</param>
    /// <param name="adaptedExposure">The adapted exposure of the latest completed frame, or null before one exists.</param>
    public RenderContext Build(GameFrame frame, Vector2D<int> screenSize, float? adaptedExposure)
    {
        var camera = frame.Camera;
        var alpha = frame.InterpolationAlpha;

        var cameraPosition = (camera as FirstPersonCamera)?.GetInterpolatedPosition(alpha) ?? camera.Position;
        var block = world.GetBlock((int)Math.Floor(cameraPosition.X), (int)Math.Floor(cameraPosition.Y), (int)Math.Floor(cameraPosition.Z));
        var isUnderwater = block.IsFluid;

        var sun = _lighting.Sun;
        var sunElevation = Sun.ElevationOf(sun.Direction);
        var fogColor = (isUnderwater ? _underwaterFog : _skyFog) * Photometry.LambertianLuminance(
            DaylightModel.HorizontalIlluminance(sunElevation),
            cosIncidence: 1.0f,
            albedo: 1.0f);

        return RenderContextBuilder.Build(
            view: camera.GetViewMatrix(alpha),
            projection: camera.GetProjectionMatrix((float)screenSize.X / screenSize.Y),
            cameraPosition: cameraPosition,
            fogColor: fogColor,
            viewDistance: world.Size * World.ChunkSize,
            screenWidth: screenSize.X,
            screenHeight: screenSize.Y,
            sun: new DirectionalLightData(sun.Direction, sun.Color, sun.IlluminanceLux),
            pointLights: [.. _lighting.GetActivePointLights()],
            isUnderwater: isUnderwater,
            time: _lighting.WorldTime?.Time ?? 0f,
            settings: sdk.GraphicsSettings,
            atmosphereRayleigh: _defaultAtmosphere.RayleighScale,
            atmosphereMie: _defaultAtmosphere.MieScale,
            atmosphereOzone: _defaultAtmosphere.OzoneScale,
            atmosphereMieG: _defaultAtmosphere.MieG,
            adaptedExposure: adaptedExposure);
    }
}
