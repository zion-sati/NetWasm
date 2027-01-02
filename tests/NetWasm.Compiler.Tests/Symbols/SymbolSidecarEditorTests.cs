// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class SymbolSidecarEditorTests
{
    private static readonly string Before = new('a', SymbolSidecarWriter.BuildIdLength);
    private static readonly string After = new('b', SymbolSidecarWriter.BuildIdLength);

    // 1 and 4 share a name's text.
    private static readonly byte[] Kept = Write(Before, new(1, "Main"), new(2, "Two"), new(4, "Main"), new(6, "Six"));

    [Fact]
    public void ChangedAndNewNamesTakeTheirPlaceAmongThoseThatStay()
    {
        var edited = Edit(Kept, new(0, "Zero"), new(3, "Three"), new(4, "Four"), new(6, "Three"), new(7, "Seven"), new(8, "Eight"));

        Assert.Equal([new WasmStackTraceSymbol(0, "Zero"), new(1, "Main"), new(2, "Two"), new(3, "Three"), new(4, "Four"), new(6, "Three"), new(7, "Seven"), new(8, "Eight")],
            new SymbolSidecarReader().Read(edited));
        Assert.Equal(After, new SymbolSidecarView(edited).BuildId);
        // What stays, and each new text once.
        Assert.Equal("MainTwoSixZeroThreeFourSevenEight", System.Text.Encoding.Unicode.GetString(new SymbolSidecarView(edited).Characters));
        Assert.Equal(Write(Before, new(1, "Main"), new(2, "Two"), new(4, "Main"), new(6, "Six")), Kept);
    }

    [Theory]
    [InlineData(SymbolSidecarKind.Method)]
    [InlineData(SymbolSidecarKind.Type)]
    public void AnotherBuildIdAloneChangesNothingElse(SymbolSidecarKind kind)
    {
        ImmutableArray<SymbolSidecarEntry> entries = [new(1, kind == SymbolSidecarKind.Type ? ["T", null, "N", "T"] : ["M"])];

        Assert.Equal(new SymbolSidecarWriter().Write(kind, After, entries).Bytes,
            Editor.Edit(new SymbolSidecarWriter().Write(kind, Before, entries).Bytes, After, []));
    }

    [Fact]
    public void AnEmptySidecarTakesNames() => Assert.Equal(Write(After, new(1, "A"), new(2, "B")), Edit(Write(Before), new(1, "A"), new(2, "B")));

    // However often a line moves, names no symbol has any longer take no more room than those in use.
    [Fact]
    public void NamesThatAreGoneDoNotPileUp()
    {
        var sidecar = Write(Before, new(1, "Main"), new(2, "0000"));
        var lengths = new List<int>();
        for (var edit = 1; edit <= 9; edit++)
        {
            sidecar = Edit(sidecar, new WasmStackTraceSymbol(2, $"{edit:0000}"));
            lengths.Add(new SymbolSidecarView(sidecar).Characters.Length / sizeof(char));
            Assert.Equal([new WasmStackTraceSymbol(1, "Main"), new(2, $"{edit:0000}")], new SymbolSidecarReader().Read(sidecar));
            Assert.Equal(After, new SymbolSidecarView(sidecar).BuildId);
        }

        Assert.Equal([12, 16, 8, 12, 16, 8, 12, 16, 8], lengths);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("reader", () => new SymbolSidecarEditor(null!, new SymbolSidecarWriter()));
        Assert.Throws<ArgumentNullException>("writer", () => new SymbolSidecarEditor(new SymbolSidecarReader(), null!));
        Assert.Throws<ArgumentNullException>("sidecar", () => Editor.Edit(null!, After, []));
        Assert.Throws<ArgumentNullException>("buildId", () => Editor.Edit(Kept, null!, []));
        Assert.Throws<ArgumentNullException>("methodSymbols", () => new SymbolSidecarReader().Read(null!));
    }

    private static SymbolSidecarEditor Editor => new(new SymbolSidecarReader(), new SymbolSidecarWriter());

    private static byte[] Edit(byte[] sidecar, params WasmStackTraceSymbol[] changed) => Editor.Edit(sidecar, After, [.. changed]);

    private static byte[] Write(string buildId, params WasmStackTraceSymbol[] symbols) => new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, buildId,
        [.. symbols.Select(static symbol => new SymbolSidecarEntry(symbol.Id, [symbol.Name]))]).Bytes;
}
