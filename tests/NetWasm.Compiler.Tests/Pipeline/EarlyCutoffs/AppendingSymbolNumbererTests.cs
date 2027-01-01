// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.SymbolNumberingFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendingSymbolNumbererTests
{
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);

    // A has symbols 5 and 6 for its lines, B 7, L 8 and G 9.
    private static readonly ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> Last = Sources(
        (A, Lines((0, 3), (4, 0), (8, 4))), (B, Lines((0, 7))), (L, Lines((0, 1))), (Generic, Lines((0, 9))));

    // A gains a line, so B's and G's move down. Their code keeps its symbols; what A's gives none is new.
    [Fact]
    public void AnAddedLineTakesANewSymbolAndTheLinesBelowNewNames()
    {
        var kept = Kept(Table(Last), Ledger);
        var numbered = Number(kept,
            Sources((A, Lines((0, 3), (6, 4), (9, 5))), (B, Lines((0, 8))), (L, Lines((0, 2))), (Generic, Lines((0, 10)))), A);

        Assert.Equal([new(0, 5), new(6, 6), new(9, 10)], LocationsOf(numbered, 1).Value);
        Assert.Equal([Traced(1)], numbered.EditedLocations.Keys);
        Assert.Equal([new(7, "B in a.cs:line 8"), new(9, "G in a.cs:line 10"), new(10, "A in a.cs:line 5")], numbered.Renamed);
        // Lib's file is the last compile's, whatever is asked of it.
        Assert.Equal(["A", "B", "L", "G", "A in a.cs:line 3", "A in a.cs:line 4", "B in a.cs:line 8", "L in a.cs:line 1", "G in a.cs:line 10",
            "A in a.cs:line 5"], Named(kept, numbered).Select(symbol => symbol.Name));
        Assert.Equal((11, 1), (numbered.Ledger!.NextId, Assert.Single(numbered.Ledger.Methods).Method));
    }

    // A sidecar has no entry for a symbol that names nothing.
    [Fact]
    public void ASymbolWithoutANameKeepsItsPlace()
    {
        var kept = Kept(Table(Last), Ledger);
        kept = kept with { Facts = kept.Facts with { MethodSymbols = Sidecar([.. Table(Last).Symbols.Where(static symbol => symbol.Id != 3)]) } };

        var numbered = Number(kept, Last.SetItem(A, Lines((0, 3), (6, 4), (9, 5))), A);

        Assert.Equal([new(10, "A in a.cs:line 5")], numbered.Renamed);
        Assert.DoesNotContain(Named(kept, numbered), static symbol => symbol.Id == 3);
    }

    // The next edit goes on from the ledger, for an edited method and for one edited before it.
    [Fact]
    public void ALaterEditGoesOnFromTheLedger()
    {
        var before = Table(Last);
        var first = Number(Kept(before, Ledger), Sources((A, Lines((0, 3), (6, 4), (9, 5))), (B, Lines((0, 8))), (Generic, Lines((0, 10)))), A);
        var kept = Kept(before, Ledger with { Symbols = first.Ledger });
        kept = kept with { Facts = kept.Facts with { MethodSymbols = Sidecar(Named(kept, first)) } };

        var second = Number(kept, Sources((A, Lines((0, 4), (6, 5), (9, 6))), (B, Lines((0, 9), (2, 10))), (Generic, Lines((0, 12)))), B);

        Assert.Equal([new(0, 11), new(2, 12)], LocationsOf(second, 2).Value);
        Assert.Equal([new(5, "A in a.cs:line 4"), new(6, "A in a.cs:line 5"), new(9, "G in a.cs:line 12"), new(10, "A in a.cs:line 6"),
            new(11, "B in a.cs:line 9"), new(12, "B in a.cs:line 10")], second.Renamed);
        Assert.Equal([1, 2], second.Ledger!.Methods.Select(method => method.Method));
        Assert.Equal(13, second.Ledger.NextId);
    }

    // Methods 9 and 10 are new: each takes a symbol of its own, and its lines theirs, as an edited method's. One hidden from
    // stack traces takes none, and a later edit finds what an earlier one gave.
    [Fact]
    public void AnAddedMethodTakesTheNextSymbolAndKeepsIt()
    {
        var sources = Last.SetItem(New, Lines((0, 20))).SetItem(Hidden, Lines((0, 30)));
        var first = NumberAdding(Kept(Table(Last), Ledger), sources, new(Hidden), new(New));

        Assert.Equal(ImmutableDictionary<CompiledMethodKey, int?>.Empty.Add(new(New), 10).Add(new(Hidden), null), first.AppendedMethods);
        Assert.Equal([new(0, 11)], LocationsOf(first, 10).Value);
        Assert.Equal([new(10, "New"), new(11, "New in a.cs:line 20")], first.Renamed);
        Assert.Equal([new(new(New), 10), new(new(Hidden), null)], first.Ledger!.Appended);

        var kept = Kept(Table(Last), Ledger with { Symbols = first.Ledger });
        kept = kept with { Facts = kept.Facts with { MethodSymbols = Sidecar(Named(kept, first)) } };
        // Only moved, its code keeps its symbols, and it is known without being written.
        var moved = NumberAdding(kept, Last.SetItem(New, Lines((0, 21))));
        Assert.Equal(10, moved.AppendedMethods[new(New)]);
        Assert.Equal([new(11, "New in a.cs:line 21")], moved.Renamed);
        // Written again, it is numbered on.
        Assert.Equal([new(0, 12)], LocationsOf(NumberAdding(kept, Last.SetItem(New, Lines((0, 21))), new CompiledMethodKey(New)), 10).Value);
    }

    // The library's debug file is read for it, as the edit's own is. The file did not change, so its other methods keep their names.
    [Fact]
    public void AnAddedMethodOfALibraryHasItsLines()
    {
        var sources = Last.SetItem(Called, Lines((0, 20))).SetItem(L, Lines((0, 2)));

        var numbered = NumberAdding(Kept(Table(Last), Ledger), sources, new CompiledMethodKey(Called));

        Assert.Equal([new(10, "Called"), new(11, "Called in a.cs:line 20")], numbered.Renamed);
    }

    // Each instantiation has a symbol of its own, called by its definition's name, as a full compile gives it.
    [Fact]
    public void AnAddedInstantiationIsNamedByItsDefinition()
    {
        var added = new CompiledMethodKey(New, "Unit::0x0600000a<Unit>");
        var numbered = NumberAdding(Kept(Table(Last), Ledger), Last.SetItem(New, Lines((0, 20))), added);

        Assert.Equal(10, numbered.AppendedMethods[added]);
        Assert.Equal([new(10, "New"), new(11, "New in a.cs:line 20")], numbered.Renamed);
        Assert.Equal([new(added, 10)], numbered.Ledger!.Appended);
        Assert.Equal([new(New, "Unit::0x0600000a<Unit>", new(ProgramNumberKind.TracedMethod, 10))], numbered.EditedLocations.Keys);
    }

    // A symbol the ledger gave and no name holds yet is not given again.
    [Fact]
    public void TheLedgersNextSymbolIsTheFirstGiven() => Assert.Equal(new StackTraceLocationSymbol(0, 40), Assert.Single(LocationsOf(Number(
        Kept(Table(Last), Ledger with { Symbols = new(40, []) }), Last.SetItem(A, Lines((0, 30))), A), 1).Value));

    // Code that asked for no symbols reports none, so a method's lines may be anywhere; a method without lines takes none.
    [Fact]
    public void AMethodThatTakesNoSymbolsHoldsNothingUp()
    {
        var numbered = Number(Kept(Table(Last), Ledger, unasked: 2), Last.SetItem(B, Lines((3, 7), (5, 8))).Remove(A), A);

        Assert.False(LocationsOf(numbered, 1).Found);
        Assert.Empty(numbered.Renamed);
    }

    // The code of an unedited method says where its lines start.
    [Theory]
    [InlineData(2, 7)]
    [InlineData(0, 0)]
    public void AnUneditedMethodWhoseLinesStartElsewhereDeclines(int offset, int line) => Assert.Equal(
        "B has its lines at other places of the same code", Obstacle(Kept(Table(Last), Ledger), Last.SetItem(B, Lines((offset, line)))));

    [Fact]
    public void AnUneditedMethodWithAnotherCountOfLinesDeclines() => Assert.Equal(
        "B has its lines at other places of the same code", Obstacle(Kept(Table(Last), Ledger), Last.SetItem(B, Lines((0, 7), (1, 8), (2, 9), (3, 10)))));

    [Fact]
    public void AMethodTheSourcesNoLongerHaveKeepsItsNames() => Assert.Empty(Number(Kept(Table(Last), Ledger), Last.Remove(B)).Renamed);

    [Fact]
    public void ALastCompileWithoutSymbolsDeclines()
    {
        const string none = "the last compile kept no stack-trace symbols";
        var kept = Kept(Table(Last), Ledger);

        Assert.Equal(none, Obstacle(Kept(null, Ledger), Last));
        Assert.Equal(none, Obstacle(kept with { Facts = kept.Facts with { MethodSymbols = null } }, Last));
        Assert.Equal(none, Obstacle(kept with { Facts = kept.Facts with { MethodSymbols = [1] } }, Last));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("request", () => Numberer(Last).Number(null!, ValidationTestData.Methods(), ValidationTestData.Symbols()));
        Assert.Throws<ArgumentNullException>("methods", () => Numberer(Last).Number(Request(Kept(Table(Last), Ledger)), null!, ValidationTestData.Symbols()));
        Assert.Throws<ArgumentNullException>("symbols", () => Numberer(Last).Number(Request(Kept(Table(Last), Ledger)), ValidationTestData.Methods(), null!));
        Assert.Throws<ArgumentNullException>("sourceLocations", () => new AppendingSymbolNumberer(null!, new ChangedSymbolNamesFactory(), new EditedSymbolPlanner(), new MovedLineNamer(), new StackTraceMethodClassifier()));
        Assert.Throws<ArgumentNullException>("changedNames", () => new AppendingSymbolNumberer(Debugged(Last), null!, new EditedSymbolPlanner(), new MovedLineNamer(), new StackTraceMethodClassifier()));
        Assert.Throws<ArgumentNullException>("edited", () => new AppendingSymbolNumberer(Debugged(Last), new ChangedSymbolNamesFactory(), null!, new MovedLineNamer(), new StackTraceMethodClassifier()));
        Assert.Throws<ArgumentNullException>("shown", () => new AppendingSymbolNumberer(Debugged(Last), new ChangedSymbolNamesFactory(), new EditedSymbolPlanner(), new MovedLineNamer(), null!));
        Assert.Throws<ArgumentNullException>("moved", () => new AppendingSymbolNumberer(Debugged(Last), new ChangedSymbolNamesFactory(), new EditedSymbolPlanner(), null!, new StackTraceMethodClassifier()));
    }

    // The symbols of a module that goes on from the last one.
    private static ImmutableArray<WasmStackTraceSymbol> Named(KeptCompilation kept, EarlyCutoffStackTraces numbered) =>
        new SymbolSidecarReader().Read(new SymbolSidecarEditor(new SymbolSidecarReader(), new SymbolSidecarWriter())
            .Edit(kept.Facts.MethodSymbols!, new string('c', SymbolSidecarWriter.BuildIdLength), numbered.Renamed));

    private static AppendingSymbolNumberer Numberer(ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources) =>
        new(Debugged(sources), new ChangedSymbolNamesFactory(), new EditedSymbolPlanner(), new MovedLineNamer(), new StackTraceMethodClassifier());

    private static EarlyCutoffStackTraces Number(KeptCompilation kept,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources, params EntityKey[] edited)
    {
        Assert.True(SymbolNumberingFixtures.Number(Numberer(sources), Request(kept, edited)).Holds(out var numbered, out var obstacle), obstacle);
        return numbered;
    }

    // The body's frame stands for a runtime-async method, whether the program had the body, this edit adds it or an earlier one did.
    [Fact]
    public void AnAddedRuntimeAsyncMethodTakesNoSymbolBesideItsBody()
    {
        var (ofNew, ofKnown, ofGeneric) = (Of(New), Of(A), Of(Generic));
        var sources = Last.SetItem(New, Lines((0, 20)));
        var first = NumberAdding(Kept(Table(Last), Ledger), sources, new(ofNew), new(New), new(ofKnown), new(ofGeneric));
        var kept = Kept(Table(Last), Ledger with { Symbols = first.Ledger! with { Appended = [new(new(New), 10)] } });
        kept = kept with { Facts = kept.Facts with { MethodSymbols = Sidecar(Named(kept, first)) } };

        Assert.Equal(ImmutableDictionary<CompiledMethodKey, int?>.Empty.Add(new(New), 10).Add(new(ofNew), null).Add(new(ofKnown), null).Add(new(ofGeneric), null), first.AppendedMethods);
        Assert.Null(NumberAdding(kept, sources, new CompiledMethodKey(ofNew)).AppendedMethods[new(ofNew)]);
        Assert.Equal(10, NumberAdding(Kept(Table(Last), Ledger), sources, new CompiledMethodKey(ofNew)).AppendedMethods[new(ofNew)]);

        static EntityKey Of(EntityKey body) => Waiting.Single(waiting => waiting.Value == body).Key;
    }

    private static EarlyCutoffStackTraces NumberAdding(KeptCompilation kept,
        ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources, params CompiledMethodKey[] added)
    {
        Assert.True(SymbolNumberingFixtures.Number(Numberer(sources), Request(kept) with { Appended = added }).Holds(out var numbered, out var obstacle), obstacle);
        return numbered;
    }

    private static string? Obstacle(KeptCompilation kept, ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>> sources)
    {
        Assert.False(SymbolNumberingFixtures.Number(Numberer(sources), Request(kept)).Holds(out _, out var obstacle));
        return obstacle;
    }
}
