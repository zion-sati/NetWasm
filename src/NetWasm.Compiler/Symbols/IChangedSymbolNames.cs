// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Symbols;

/// <summary>The names of a kept method-symbols sidecar with those an edit gives.</summary>
internal interface IChangedSymbolNames : ISymbolNames
{
    // The symbols that are new or have another name than the sidecar's, by ID.
    ImmutableArray<WasmStackTraceSymbol> Changed { get; }
}
