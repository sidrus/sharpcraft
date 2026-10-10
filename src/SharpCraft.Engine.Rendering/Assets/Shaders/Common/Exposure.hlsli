#pragma once

float LoadExposure(uint exposureIndex)
{
    ByteAddressBuffer exposure = ResourceDescriptorHeap[exposureIndex];
    return asfloat(exposure.Load(0));
}
