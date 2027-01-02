// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Array.CreateInstance has a case for each number of dimensions that an array of references has in the program.
internal sealed class SharedArrayRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.SharedArrays;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Identity is { Shape: CliTypeShape.SzArray or CliTypeShape.Array, ElementType.StackKind: CliValueKind.ManagedReference };
    }
}
