// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Symbols;

// Reads what the compiler itself wrote and kept, so the format (SymbolSidecarWriter) is not checked again.
internal sealed class SymbolSidecarReader : ISymbolSidecarReader
{
    public ImmutableArray<WasmStackTraceSymbol> Read(byte[] methodSymbols)
    {
        ArgumentNullException.ThrowIfNull(methodSymbols);
        var sidecar = new SymbolSidecarView(methodSymbols);
        var symbols = ImmutableArray.CreateBuilder<WasmStackTraceSymbol>(sidecar.Count);
        for (var entry = 0; entry < sidecar.Count; entry++) symbols.Add(new(sidecar.Id(entry), sidecar.Name(entry)));
        return symbols.MoveToImmutable();
    }
}
