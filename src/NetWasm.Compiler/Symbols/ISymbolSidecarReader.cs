// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

internal interface ISymbolSidecarReader
{
    // The symbols of a method-symbols sidecar ISymbolSidecarWriter wrote, in ID order.
    ImmutableArray<WasmStackTraceSymbol> Read(ReadOnlySpan<byte> methodSymbols);
}
