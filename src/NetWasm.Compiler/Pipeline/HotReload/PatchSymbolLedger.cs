// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The stack-trace symbols edits gave out since a hot-reload build's last full compile: the first ID nothing uses, and
/// each edited method's.
/// </summary>
internal sealed record PatchSymbolLedger(int NextId, ImmutableArray<EditedMethodSymbols> Methods)
{
    // The methods edits added.
    public ImmutableArray<AppendedMethodSymbol> Appended { get; init; } = [];
}

/// <summary>A method an edit added, and its own symbol; none for one no stack trace shows.</summary>
internal sealed record AppendedMethodSymbol(CompiledMethodKey Method, int? Symbol);
