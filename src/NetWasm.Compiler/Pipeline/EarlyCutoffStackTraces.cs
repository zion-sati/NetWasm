// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline;

/// <summary>
/// The last compile's stack-trace symbols as the current sources name them, and the symbols each edited method's
/// locations take, by the method's own.
/// </summary>
internal sealed record EarlyCutoffStackTraces(
    ImmutableArray<WasmStackTraceSymbol> Symbols,
    ImmutableDictionary<int, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>> EditedLocations)
{
    // The symbol of each method an edit gives a function; none for one no stack trace shows.
    public ImmutableDictionary<CompiledMethodKey, int?> AppendedMethods { get; init; } = ImmutableDictionary<CompiledMethodKey, int?>.Empty;

    // The symbols that are new or have a new name, for a program that runs the last compile's module.
    public ImmutableArray<WasmStackTraceSymbol> Renamed { get; init; } = [];

    // What edits gave out, this one's included, where they may give out any.
    public PatchSymbolLedger? Ledger { get; init; }
}
