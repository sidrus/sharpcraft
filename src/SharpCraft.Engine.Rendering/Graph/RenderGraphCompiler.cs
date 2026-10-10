namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Compiles a render graph description into culled passes, barrier batches, and transient lifetimes.
/// </summary>
public static class RenderGraphCompiler
{
    /// <summary>
    /// Compiles a graph description. The function is pure and has no GPU dependency.
    /// </summary>
    public static CompiledGraph Compile(GraphDescription description)
    {
        var survivors = PassCulling.FindSurvivors(description);
        var tracker = new ResourceStateTracker(description);
        var passes = new List<CompiledPass>();

        foreach (var pass in survivors.Select(index => description.Passes[index]))
        {
            passes.Add(new CompiledPass(pass.Name, tracker.Transition(pass), null, pass.Execute));
        }

        var end = tracker.Finish();
        return new CompiledGraph(passes, end.Barriers, [], [], end.Textures, end.Buffers);
    }
}
