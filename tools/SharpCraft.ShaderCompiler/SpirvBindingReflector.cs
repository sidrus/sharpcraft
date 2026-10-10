using SharpCraft.Engine.Rhi;
using Vortice.SPIRV.Reflect;
using static Vortice.SPIRV.Reflect.SPIRVReflectApi;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Reads the descriptor bindings and push-constant block of a SPIR-V module.
/// </summary>
internal static unsafe class SpirvBindingReflector
{
    /// <summary>
    /// Reflects a SPIR-V module into the layout the binding-model validator checks.
    /// </summary>
    /// <param name="spirv">The SPIR-V module.</param>
    /// <returns>The module's bindings and push-constant block.</returns>
    public static ShaderBindingLayout Reflect(byte[] spirv)
    {
        SpvReflectShaderModule module = default;
        spvReflectCreateShaderModule(spirv, &module).CheckResult();
        try
        {
            var (pushConstantBytes, pushConstantName) = ReflectPushConstants(&module);
            return new ShaderBindingLayout(ReflectBindings(&module), pushConstantBytes, pushConstantName);
        }
        finally
        {
            spvReflectDestroyShaderModule(&module);
        }
    }

    private static List<ReflectedBinding> ReflectBindings(SpvReflectShaderModule* module)
    {
        uint count = 0;
        spvReflectEnumerateDescriptorBindings(module, &count, null).CheckResult();
        var pointers = stackalloc SpvReflectDescriptorBinding*[(int)count];
        spvReflectEnumerateDescriptorBindings(module, &count, pointers).CheckResult();

        var bindings = new List<ReflectedBinding>((int)count);
        for (var i = 0; i < count; i++)
        {
            var binding = pointers[i];
            bindings.Add(new ReflectedBinding(binding->set, binding->binding, ToDescriptorKind(binding->descriptor_type), binding->Name));
        }

        return bindings;
    }

    private static (int Bytes, string Name) ReflectPushConstants(SpvReflectShaderModule* module)
    {
        uint count = 0;
        spvReflectEnumeratePushConstantBlocks(module, &count, null).CheckResult();
        var pointers = stackalloc SpvReflectBlockVariable*[(int)count];
        spvReflectEnumeratePushConstantBlocks(module, &count, pointers).CheckResult();

        var largest = (Bytes: 0, Name: string.Empty);
        for (var i = 0; i < count; i++)
        {
            var block = pointers[i];
            if (block->size > largest.Bytes)
            {
                largest = ((int)block->size, block->Name);
            }
        }

        return largest;
    }

    private static DescriptorKind ToDescriptorKind(SpvReflectDescriptorType type) => type switch
    {
        SpvReflectDescriptorType.SampledImage => DescriptorKind.SampledImage,
        SpvReflectDescriptorType.StorageImage => DescriptorKind.StorageImage,
        SpvReflectDescriptorType.StorageBuffer => DescriptorKind.StorageBuffer,
        SpvReflectDescriptorType.Sampler => DescriptorKind.Sampler,
        SpvReflectDescriptorType.UniformBuffer => DescriptorKind.UniformBuffer,
        _ => DescriptorKind.Other
    };
}
