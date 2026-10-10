using SharpCraft.Engine.Rendering.Gpu;
using SharpCraft.Engine.Rendering.Graph;
using SharpCraft.Engine.Rhi;

namespace SharpCraft.Engine.Rendering.Frame;

/// <summary>
/// Adds atmosphere LUT passes to a frame's graph, each pushing the frame's <see cref="AtmosphereConstants"/> with the indices of the LUTs it samples.
/// </summary>
/// <param name="scene">The frame's scene inputs.</param>
internal sealed class AtmosphereLutRecorder(ScenePass scene)
{
    private readonly AtmosphereConstants _constants = AtmosphereLutGraphPass.CreateConstants(scene.Context);

    /// <summary>
    /// Adds one LUT pass.
    /// </summary>
    /// <param name="lut">The pass to add.</param>
    /// <param name="reads">The earlier LUTs the pass samples, the transmittance first and the multiple scattering second.</param>
    /// <returns>The new LUT.</returns>
    public TextureRef Add(AtmosphereLutPass lut, TextureRef[] reads)
    {
        var target = default(TextureRef);
        scene.Graph.AddPass(
            lut.Name,
            pass =>
            {
                target = pass.CreateTexture(lut.TextureName, lut.Desc);
                foreach (var read in reads)
                {
                    pass.ReadTexture(read);
                }

                pass.WriteColor(target, LoadOp.DontCare);
            },
            context =>
            {
                var constants = _constants with
                {
                    TransmittanceIndex = reads.Length > 0 ? context.ResolveBindless(reads[0]).Value : 0,
                    MultipleScatteringIndex = reads.Length > 1 ? context.ResolveBindless(reads[1]).Value : 0
                };
                context.Commands.SetPipeline(scene.Pipelines.Get(lut.Pipeline));
                context.Commands.PushConstants(constants);
                context.Commands.Draw(3, 1, 0, 0);
            });
        return target;
    }
}
