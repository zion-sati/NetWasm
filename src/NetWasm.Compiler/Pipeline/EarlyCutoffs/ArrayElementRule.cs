// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Array.GetValue boxes the T of a Nullable<T>, and refuses a pointer.
internal sealed class ArrayElementRule(INullableTypeResolver nullableTypes) : IListedTypeRule
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public UnitTypeCaseReason Reason => UnitTypeCaseReason.ArrayElements;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Identity.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer || _nullableTypes.Resolve(type.Identity) is not null;
    }
}
