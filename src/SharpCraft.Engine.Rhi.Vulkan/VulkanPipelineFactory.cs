using Vortice.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// Creates graphics and compute pipelines against the shared pipeline layout.
/// </summary>
/// <param name="api">The device functions.</param>
/// <param name="layout">The pipeline layout every pipeline uses.</param>
internal sealed unsafe class VulkanPipelineFactory(VkDeviceApi api, VkPipelineLayout layout)
{
    private static readonly VkDynamicState[] _dynamicStates = [VkDynamicState.Viewport, VkDynamicState.Scissor];

    /// <summary>
    /// Creates a vertex-pulling triangle-list pipeline with dynamic viewport and scissor.
    /// </summary>
    public VkPipeline CreateGraphics(GraphicsPipelineDesc desc)
    {
        var vertexModule = CreateModule(desc.Vertex);
        var pixelModule = CreateModule(desc.Pixel);
        try
        {
            var vertexEntry = NullTerminatedUtf8.Encode(desc.Vertex.EntryPoint);
            var pixelEntry = NullTerminatedUtf8.Encode(desc.Pixel.EntryPoint);
            var colorFormats = desc.ColorFormats
                .Select(VulkanFormats.ToVk)
                .ToArray();
            var blendAttachments = Enumerable
                .Repeat(DescribeBlend(desc.Blend), colorFormats.Length)
                .ToArray();

            fixed (byte* vertexEntryPointer = vertexEntry)
            fixed (byte* pixelEntryPointer = pixelEntry)
            fixed (VkFormat* colorFormatsPointer = colorFormats)
            fixed (VkPipelineColorBlendAttachmentState* blendPointer = blendAttachments)
            fixed (VkDynamicState* dynamicStatesPointer = _dynamicStates)
            {
                var stages = stackalloc VkPipelineShaderStageCreateInfo[]
                {
                    new VkPipelineShaderStageCreateInfo { stage = VkShaderStageFlags.Vertex, module = vertexModule, pName = vertexEntryPointer },
                    new VkPipelineShaderStageCreateInfo { stage = VkShaderStageFlags.Fragment, module = pixelModule, pName = pixelEntryPointer }
                };
                var vertexInput = new VkPipelineVertexInputStateCreateInfo();
                var inputAssembly = new VkPipelineInputAssemblyStateCreateInfo { topology = VkPrimitiveTopology.TriangleList };
                var viewport = new VkPipelineViewportStateCreateInfo { viewportCount = 1, scissorCount = 1 };
                var rasterization = new VkPipelineRasterizationStateCreateInfo
                {
                    depthClampEnable = desc.Depth is { Clamp: true },
                    polygonMode = VkPolygonMode.Fill,
                    cullMode = desc.Cull == CullMode.Back ? VkCullModeFlags.Back : VkCullModeFlags.None,
                    frontFace = VkFrontFace.Clockwise,
                    lineWidth = 1f
                };
                var multisample = new VkPipelineMultisampleStateCreateInfo { rasterizationSamples = VkSampleCountFlags.Count1 };
                var colorBlend = new VkPipelineColorBlendStateCreateInfo
                {
                    attachmentCount = (uint)blendAttachments.Length,
                    pAttachments = blendPointer
                };
                var dynamicState = new VkPipelineDynamicStateCreateInfo
                {
                    dynamicStateCount = (uint)_dynamicStates.Length,
                    pDynamicStates = dynamicStatesPointer
                };
                var depthStencil = DescribeDepthStencil(desc.Depth);
                var rendering = new VkPipelineRenderingCreateInfo
                {
                    colorAttachmentCount = (uint)colorFormats.Length,
                    pColorAttachmentFormats = colorFormatsPointer,
                    depthAttachmentFormat = desc.Depth is null ? VkFormat.Undefined : VulkanFormats.ToVk(desc.Depth.Format)
                };
                var pipelineInfo = new VkGraphicsPipelineCreateInfo
                {
                    pNext = &rendering,
                    stageCount = 2,
                    pStages = stages,
                    pVertexInputState = &vertexInput,
                    pInputAssemblyState = &inputAssembly,
                    pViewportState = &viewport,
                    pRasterizationState = &rasterization,
                    pMultisampleState = &multisample,
                    pDepthStencilState = &depthStencil,
                    pColorBlendState = &colorBlend,
                    pDynamicState = &dynamicState,
                    layout = layout
                };
                VkPipeline pipeline;
                api.vkCreateGraphicsPipelines(VkPipelineCache.Null, 1, &pipelineInfo, null, &pipeline).Check();
                return pipeline;
            }
        }
        finally
        {
            api.vkDestroyShaderModule(pixelModule);
            api.vkDestroyShaderModule(vertexModule);
        }
    }

    /// <summary>
    /// Creates a compute pipeline.
    /// </summary>
    public VkPipeline CreateCompute(ComputePipelineDesc desc)
    {
        var module = CreateModule(desc.Compute);
        try
        {
            fixed (byte* entryPointer = NullTerminatedUtf8.Encode(desc.Compute.EntryPoint))
            {
                var pipelineInfo = new VkComputePipelineCreateInfo
                {
                    stage = new VkPipelineShaderStageCreateInfo { stage = VkShaderStageFlags.Compute, module = module, pName = entryPointer },
                    layout = layout
                };
                VkPipeline pipeline;
                api.vkCreateComputePipelines(VkPipelineCache.Null, 1, &pipelineInfo, null, &pipeline).Check();
                return pipeline;
            }
        }
        finally
        {
            api.vkDestroyShaderModule(module);
        }
    }

    private VkShaderModule CreateModule(ShaderBytecode shader)
    {
        fixed (byte* code = shader.Code)
        {
            var moduleInfo = new VkShaderModuleCreateInfo
            {
                codeSize = (nuint)shader.Code.Length,
                pCode = (uint*)code
            };
            api.vkCreateShaderModule(&moduleInfo, null, out var module).Check();
            return module;
        }
    }

    private static VkPipelineDepthStencilStateCreateInfo DescribeDepthStencil(DepthTest? depth) => depth is null
        ? new VkPipelineDepthStencilStateCreateInfo()
        : new VkPipelineDepthStencilStateCreateInfo
        {
            depthTestEnable = true,
            depthWriteEnable = depth.Write,
            depthCompareOp = VulkanFormats.ToVk(depth.Compare)
        };

    private static VkPipelineColorBlendAttachmentState DescribeBlend(BlendMode blend) => blend switch
    {
        BlendMode.Opaque => new VkPipelineColorBlendAttachmentState { colorWriteMask = VkColorComponentFlags.All },
        BlendMode.AlphaBlend => new VkPipelineColorBlendAttachmentState
        {
            blendEnable = true,
            srcColorBlendFactor = VkBlendFactor.SrcAlpha,
            dstColorBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
            colorBlendOp = VkBlendOp.Add,
            srcAlphaBlendFactor = VkBlendFactor.One,
            dstAlphaBlendFactor = VkBlendFactor.OneMinusSrcAlpha,
            alphaBlendOp = VkBlendOp.Add,
            colorWriteMask = VkColorComponentFlags.All
        },
        BlendMode.Transmittance => new VkPipelineColorBlendAttachmentState
        {
            blendEnable = true,
            srcColorBlendFactor = VkBlendFactor.One,
            dstColorBlendFactor = VkBlendFactor.SrcAlpha,
            colorBlendOp = VkBlendOp.Add,
            srcAlphaBlendFactor = VkBlendFactor.One,
            dstAlphaBlendFactor = VkBlendFactor.SrcAlpha,
            alphaBlendOp = VkBlendOp.Add,
            colorWriteMask = VkColorComponentFlags.All
        },
        _ => throw new ArgumentOutOfRangeException(nameof(blend), blend, null)
    };
}
