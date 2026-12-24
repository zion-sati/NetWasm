// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ISymbolRenamingPlanner
{
    // The last compile's sidecars and build ID over the given names, or null when names changed and the last compile kept
    // no type names' digest (a compile kept by an earlier nwc) or no sidecars to take the build ID again over.
    SymbolRenaming? Plan(KeptCompilationFacts facts, ImmutableArray<WasmStackTraceSymbol> symbols);
}
