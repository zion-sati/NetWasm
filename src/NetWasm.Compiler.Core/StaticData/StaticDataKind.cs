// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StaticData;

/// <summary>What a piece of a program's static data is.</summary>
public enum StaticDataKind
{
    StaticField,
    ConstructedStaticField,
    StringLiteral,
    MethodDescriptor,
    FieldDescriptor,
    PropertyDescriptor,
    ParameterTypes,
    TypeTable,
    EnumDescriptor,
    StructMarshalling,
    ExceptionObject,
    TypeObjectCache,
    TypeObject,
    SharedArrayTargets,
    StaticRootTable,
    ExceptionClauses,
    StaticInitializerGuard,
    StaticInitializerFailure,
    NativeCallbackReadiness,
    SidecarDescriptor,
}
