// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

internal interface ISymbolSidecarEditor
{
    // A sidecar the compiler kept, under another build ID and with the given symbols' names, by ID. Only a method-symbols
    // sidecar takes names.
    byte[] Edit(byte[] sidecar, string buildId, ImmutableArray<WasmStackTraceSymbol> changed);
}
