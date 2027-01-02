// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Array.CreateInstance picks the array to make by the type of its elements. Arrays of references are all of the shared kind.
internal sealed class ValueArrayRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.ValueArrays;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Identity is { Shape: CliTypeShape.SzArray or CliTypeShape.Array, ElementType.StackKind: not CliValueKind.ManagedReference };
    }
}
