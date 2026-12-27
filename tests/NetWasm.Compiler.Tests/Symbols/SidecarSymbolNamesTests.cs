// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class SidecarSymbolNamesTests
{
    // Symbol 3 names nothing.
    private static readonly byte[] Sidecar = new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, new string('a', SymbolSidecarWriter.BuildIdLength),
        [new(1, ["\u00e9\ud83d\ude00"]), new(2, ["B"]), new(4, ["D"]), new(5, [""])]).Bytes;

    [Fact]
    public void ReadsTheNamesASidecarHas()
    {
        var names = Open(null);

        Assert.Equal([null, "\u00e9\ud83d\ude00", "B", null, "D", ""], Enumerable.Range(0, 6).Select(id => names[id]));
        Assert.Equal(6, names.NextId);
        Assert.Empty(names.Changed);
    }

    [Fact]
    public void TellsTheNamesThatChanged()
    {
        var names = Open(null);

        names[4] = "E";
        names[2] = "B";
        names[3] = "C";
        Assert.Equal(6, names.Add("F"));
        names[6] = "G";
        names[1] = "A";
        names[1] = "\u00e9\ud83d\ude00";

        Assert.Equal(("B", "C", "E", "G"), (names[2], names[3], names[4], names[6]));
        Assert.Equal([new WasmStackTraceSymbol(3, "C"), new(4, "E"), new(6, "G")], names.Changed);
    }

    // Edits gave out more IDs than the sidecar names, or none yet.
    [Theory]
    [InlineData(9, 9)]
    [InlineData(2, 6)]
    public void GoesOnFromTheNextId(int nextId, int next) => Assert.Equal(next, Open(nextId).Add("F"));

    [Fact]
    public void AProgramWithoutSymbolsStartsAtOne() => Assert.Equal(1, new ChangedSymbolNamesFactory().Create(new SymbolSidecarWriter()
        .Write(SymbolSidecarKind.Method, new string('a', SymbolSidecarWriter.BuildIdLength), []).Bytes, null).NextId);

    [Fact]
    public void AnIdNotGivenOutTakesNoName()
    {
        Assert.Throws<ArgumentOutOfRangeException>("id", () => Open(null)[6] = "F");
        Assert.Throws<ArgumentNullException>("methodSymbols", () => new ChangedSymbolNamesFactory().Create(null!, null));
    }

    private static IChangedSymbolNames Open(int? nextId) => new ChangedSymbolNamesFactory().Create(Sidecar, nextId);
}
