// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class SymbolSidecarReaderTests
{
    [Fact]
    public void ReadsWhatTheWriterWrote()
    {
        var sidecar = new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, new string('a', SymbolSidecarWriter.BuildIdLength),
            [new(7, ["Program::Main"]), new(2, ["\u00e9\ud83d\ude00"]), new(9, ["Program::Main"])]);

        Assert.Equal([new WasmStackTraceSymbol(2, "\u00e9\ud83d\ude00"), new(7, "Program::Main"), new(9, "Program::Main")],
            new SymbolSidecarReader().Read(sidecar.Bytes));
    }
}
