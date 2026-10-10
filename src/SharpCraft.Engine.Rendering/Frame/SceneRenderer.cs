using SharpCraft.Engine.Rendering.Exposure;
using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rendering.IBL;
using SharpCraft.Engine.Rendering.Lighting;
using SharpCraft.Engine.Rendering.Shadows;
using SharpCraft.Engine.Rendering.SkyVisibility;
using SharpCraft.Engine.Rendering.Temporal;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds the chunk uploads, occupancy clipmap upload, light clusters, atmosphere LUTs, image-based lighting bake, shadow cascades,
/// ambient occlusion, sky, terrain with the static meshes, aerial perspective, sun, water, volumetrics, temporal antialiasing,
/// auto-exposure, local exposure, bloom, and output transform to a frame's render graph.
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
public sealed class SceneRenderer(
    IGpuDevice device,
    PipelineLibrary pipelines,
    GpuChunkMeshStore chunks,
    LightClusters clusters,
    EnvironmentLighting environment,
    ShadowMap shadowMap,
    TemporalHistory history,
    HistogramExposure exposure,
    SkyVisibilityClipmap skyVisibility)
{
    private int _frameIndex;

    /// <summary>
    /// Updates the chunk meshes and adds the scene passes, which leave the tone-mapped scene in <paramref name="output"/>.
    /// Call between <see cref="IGpuDevice.BeginFrame"/> and <see cref="IGpuDevice.EndFrame"/>.
    /// </summary>
    /// <param name="graph">The frame's render graph.</param>
    /// <param name="frame">What the frame draws.</param>
    /// <param name="output">The display target, imported by the caller, with the camera's screen size.</param>
    /// <param name="outputFormat">The display target's format.</param>
    /// <returns>The scene color before temporal antialiasing and the depth, which passes the caller adds afterward can read.</returns>
    public SceneTargets AddPasses(RenderGraph graph, SceneFrame frame, TextureRef output, Format outputFormat)
    {
        var context = frame.Context;
        var camera = context.Camera;
        var effects = context.Effects;
        var postProcessing = frame.PostProcessing;
        var frameIndex = _frameIndex;
        _frameIndex = (_frameIndex + 1) & int.MaxValue;

        var projection = effects.UseTaa
            ? TemporalJitter.Apply(camera.Projection, TemporalJitter.CalculateOffset(frameIndex, camera.ScreenWidth, camera.ScreenHeight))
            : camera.Projection;
        var viewProjection = camera.View * projection;

        environment.ScheduleBake(IblBakeInputs.FromContext(context));
        var ibl = new IblMaps(environment.Irradiance, environment.Prefilter, environment.Dfg, EnvironmentLighting.PrefilterMipCount, environment.BakedPreExposure);
        chunks.Update(frame.LoadedChunks);
        var uploaded = ChunkUploadGraphPass.Add(graph, chunks.PrepareUploads());
        var occupancy = skyVisibility.AddUpload(graph, camera.CameraPosition, chunks.MeshedChunks, frame.LoadedChunks);
        GpuChunkMesh[] meshes = [.. chunks.Meshes];
        var clusterViews = clusters.AddPass(graph, new LightClusterFrame(camera.View, camera.Projection, context.Lighting.PointLights ?? []));
        var shadows = SunShadowCascades.Compute(context) is { } cascades ? new ShadowLighting(cascades, shadowMap.View) : null;
        var constants = FrameConstantsUpload.Create(context, new FrameLighting(shadows, ibl, clusterViews, occupancy.Lighting), viewProjection);
        constants.FrameIndex = effects.UseTaa ? (uint)frameIndex : 0;
        var frameConstants = FrameConstantsUpload.Write(device, constants);
        var scene = new ScenePass(graph, pipelines, frameConstants, context);
        var atmosphereLuts = AtmosphereLutGraphPass.Add(scene);
        AddIblBake(graph, atmosphereLuts.SkyView);
        TextureRef? shadowRef = shadows is null ? null : ShadowGraphPass.Add(scene, new ShadowDraw(shadowMap, shadows.Cascades, meshes, uploaded));
        TextureRef? ambientOcclusion = null;
        if (effects.UseSsao)
        {
            var prepassDepth = DepthPrepassGraphPass.Add(scene, new DepthPrepassDraw(meshes, uploaded, frame.Materials.Albedo));
            ambientOcclusion = GtaoGraphPass.Add(scene, new GtaoDraw(prepassDepth, frameIndex));
        }

        var targets = SkyGraphPass.Add(scene, atmosphereLuts);
        TerrainGraphPass.Add(scene, new TerrainDraw(targets, frame.Materials, meshes, uploaded, clusterViews, shadowRef, frame.StaticMeshes, ambientOcclusion, occupancy.Upload));
        var aerialPerspective = AerialPerspectiveGraphPass.Add(scene, new AerialPerspectiveDraw(targets, atmosphereLuts));
        SunGraphPass.Add(scene, targets);
        WaterGraphPass.Add(scene, new WaterDraw(targets, [.. chunks.WaterMeshes], uploaded, clusterViews, shadowRef, aerialPerspective, occupancy.Upload));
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
        OutputGraphPass.Add(scene, new OutputDraw(resolved, output, outputFormat, exposureViews, bloom, postProcessing.BloomIntensity, localExposure));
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
