using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The one binding model every pipeline shares: the resource and sampler heap set, the constant buffer set, and the pipeline layout.
/// </summary>
internal sealed unsafe class VulkanBindingModel
{
    /// <summary>
    /// The resource heap's descriptor count.
    /// </summary>
    public const int ResourceHeapSize = 262_144;

    /// <summary>
    /// The largest pass constants block in bytes.
    /// </summary>
    public const int PushConstantSize = 64;

    private const uint SamplerCount = 6;

    private static readonly VkDescriptorType[] _mutableTypes =
    [
        VkDescriptorType.SampledImage,
        VkDescriptorType.StorageImage,
        VkDescriptorType.StorageBuffer
    ];

    private readonly VkDeviceApi _api;
    private readonly VkSampler[] _samplers;
    private readonly VkDescriptorSetLayout _heapLayout;
    private readonly VkDescriptorSetLayout _constantLayout;
    private readonly VkDescriptorPool _pool;
    private readonly VkDescriptorSet _heapSet;
    private readonly VkDescriptorSet _constantSet;

    /// <summary>
    /// Creates the sampler table, both set layouts, the pool, both sets, and the pipeline layout.
    /// </summary>
    /// <param name="api">The device functions.</param>
    /// <param name="limits">The device limits.</param>
    public VulkanBindingModel(VkDeviceApi api, VkPhysicalDeviceLimits limits)
    {
        _api = api;
        _samplers = CreateSamplers(limits.maxSamplerAnisotropy);
        _heapLayout = CreateHeapLayout();
        _constantLayout = CreateConstantLayout();
        _pool = CreatePool();
        _heapSet = AllocateSet(_heapLayout);
        _constantSet = AllocateSet(_constantLayout);
        PipelineLayout = CreatePipelineLayout();
        ConstantBufferRange = Math.Min(ushort.MaxValue + 1u, limits.maxUniformBufferRange);
    }

    /// <summary>
    /// The pipeline layout every graphics and compute pipeline uses.
    /// </summary>
    public VkPipelineLayout PipelineLayout { get; }

    /// <summary>
    /// The byte range the constant buffer descriptor covers from its dynamic offset.
    /// </summary>
    public uint ConstantBufferRange { get; }

    /// <summary>
    /// Writes a sampled image view into a resource heap slot.
    /// </summary>
    public void WriteSampledImage(BindlessIndex index, VkImageView view)
    {
        var image = new VkDescriptorImageInfo { imageView = view, imageLayout = VkImageLayout.ShaderReadOnlyOptimal };
        var write = DescribeHeapWrite(index, VkDescriptorType.SampledImage);
        write.pImageInfo = &image;
        _api.vkUpdateDescriptorSets(1, &write, 0, null);
    }

    /// <summary>
    /// Writes a storage image view in the general layout into a resource heap slot.
    /// </summary>
    public void WriteStorageImage(BindlessIndex index, VkImageView view)
    {
        var image = new VkDescriptorImageInfo { imageView = view, imageLayout = VkImageLayout.General };
        var write = DescribeHeapWrite(index, VkDescriptorType.StorageImage);
        write.pImageInfo = &image;
        _api.vkUpdateDescriptorSets(1, &write, 0, null);
    }

    /// <summary>
    /// Writes a storage buffer range into a resource heap slot.
    /// </summary>
    public void WriteStorageBuffer(BindlessIndex index, VkDescriptorBufferInfo range)
    {
        var write = DescribeHeapWrite(index, VkDescriptorType.StorageBuffer);
        write.pBufferInfo = &range;
        _api.vkUpdateDescriptorSets(1, &write, 0, null);
    }

    /// <summary>
    /// Points the constant buffer descriptor at the start of the upload ring.
    /// </summary>
    public void WriteConstantBuffer(VkBuffer uploadRing)
    {
        var range = new VkDescriptorBufferInfo { buffer = uploadRing, offset = 0, range = ConstantBufferRange };
        var write = new VkWriteDescriptorSet
        {
            dstSet = _constantSet,
            dstBinding = 0,
            descriptorCount = 1,
            descriptorType = VkDescriptorType.UniformBufferDynamic,
            pBufferInfo = &range
        };
        _api.vkUpdateDescriptorSets(1, &write, 0, null);
    }

    /// <summary>
    /// Binds both sets for graphics and compute with the constant buffer at a ring offset.
    /// </summary>
    public void Bind(VkCommandBuffer commands, uint constantOffset)
    {
        var sets = stackalloc VkDescriptorSet[] { _heapSet, _constantSet };
        _api.vkCmdBindDescriptorSets(commands, VkPipelineBindPoint.Graphics, PipelineLayout, 0, 2, sets, 1, &constantOffset);
        _api.vkCmdBindDescriptorSets(commands, VkPipelineBindPoint.Compute, PipelineLayout, 0, 2, sets, 1, &constantOffset);
    }

    /// <summary>
    /// Rebinds the constant buffer set for graphics and compute at a ring offset.
    /// </summary>
    public void BindConstantBuffer(VkCommandBuffer commands, uint constantOffset)
    {
        var set = _constantSet;
        _api.vkCmdBindDescriptorSets(commands, VkPipelineBindPoint.Graphics, PipelineLayout, 1, 1, &set, 1, &constantOffset);
        _api.vkCmdBindDescriptorSets(commands, VkPipelineBindPoint.Compute, PipelineLayout, 1, 1, &set, 1, &constantOffset);
    }

    /// <summary>
    /// Destroys every object the binding model created.
    /// </summary>
    public void Destroy()
    {
        _api.vkDestroyPipelineLayout(PipelineLayout);
        _api.vkDestroyDescriptorPool(_pool);
        _api.vkDestroyDescriptorSetLayout(_constantLayout);
        _api.vkDestroyDescriptorSetLayout(_heapLayout);
        foreach (var sampler in _samplers)
        {
            _api.vkDestroySampler(sampler);
        }
    }

    private VkSampler[] CreateSamplers(float maxAnisotropy)
    {
        var descriptions = VulkanSamplerTable.CreateDescriptions(maxAnisotropy);
        var samplers = new VkSampler[descriptions.Length];
        for (var slot = 0; slot < descriptions.Length; slot++)
        {
            _api.vkCreateSampler(in descriptions[slot], null, out samplers[slot]).Check();
        }

        return samplers;
    }

    private VkDescriptorSetLayout CreateHeapLayout()
    {
        fixed (VkDescriptorType* mutableTypes = _mutableTypes)
        fixed (VkSampler* samplers = _samplers)
        {
            var typeLists = stackalloc VkMutableDescriptorTypeListEXT[]
            {
                new VkMutableDescriptorTypeListEXT { descriptorTypeCount = (uint)_mutableTypes.Length, pDescriptorTypes = mutableTypes },
                default
            };
            var mutableInfo = new VkMutableDescriptorTypeCreateInfoEXT
            {
                mutableDescriptorTypeListCount = 2,
                pMutableDescriptorTypeLists = typeLists
            };
            var bindingFlags = stackalloc VkDescriptorBindingFlags[]
            {
                VkDescriptorBindingFlags.PartiallyBound | VkDescriptorBindingFlags.UpdateAfterBind,
                VkDescriptorBindingFlags.None
            };
            var flagsInfo = new VkDescriptorSetLayoutBindingFlagsCreateInfo
            {
                pNext = &mutableInfo,
                bindingCount = 2,
                pBindingFlags = bindingFlags
            };
            var bindings = stackalloc VkDescriptorSetLayoutBinding[]
            {
                new VkDescriptorSetLayoutBinding
                {
                    binding = 0,
                    descriptorType = VkDescriptorType.MutableEXT,
                    descriptorCount = ResourceHeapSize,
                    stageFlags = VkShaderStageFlags.All
                },
                new VkDescriptorSetLayoutBinding
                {
                    binding = 1,
                    descriptorType = VkDescriptorType.Sampler,
                    descriptorCount = SamplerCount,
                    stageFlags = VkShaderStageFlags.All,
                    pImmutableSamplers = samplers
                }
            };
            var layoutInfo = new VkDescriptorSetLayoutCreateInfo
            {
                pNext = &flagsInfo,
                flags = VkDescriptorSetLayoutCreateFlags.UpdateAfterBindPool,
                bindingCount = 2,
                pBindings = bindings
            };
            _api.vkCreateDescriptorSetLayout(&layoutInfo, null, out var layout).Check();
            return layout;
        }
    }

    private VkDescriptorSetLayout CreateConstantLayout()
    {
        var binding = new VkDescriptorSetLayoutBinding
        {
            binding = 0,
            descriptorType = VkDescriptorType.UniformBufferDynamic,
            descriptorCount = 1,
            stageFlags = VkShaderStageFlags.All
        };
        var layoutInfo = new VkDescriptorSetLayoutCreateInfo
        {
            bindingCount = 1,
            pBindings = &binding
        };
        _api.vkCreateDescriptorSetLayout(&layoutInfo, null, out var layout).Check();
        return layout;
    }

    private VkDescriptorPool CreatePool()
    {
        fixed (VkDescriptorType* mutableTypes = _mutableTypes)
        {
            var typeLists = stackalloc VkMutableDescriptorTypeListEXT[]
            {
                new VkMutableDescriptorTypeListEXT { descriptorTypeCount = (uint)_mutableTypes.Length, pDescriptorTypes = mutableTypes },
                default,
                default
            };
            var mutableInfo = new VkMutableDescriptorTypeCreateInfoEXT
            {
                mutableDescriptorTypeListCount = 3,
                pMutableDescriptorTypeLists = typeLists
            };
            var sizes = stackalloc VkDescriptorPoolSize[]
            {
                new VkDescriptorPoolSize { type = VkDescriptorType.MutableEXT, descriptorCount = ResourceHeapSize },
                new VkDescriptorPoolSize { type = VkDescriptorType.Sampler, descriptorCount = SamplerCount },
                new VkDescriptorPoolSize { type = VkDescriptorType.UniformBufferDynamic, descriptorCount = 1 }
            };
            var poolInfo = new VkDescriptorPoolCreateInfo
            {
                pNext = &mutableInfo,
                flags = VkDescriptorPoolCreateFlags.UpdateAfterBind,
                maxSets = 2,
                poolSizeCount = 3,
                pPoolSizes = sizes
            };
            _api.vkCreateDescriptorPool(&poolInfo, null, out var pool).Check();
            return pool;
        }
    }

    private VkDescriptorSet AllocateSet(VkDescriptorSetLayout layout)
    {
        var allocateInfo = new VkDescriptorSetAllocateInfo
        {
            descriptorPool = _pool,
            descriptorSetCount = 1,
            pSetLayouts = &layout
        };
        VkDescriptorSet set;
        _api.vkAllocateDescriptorSets(&allocateInfo, &set).Check();
        return set;
    }

    private VkPipelineLayout CreatePipelineLayout()
    {
        var setLayouts = stackalloc VkDescriptorSetLayout[] { _heapLayout, _constantLayout };
        var pushConstants = new VkPushConstantRange
        {
            stageFlags = VkShaderStageFlags.All,
            offset = 0,
            size = PushConstantSize
        };
        var layoutInfo = new VkPipelineLayoutCreateInfo
        {
            setLayoutCount = 2,
            pSetLayouts = setLayouts,
            pushConstantRangeCount = 1,
            pPushConstantRanges = &pushConstants
        };
        _api.vkCreatePipelineLayout(&layoutInfo, null, out var layout).Check();
        return layout;
    }

    private VkWriteDescriptorSet DescribeHeapWrite(BindlessIndex index, VkDescriptorType type) => new()
    {
        dstSet = _heapSet,
        dstBinding = 0,
        dstArrayElement = index.Value,
        descriptorCount = 1,
        descriptorType = type
    };
}
