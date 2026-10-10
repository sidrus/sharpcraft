using Vortice.Direct3D;
using Vortice.Direct3D12.Shader;
using Vortice.Dxc;
using Vortice.SPIRV.Reflect;
using static Vortice.SPIRV.Reflect.SPIRVReflectApi;

namespace SharpCraft.ShaderCompiler;

/// <summary>
/// Reads the struct members of a <c>ConstantBuffer&lt;T&gt;</c> from compiled DXIL or SPIR-V.
/// </summary>
public static unsafe class ShaderStructReflector
{
    private const int RegisterBytes = 16;

    /// <summary>
    /// Reflects the struct members of a constant buffer in a DXIL container.
    /// </summary>
    /// <param name="dxil">The DXIL container, with its reflection part.</param>
    /// <param name="bufferName">The constant buffer's variable name.</param>
    /// <returns>The struct's members in declaration order.</returns>
    public static IReadOnlyList<ReflectedMember> ReflectDxil(byte[] dxil, string bufferName)
    {
        using var utils = Dxc.CreateDxcUtils();
        using var reflection = CreateReflection(utils, dxil);
        var constantBuffer = reflection.GetConstantBufferByName(bufferName);
        if (constantBuffer.Description.VariableCount != 1)
        {
            throw new InvalidOperationException($"Constant buffer '{bufferName}' holds {constantBuffer.Description.VariableCount} variables instead of one struct.");
        }

        var structType = constantBuffer.GetVariableByIndex(0).VariableType;
        var members = new List<ReflectedMember>((int)structType.Description.MemberCount);
        for (uint i = 0; i < structType.Description.MemberCount; i++)
        {
            var name = structType.GetMemberTypeName(i);
            var description = structType.GetMemberTypeByIndex(i).Description;
            members.Add(new ReflectedMember(name, (int)description.Offset, MeasureDxilMember(name, description)));
        }

        return members;
    }

    /// <summary>
    /// Reflects the struct members of a uniform buffer binding in a SPIR-V module.
    /// </summary>
    /// <param name="spirv">The SPIR-V module.</param>
    /// <param name="bufferName">The constant buffer's variable name.</param>
    /// <returns>The struct's members in declaration order.</returns>
    public static IReadOnlyList<ReflectedMember> ReflectSpirv(byte[] spirv, string bufferName)
    {
        SpvReflectShaderModule module = default;
        spvReflectCreateShaderModule(spirv, &module).CheckResult();
        try
        {
            var block = FindSpirvBlock(&module, bufferName);
            var members = new List<ReflectedMember>((int)block->member_count);
            for (var i = 0; i < block->member_count; i++)
            {
                var member = &block->members[i];
                members.Add(new ReflectedMember(member->Name, (int)member->offset, (int)member->size));
            }

            return members;
        }
        finally
        {
            spvReflectDestroyShaderModule(&module);
        }
    }

    private static ID3D12ShaderReflection CreateReflection(IDxcUtils utils, byte[] dxil)
    {
        fixed (byte* pointer = dxil)
        {
            using var blob = utils.CreateBlob((nint)pointer, (uint)dxil.Length, Dxc.DXC_CP_ACP);
            return utils.CreateReflection<ID3D12ShaderReflection>(blob);
        }
    }

    private static SpvReflectBlockVariable* FindSpirvBlock(SpvReflectShaderModule* module, string bufferName)
    {
        uint count = 0;
        spvReflectEnumerateDescriptorBindings(module, &count, null).CheckResult();
        var pointers = stackalloc SpvReflectDescriptorBinding*[(int)count];
        spvReflectEnumerateDescriptorBindings(module, &count, pointers).CheckResult();

        for (var i = 0; i < count; i++)
        {
            if (pointers[i]->Name == bufferName)
            {
                return &pointers[i]->block;
            }
        }

        throw new InvalidOperationException($"SPIR-V module has no descriptor binding named '{bufferName}'.");
    }

    private static int MeasureDxilMember(string name, ShaderTypeDescription description)
    {
        var componentBytes = description.Type switch
        {
            ShaderVariableType.Float or ShaderVariableType.Int or ShaderVariableType.UInt or ShaderVariableType.Bool => 4,
            ShaderVariableType.Double => 8,
            _ => throw new NotSupportedException($"Member '{name}' has unsupported component type {description.Type}.")
        };

        var elementBytes = description.Class switch
        {
            ShaderVariableClass.Scalar or ShaderVariableClass.Vector => (int)description.ColumnCount * componentBytes,
            ShaderVariableClass.MatrixRows => (int)description.RowCount * RegisterBytes,
            ShaderVariableClass.MatrixColumns => (int)description.ColumnCount * RegisterBytes,
            _ => throw new NotSupportedException($"Member '{name}' has unsupported class {description.Class}.")
        };

        return description.ElementCount switch
        {
            0 => elementBytes,
            _ => (int)description.ElementCount * ((elementBytes + RegisterBytes - 1) / RegisterBytes * RegisterBytes)
        };
    }
}
