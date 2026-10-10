namespace SharpCraft.Engine.Rendering.Graph;

/// <summary>
/// Compiles a render graph description into culled passes, barrier batches, and transient lifetimes.
/// </summary>
public static class RenderGraphCompiler
{
    private static readonly GraphBarriers _noBarriers = new([], []);

    /// <summary>
    /// Compiles a graph description. The function is pure and has no GPU dependency.
    /// </summary>
    public static CompiledGraph Compile(GraphDescription description)
    {
        var survivors = PassCulling.FindSurvivors(description);
        var passes = survivors
            .Select(index => description.Passes[index])
            .Select(pass => new CompiledPass(pass.Name, _noBarriers, null, pass.Execute))
            .ToList();
        return new CompiledGraph(passes, _noBarriers, [], [], [], []);
    }
}
