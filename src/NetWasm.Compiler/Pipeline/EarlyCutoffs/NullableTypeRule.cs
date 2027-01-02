// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Nullable.GetUnderlyingType and Array.SetValue look for the T of a Nullable<T>.
internal sealed class NullableTypeRule(INullableTypeResolver nullableTypes) : IListedTypeRule
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public UnitTypeCaseReason Reason => UnitTypeCaseReason.NullableTypes;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _nullableTypes.Resolve(type.Identity) is not null;
    }
}
