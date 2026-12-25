// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IPatchSymbolNamePlanner
{
    // The names a patch gives the symbols, their texts after what the ledger says is taken; null when they do not fit.
    // The build has the runtime imports selected.
    PatchSymbolNames? Plan(ImmutableArray<WasmStackTraceSymbol> symbols, int nextAddress, int endAddress, RuntimeImportSelection imports);
}
