// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IOverwrittenContainerFinder
{
    // The first kind of field a store of a whole value of the stored type may change; null for a reference, which no
    // value-type field lives in. A struct, an enum or a type not known may hold a field of any value type.
    FieldContainer? Find(CliTypeIdentity? stored);
}

internal sealed class OverwrittenContainerFinder : IOverwrittenContainerFinder
{
    public FieldContainer? Find(CliTypeIdentity? stored) => stored switch
    {
        null => FieldContainer.Struct,
        { StackKind: CliValueKind.ManagedReference, IsValueType: false, ContainsGenericParameters: false } => null,
        {
            Shape: CliTypeShape.Primitive or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer or
            CliTypeShape.ManagedByReference
        } => FieldContainer.Primitive,
        _ => FieldContainer.Struct,
    };
}
