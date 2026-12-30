// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// GetUninitializedObject makes an object of any class or struct that can have one, and of the value in a nullable.
internal sealed class UninitializedObjectRule(INullableTypeResolver nullableTypes) : IListedTypeRule
{
    private readonly INullableTypeResolver _nullableTypes = nullableTypes ?? throw new ArgumentNullException(nameof(nullableTypes));

    public UnitTypeCaseReason Reason => UnitTypeCaseReason.UninitializedObjects;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Definition is { IsAbstract: false, IsByRefLike: false } && _nullableTypes.Resolve(type.Identity) is null;
    }
}
