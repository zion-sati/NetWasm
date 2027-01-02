// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>Has an array type described by its element, and any other by its definition.</summary>
internal sealed class ShapedTypeEntryReader(IAddedTypeEntryReader arrays, IAddedTypeEntryReader definitions) : IAddedTypeEntryReader
{
    private readonly IAddedTypeEntryReader _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
    private readonly IAddedTypeEntryReader _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    public CutoffFinding<RuntimeTypeTableEntry> Read(AddedType type, RuntimeTypeTableFacts facts, ProgramNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(type);
        return (type.Identity.Shape is CliTypeShape.SzArray or CliTypeShape.Array ? _arrays : _definitions).Read(type, facts, numbers);
    }
}
