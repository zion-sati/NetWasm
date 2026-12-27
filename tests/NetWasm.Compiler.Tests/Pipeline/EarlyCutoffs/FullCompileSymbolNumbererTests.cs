// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.SymbolNumberingFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// The symbols are the last compile's when the current sources number them alike; an edited method's own locations may move
// within its body.
public sealed class FullCompileSymbolNumbererTests
{
    private static readonly ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> Last = Sources((A, Lines((0, 3), (8, 0))));

    [Fact]
    public void AnEditedMethodsLocationsMayMoveWithinItsBody()
    {
        var numbered = Number(Sources((A, Lines((4, 3), (8, 0)))), A, B, new(A.Assembly, 0x06000009));

        Assert.Equal(["A", "B", "L", "G"], numbered.Symbols.Take(4).Select(symbol => symbol.Name));
        Assert.Equal([Traced(1), Traced(2)], numbered.EditedLocations.Keys.OrderBy(method => method.Number.Value));
        Assert.Equal([4, 8], LocationsOf(numbered, 1).Value.Select(location => location.Offset));
        Assert.False(LocationsOf(numbered, 2).Found);
        // The module is a full compile's, so no program runs the last one with names to change.
        Assert.Empty(numbered.Renamed);
        Assert.Null(numbered.Ledger);
    }

    // A line names a location's symbol, which only the sidecar reads: a location on another line keeps its number
    // and takes the new line's name.
    [Fact]
    public void ALocationOnAnotherLineKeepsTheNumberingUnderTheNewName() => Assert.Equal("A in a.cs:line 4",
        Assert.Single(Number(Sources((A, Lines((0, 4), (8, 0)))), A).Symbols, symbol => symbol.Id == 5).Name);

    // A location that gains a line of its own takes a symbol the last compile did not number.
    [Fact]
    public void ALocationThatGainsALineIsAnotherNumbering() =>
        Assert.Equal("the stack-trace symbols changed", Obstacle(Kept(Table(Last)), Sources((A, Lines((0, 3), (8, 4))))));

    [Fact]
    public void ALastCompileWithNoSymbolsKeptNoNumbering() =>
        Assert.Equal("the stack-trace symbols changed", Obstacle(Kept(null), Last));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("sourceLocations", () => new FullCompileSymbolNumberer(null!));
        Assert.Throws<ArgumentNullException>("request", () => new FullCompileSymbolNumberer(Debugged(Last)).Number(null!, ValidationTestData.Methods(), ValidationTestData.Symbols()));
        Assert.Throws<ArgumentNullException>("methods", () => new FullCompileSymbolNumberer(Debugged(Last)).Number(Request(Kept(Table(Last))), null!, ValidationTestData.Symbols()));
        Assert.Throws<ArgumentNullException>("symbols", () => new FullCompileSymbolNumberer(Debugged(Last)).Number(Request(Kept(Table(Last))), ValidationTestData.Methods(), null!));
    }

    private static EarlyCutoffStackTraces Number(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources, params EntityKey[] edited)
    {
        Assert.True(SymbolNumberingFixtures.Number(new FullCompileSymbolNumberer(Debugged(sources)), Request(Kept(Table(Last)), edited)).Holds(out var numbered, out var obstacle), obstacle);
        return numbered;
    }

    private static string? Obstacle(KeptCompilation kept, ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources)
    {
        Assert.False(SymbolNumberingFixtures.Number(new FullCompileSymbolNumberer(Debugged(sources)), Request(kept, A)).Holds(out _, out var obstacle));
        return obstacle;
    }
}
