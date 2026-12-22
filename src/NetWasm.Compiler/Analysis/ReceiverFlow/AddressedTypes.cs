// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// What memory of a type holds, as the address analysis tells it apart.
internal static class AddressedTypes
{
    // Memory of a number or a pointer holds no reference.
    public static bool IsData(CliTypeIdentity? type) =>
        type is { IsValueType: true, Shape: CliTypeShape.Primitive or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer };

    // A struct, whose fields are nodes of their own: not a number, pointer or generic parameter.
    public static bool IsStruct(CliTypeIdentity? type) =>
        type is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation, ContainsGenericParameters: false };
}
