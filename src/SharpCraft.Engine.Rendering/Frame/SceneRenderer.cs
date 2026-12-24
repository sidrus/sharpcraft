using System.Numerics;
using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Pipeline;
using SharpCraft.Engine.Rendering.ScreenSpace;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds the chunk uploads, occupancy clipmap upload, light clusters, atmosphere LUTs, image-based lighting bake, shadow cascades,
/// depth prepass, ambient occlusion, contact shadows, sky, terrain with the static meshes, aerial perspective, sun, water,
/// volumetrics, temporal antialiasing, auto-exposure, local exposure, bloom, and output transform to a frame's render graph.
/// </summary>
/// <param name="device">The device the frame constants are allocated on.</param>
/// <param name="pipelines">The pipeline cache the passes draw with.</param>
/// <param name="chunks">The chunk meshes, updated and uploaded every frame.</param>
/// <param name="clusters">The per-cluster light lists, culled every frame.</param>
/// <param name="environment">The image-based lighting maps, rebaked whenever the sun moves.</param>
/// <param name="shadowMap">The sun's cascade array, redrawn every frame the sun gives light.</param>
/// <param name="history">The temporal antialiasing history, resolved into every frame temporal antialiasing is on.</param>
/// <param name="exposure">The histogram auto-exposure, which meters every frame.</param>
/// <param name="skyVisibility">The occupancy clipmap the terrain and water trace for sky visibility, updated every frame.</param>
/// <param name="hiZ">The depth pyramid the water's screen-space reflections trace, built in every frame that draws them.</param>
public sealed class SceneRenderer(
    IGpuDevice device,
    PipelineLibrary pipelines,
    GpuChunkMeshStore chunks,
    LightClusters clusters,
    EnvironmentLighting environment,
    ShadowMap shadowMap,
    TemporalHistory history,
    HistogramExposure exposure,
    SkyVisibilityClipmap skyVisibility,
    HiZBuffer hiZ)
{
    private int _frameIndex;
    private Matrix4x4? _previousViewProjection;

    /// <summary>
    /// Updates the chunk meshes and adds the scene passes, which render at <see cref="EffectSettings.RenderScale"/> of the camera's
    /// screen size and leave the tone-mapped scene, upscaled to the whole target, in <paramref name="output"/>.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <param name="graph">The frame's render graph.</param>
    /// <param name="frame">What the frame draws.</param>
    /// <param name="output">The display target, imported by the caller, with the camera's screen size.</param>
    /// <param name="outputFormat">The display target's format.</param>
    /// <returns>The scene color before temporal antialiasing and the depth, which passes the caller adds afterward can read.</returns>
    public SceneTargets AddPasses(RenderGraph graph, SceneFrame frame, TextureRef output, Format outputFormat)
    {
        var outputSize = new Extent2D(frame.Context.Camera.ScreenWidth, frame.Context.Camera.ScreenHeight);
        var context = RenderResolution.Apply(frame.Context);
        var camera = context.Camera;
        var effects = context.Effects;
        var postProcessing = frame.PostProcessing;
        var frameIndex = _frameIndex;
        _frameIndex = (_frameIndex + 1) & int.MaxValue;

        var frameCamera = FrameCamera.Create(camera, frameIndex, effects.UseTaa, _previousViewProjection);

        environment.ScheduleBake(IblBakeInputs.FromContext(context));
        var ibl = new IblMaps(environment.Irradiance, environment.Prefilter, environment.Dfg, EnvironmentLighting.PrefilterMipCount, environment.BakedPreExposure);
        chunks.Update(frame.LoadedChunks);
        var uploaded = ChunkUploadGraphPass.Add(graph, chunks.PrepareUploads());
        var occupancy = skyVisibility.AddUpload(graph, camera.CameraPosition, chunks.MeshedChunks, frame.LoadedChunks);
        GpuChunkMesh[] meshes = [.. chunks.Meshes];
        var clusterViews = clusters.AddPass(graph, new LightClusterFrame(camera.View, camera.Projection, context.Lighting.PointLights ?? []));
        var shadows = SunShadowCascades.Compute(context) is { } cascades ? new ShadowLighting(cascades, shadowMap.View) : null;
        var lighting = new FrameLighting(shadows, ibl, clusterViews, occupancy.Lighting, frameIndex);
        var frameConstants = FrameConstantsUpload.Write(device, FrameConstantsUpload.Create(context, lighting, frameCamera));
        _previousViewProjection = camera.ViewProjection;
        var scene = new ScenePass(graph, pipelines, frameConstants, context);
        var atmosphereLuts = AtmosphereLutGraphPass.Add(scene);
        AddIblBake(graph, atmosphereLuts.SkyView);
        TextureRef? shadowRef = shadows is null ? null : ShadowGraphPass.Add(scene, new ShadowDraw(shadowMap, shadows.Cascades, meshes, uploaded));
        var prepass = DepthPrepassGraphPass.Add(scene, new DepthPrepassDraw(meshes, uploaded, frame.Materials, frame.StaticMeshes));
        TextureRef? ambientOcclusion = effects.UseSsao ? GtaoGraphPass.Add(scene, new GtaoDraw(prepass.Depth, prepass.NormalRoughness, frameIndex)) : null;
        TextureRef? contactShadows = effects.UseContactShadows && shadows is not null
            ? ContactShadowGraphPass.Add(scene, new ContactShadowDraw(prepass.Depth, effects.UseTaa ? frameIndex : 0))
            : null;

        var targets = SkyGraphPass.Add(scene, atmosphereLuts);
        TerrainGraphPass.Add(scene, new TerrainDraw(targets, frame.Materials, meshes, uploaded, clusterViews, shadowRef, frame.StaticMeshes, ambientOcclusion, contactShadows, occupancy.Upload));
        var aerialPerspective = AerialPerspectiveGraphPass.Add(scene, new AerialPerspectiveDraw(targets, atmosphereLuts));
        SunGraphPass.Add(scene, targets);
        WaterGraphPass.Add(scene, new WaterDraw(targets, [.. chunks.WaterMeshes], uploaded, clusterViews, shadowRef, aerialPerspective, occupancy.Upload, hiZ));
        if (postProcessing.VolumetricEnabled && postProcessing.VolumetricIntensity > 0.0f)
        {
            VolumetricGraphPass.Add(
                scene,
                new VolumetricDraw(
                    targets,
                    shadowRef,
                    postProcessing.VolumetricDensity,
                    postProcessing.VolumetricExtinction,
                    postProcessing.VolumetricIntensity,
                    postProcessing.VolumetricSamples,
                    frameIndex));
        }

        var resolved = targets.Color;
        if (effects.UseTaa)
        {
            resolved = TaaGraphPass.Add(scene, new TaaDraw(targets.Color, targets.Depth, history));
        }
        else
        {
            history.Invalidate();
        }

        var exposureViews = exposure.AddPasses(
            graph,
            new ExposureFrame(
                resolved,
                camera.ScreenWidth,
                camera.ScreenHeight,
                context.Exposure.MinEv100,
                context.Exposure.MaxEv100,
                1.0f / context.Lighting.PreExposure,
                ExposureAdaptation.CalculateTimeCoefficient(frame.DeltaSeconds, context.Exposure.AutoExposureSpeed)));
        var localExposure = context.Exposure.LocalExposureStrength > 0.0f ? LocalExposureGraphPass.Add(scene, resolved) : null;
        var bloomDraw = new BloomDraw(resolved, camera.ScreenWidth, camera.ScreenHeight, postProcessing.BloomThreshold, postProcessing.BloomMaxLuminance);
        var bloom = effects.UseBloom && postProcessing.BloomIntensity > 0.0f ? BloomGraphPass.Add(scene, bloomDraw) : null;
        OutputGraphPass.Add(scene, new OutputDraw(resolved, output, outputSize, outputFormat, exposureViews, bloom, postProcessing.BloomIntensity, localExposure));
        return targets;
    }

    private void AddIblBake(RenderGraph graph, TextureRef skyView) =>
        graph.AddPass(
            "IBL bake",
            pass =>
            {
                pass.ReadTexture(skyView, BarrierSync.ComputeShading);
                pass.MarkSideEffects();
            },
            context => environment.Record(context.Commands, context.ResolveBindless(skyView).Value));
}
