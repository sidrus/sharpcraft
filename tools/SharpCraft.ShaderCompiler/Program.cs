using SharpCraft.Engine.Rhi;
using SharpCraft.ShaderCompiler;

if (args.Length != 4 || args[3] is not ("Debug" or "Release"))
{
    Console.Error.WriteLine("Usage: SharpCraft.ShaderCompiler <manifest> <sourceRoot> <outputDir> <Debug|Release>");
    return 1;
}

var sourceRoot = Path.GetFullPath(args[1]);
var outputDirectory = Directory.CreateDirectory(args[2]).FullName;
var stampPath = Path.Combine(outputDirectory, "shaders.stamp");
(ShaderTarget Target, string Folder, string Extension)[] outputs =
[
    (ShaderTarget.Dxil, "Dxil", ".dxil"),
    (ShaderTarget.Spirv, "Spirv", ".spv")
];

File.Delete(stampPath);
var failed = false;
using var compiler = new DxcShaderCompiler(new ShaderCompilerOptions(sourceRoot, [sourceRoot], args[3] == "Debug"));
foreach (var entry in ShaderManifest.Load(args[0]).Shaders)
{
    foreach (var (target, folder, extension) in outputs)
    {
        var result = compiler.Compile(entry, target);
        foreach (var diagnostic in result.Diagnostics)
        {
            Console.WriteLine(MsBuildDiagnosticFormatter.Format(diagnostic));
        }

        if (result.Bytecode is null)
        {
            failed = true;
            continue;
        }

        var directory = Directory.CreateDirectory(Path.Combine(outputDirectory, folder));
        File.WriteAllBytes(Path.Combine(directory.FullName, entry.Name + extension), result.Bytecode.Code);
    }
}

if (failed)
{
    return 1;
}

File.WriteAllText(stampPath, string.Empty);
return 0;
