using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace SharpCraft.Engine.Rhi.Vulkan;

/// <summary>
/// The Vulkan swapchain over the device's presentation surface.
/// </summary>
internal sealed unsafe class VulkanSwapchain : ISwapchain
{
    private const uint PreferredImageCount = 3;
    private const VkImageUsageFlags ImageUsage = VkImageUsageFlags.ColorAttachment | VkImageUsageFlags.TransferSrc;

    private readonly VulkanDevice _device;
    private readonly VkDeviceApi _api;
    private readonly VkSemaphore[] _imageAcquired;
    private VkSwapchainKHR _swapchain = VkSwapchainKHR.Null;
    private TextureHandle[] _images = [];
    private VkSemaphore[] _renderFinished = [];
    private uint _imageIndex;
    private bool _vsync;

    /// <summary>
    /// Creates the swapchain, or records the size when it is zero.
    /// </summary>
    /// <param name="device">The device that owns the surface and the queue.</param>
    /// <param name="desc">The size and VSync setting.</param>
    public VulkanSwapchain(VulkanDevice device, SwapchainDesc desc)
    {
        _device = device;
        _api = device.Api;
        _vsync = desc.VSync;
        Size = desc.Size;
        _imageAcquired = [CreateSemaphore(), CreateSemaphore()];
        Recreate();
    }

    /// <inheritdoc />
    public Format Format => Format.Bgra8Unorm;

    /// <inheritdoc />
    public Extent2D Size { get; private set; }

    /// <inheritdoc />
    public bool VSync
    {
        get => _vsync;
        set
        {
            if (_vsync == value)
            {
                return;
            }

            _vsync = value;
            Recreate();
        }
    }

    /// <inheritdoc />
    public TextureHandle AcquireNextImage()
    {
        if (_swapchain.IsNull)
        {
            throw new InvalidOperationException("The swapchain has no images while its size is zero.");
        }

        var imageAcquired = _imageAcquired[_device.FrameSlot];
        var result = Acquire(imageAcquired);
        if (result == VkResult.ErrorOutOfDateKHR)
        {
            Recreate();
            result = Acquire(imageAcquired);
        }

        _device.ThrowOnFailure(result);
        _device.SetPresentation(new VulkanPresentation(imageAcquired, _renderFinished[_imageIndex]));
        return _images[_imageIndex];
    }

    /// <inheritdoc />
    public void Present()
    {
        var renderFinished = _renderFinished[_imageIndex];
        var swapchain = _swapchain;
        var imageIndex = _imageIndex;
        var presentInfo = new VkPresentInfoKHR
        {
            waitSemaphoreCount = 1,
            pWaitSemaphores = &renderFinished,
            swapchainCount = 1,
            pSwapchains = &swapchain,
            pImageIndices = &imageIndex
        };
        var result = _api.vkQueuePresentKHR(_device.Queue, &presentInfo);
        if (result is VkResult.ErrorOutOfDateKHR or VkResult.SuboptimalKHR)
        {
            Recreate();
            return;
        }

        _device.ThrowOnFailure(result);
    }

    /// <inheritdoc />
    public void Resize(Extent2D size)
    {
        Size = size;
        Recreate();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _device.WaitIdle();
        DestroyImages();
        foreach (var semaphore in _imageAcquired)
        {
            _api.vkDestroySemaphore(semaphore);
        }

        if (_swapchain.IsNotNull)
        {
            _api.vkDestroySwapchainKHR(_swapchain);
        }
    }

    private VkResult Acquire(VkSemaphore imageAcquired) =>
        _api.vkAcquireNextImageKHR(_swapchain, ulong.MaxValue, imageAcquired, VkFence.Null, out _imageIndex);

    private void Recreate()
    {
        if (Size.Width <= 0 || Size.Height <= 0)
        {
            return;
        }

        var instanceApi = _device.InstanceApi;
        _device.ThrowOnFailure(instanceApi.vkGetPhysicalDeviceSurfaceCapabilitiesKHR(_device.PhysicalDevice, _device.Surface, out var capabilities));
        var extent = ChooseExtent(capabilities);
        if (extent.width == 0 || extent.height == 0)
        {
            return;
        }

        _device.WaitIdle();
        var imageCount = Math.Max(PreferredImageCount, capabilities.minImageCount);
        if (capabilities.maxImageCount > 0)
        {
            imageCount = Math.Min(imageCount, capabilities.maxImageCount);
        }

        var oldSwapchain = _swapchain;
        var swapchainInfo = new VkSwapchainCreateInfoKHR
        {
            surface = _device.Surface,
            minImageCount = imageCount,
            imageFormat = VkFormat.B8G8R8A8Unorm,
            imageColorSpace = VkColorSpaceKHR.SrgbNonLinear,
            imageExtent = extent,
            imageArrayLayers = 1,
            imageUsage = ImageUsage & capabilities.supportedUsageFlags,
            imageSharingMode = VkSharingMode.Exclusive,
            preTransform = capabilities.currentTransform,
            compositeAlpha = VkCompositeAlphaFlagsKHR.Opaque,
            presentMode = PresentModeSelection.Select(_vsync, ReadPresentModes()),
            clipped = true,
            oldSwapchain = oldSwapchain
        };
        _device.ThrowOnFailure(_api.vkCreateSwapchainKHR(&swapchainInfo, null, out var swapchain));
        DestroyImages();
        if (oldSwapchain.IsNotNull)
        {
            _api.vkDestroySwapchainKHR(oldSwapchain);
        }

        _swapchain = swapchain;
        var images = ReadImages();
        var imageDesc = new TextureDesc((int)extent.width, (int)extent.height, 1, Format, TextureUsage.RenderTarget | TextureUsage.CopySource);
        _images = images
            .Select(image => _device.AddSwapchainImage(image, imageDesc))
            .ToArray();
        _renderFinished = images
            .Select(_ => CreateSemaphore())
            .ToArray();
        TransitionToPresent(images);
        Size = new Extent2D((int)extent.width, (int)extent.height);
    }

    private VkExtent2D ChooseExtent(VkSurfaceCapabilitiesKHR capabilities)
    {
        if (capabilities.currentExtent.width != uint.MaxValue)
        {
            return capabilities.currentExtent;
        }

        return new VkExtent2D(
            Math.Clamp((uint)Size.Width, capabilities.minImageExtent.width, capabilities.maxImageExtent.width),
            Math.Clamp((uint)Size.Height, capabilities.minImageExtent.height, capabilities.maxImageExtent.height));
    }

    private VkPresentModeKHR[] ReadPresentModes()
    {
        var instanceApi = _device.InstanceApi;
        uint count = 0;
        _device.ThrowOnFailure(instanceApi.vkGetPhysicalDeviceSurfacePresentModesKHR(_device.PhysicalDevice, _device.Surface, &count, null));
        var modes = new VkPresentModeKHR[count];
        fixed (VkPresentModeKHR* modesPointer = modes)
        {
            _device.ThrowOnFailure(instanceApi.vkGetPhysicalDeviceSurfacePresentModesKHR(_device.PhysicalDevice, _device.Surface, &count, modesPointer));
        }

        return modes;
    }

    private VkImage[] ReadImages()
    {
        uint count = 0;
        _device.ThrowOnFailure(_api.vkGetSwapchainImagesKHR(_swapchain, &count, null));
        var images = new VkImage[count];
        fixed (VkImage* imagesPointer = images)
        {
            _device.ThrowOnFailure(_api.vkGetSwapchainImagesKHR(_swapchain, &count, imagesPointer));
        }

        return images;
    }

    private void TransitionToPresent(VkImage[] images)
    {
        var barriers = images
            .Select(image => new VkImageMemoryBarrier2
            {
                srcStageMask = VkPipelineStageFlags2.None,
                dstStageMask = VkPipelineStageFlags2.None,
                oldLayout = VkImageLayout.Undefined,
                newLayout = VkImageLayout.PresentSrcKHR,
                srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
                dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
                image = image,
                subresourceRange = new VkImageSubresourceRange(VkImageAspectFlags.Color, 0, 1, 0, 1)
            })
            .ToArray();
        _device.ExecuteImmediately(commands =>
        {
            fixed (VkImageMemoryBarrier2* barriersPointer = barriers)
            {
                var dependency = new VkDependencyInfo
                {
                    imageMemoryBarrierCount = (uint)barriers.Length,
                    pImageMemoryBarriers = barriersPointer
                };
                _api.vkCmdPipelineBarrier2(commands, &dependency);
            }
        });
    }

    private void DestroyImages()
    {
        foreach (var image in _images)
        {
            _device.RemoveSwapchainImage(image);
        }

        foreach (var semaphore in _renderFinished)
        {
            _api.vkDestroySemaphore(semaphore);
        }

        _images = [];
        _renderFinished = [];
    }

    private VkSemaphore CreateSemaphore()
    {
        var semaphoreInfo = new VkSemaphoreCreateInfo();
        _device.ThrowOnFailure(_api.vkCreateSemaphore(&semaphoreInfo, null, out var semaphore));
        return semaphore;
    }
}
