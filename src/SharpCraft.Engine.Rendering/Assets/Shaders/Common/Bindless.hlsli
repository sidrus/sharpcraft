#pragma once

#ifdef __spirv__
#define SC_PUSH_CONSTANTS [[vk::push_constant]]
#define SC_CONSTANT_BUFFER_BINDING [[vk::binding(0, 1)]]
#else
#define SC_PUSH_CONSTANTS
#define SC_CONSTANT_BUFFER_BINDING
#endif

#define PASS_CONSTANTS(Type, name) SC_PUSH_CONSTANTS ConstantBuffer<Type> name : register(b0, space0)
#define CONSTANT_BUFFER(Type, name) SC_CONSTANT_BUFFER_BINDING ConstantBuffer<Type> name : register(b1, space0)
