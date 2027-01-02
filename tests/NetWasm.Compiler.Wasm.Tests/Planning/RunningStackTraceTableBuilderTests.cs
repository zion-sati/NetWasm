// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class RunningStackTraceTableBuilderTests
{
    private static readonly EntityKey Kept = new(new("App"), 0x06000001);
    private static readonly EntityKey Gone = new(new("App"), 0x06000002);
    private static readonly EntityKey Added = new(new("App"), 0x06000003);
    private static readonly EntityKey Generic = new(new("App"), 0x06000004);

    // IDs 1 to 6: a method with a line, one the edit takes away, and an instance with a line.
    private static readonly StackTraceNumbers Running = new(
        new Dictionary<int, string> { [1] = "Kept", [2] = "Gone", [3] = "G", [4] = "Kept in a.cs:line 1", [5] = "Gone in a.cs:line 2", [6] = "G in a.cs:line 3" }
            .ToImmutableDictionary(),
        new Dictionary<EntityKey, int> { [Kept] = 1, [Gone] = 2 }.ToImmutableDictionary(),
        ImmutableDictionary<string, int>.Empty.Add("G<int>", 3),
        new Dictionary<int, EditedMethodSymbols> { [1] = Lines(1, 4), [2] = Lines(2, 5), [3] = Lines(3, 6) }.ToImmutableDictionary());

    [Fact]
    public void WhatTheRunningProgramShowsKeepsItsSymbolsAndTheRestFollow()
    {
        var table = Builder().Build([(Kept, "Kept"), (Added, "Added")], [new("G<int>", Generic, "G"), new("G<long>", Generic, "G")],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty
                .Add(Kept, [new(0, "a.cs", 11)]).Add(Generic, [new(0, "a.cs", 3)]).Add(Added, []));

        Assert.Equal((1, 7, 3, 8), (table.DirectMethodIds[Kept], table.DirectMethodIds[Added], table.ConstructedMethodIds["G<int>"], table.ConstructedMethodIds["G<long>"]));
        Assert.Equal(["Kept", "Gone", "G", "Kept in a.cs:line 11", "Gone in a.cs:line 2", "G in a.cs:line 3", "Added", "G", "G in a.cs:line 3"],
            table.Symbols.Select(static symbol => symbol.Name));
        Assert.Equal(Enumerable.Range(1, 9), table.Symbols.Select(static symbol => symbol.Id));
        Assert.Equal([1, 3, 8], table.LocationSymbols.Keys.Order());
        Assert.Equal([new(0, 9)], table.LocationSymbols[8]);
        // The next compile starts from all of it, the method that is gone too.
        Assert.Equal([1, 2, 7], table.Numbers!.Methods.Values.Order());
        Assert.Equal([3, 8], table.Numbers.Instances.Values.Order());
        Assert.Equal([1, 2, 3, 8], table.Numbers.Lines.Keys.Order());
        Assert.Equal(table.Symbols.Length, table.Numbers.Names.Count);
    }

    // A line of code that changed takes a symbol of its own, since the version before may still run.
    [Fact]
    public void AMethodWhoseCodeChangedTakesNewSymbolsForItsNewLines()
    {
        var table = Builder().Build([(Kept, "Kept")], [],
            ImmutableDictionary<EntityKey, ImmutableArray<WasmSourceLocation>>.Empty.Add(Kept, [new(6, "a.cs", 2), new(0, "a.cs", 1)]));

        Assert.Equal([new(0, 4), new(6, 7)], table.LocationSymbols[1]);
        Assert.Equal("Kept in a.cs:line 2", table.Symbols[^1].Name);
    }

    [Fact]
    public void AProgramWithoutSymbolsStartsAtOne() => Assert.Equal(1, new RunningStackTraceTableBuilder(new([], [], [], []), new EditedSymbolPlanner(),
        new MovedLineNamer(), new SymbolNamesFactory()).Build([(Kept, "Kept")], [], []).DirectMethodIds[Kept]);

    [Fact]
    public void TheFactoryPicksByWhetherAProgramRuns()
    {
        var factory = new StackTraceTableBuilderFactory(new EditedSymbolPlanner(), new MovedLineNamer(), new SymbolNamesFactory());

        Assert.IsType<StartingStackTraceTableBuilder>(factory.Create(null));
        Assert.IsType<RunningStackTraceTableBuilder>(factory.Create(Running));
        Assert.Throws<ArgumentNullException>("edited", () => new StackTraceTableBuilderFactory(null!, new MovedLineNamer(), new SymbolNamesFactory()));
        Assert.Throws<ArgumentNullException>("moved", () => new StackTraceTableBuilderFactory(new EditedSymbolPlanner(), null!, new SymbolNamesFactory()));
        Assert.Throws<ArgumentNullException>("names", () => new StackTraceTableBuilderFactory(new EditedSymbolPlanner(), new MovedLineNamer(), null!));
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        Assert.Throws<ArgumentNullException>("running", () => new RunningStackTraceTableBuilder(null!, new EditedSymbolPlanner(), new MovedLineNamer(), new SymbolNamesFactory()));
        Assert.Throws<ArgumentNullException>("edited", () => new RunningStackTraceTableBuilder(Running, null!, new MovedLineNamer(), new SymbolNamesFactory()));
        Assert.Throws<ArgumentNullException>("moved", () => new RunningStackTraceTableBuilder(Running, new EditedSymbolPlanner(), null!, new SymbolNamesFactory()));
        Assert.Throws<ArgumentNullException>("names", () => new RunningStackTraceTableBuilder(Running, new EditedSymbolPlanner(), new MovedLineNamer(), null!));
        Assert.Throws<ArgumentNullException>("directMethods", () => Builder().Build(null!, [], []));
        Assert.Throws<ArgumentNullException>("constructedMethods", () => Builder().Build([], null!, []));
        Assert.Throws<ArgumentNullException>("sourceLocations", () => Builder().Build([], [], null!));
    }

    private static RunningStackTraceTableBuilder Builder() => new(Running, new EditedSymbolPlanner(), new MovedLineNamer(), new SymbolNamesFactory());

    private static EditedMethodSymbols Lines(int method, int symbol) => new(method, [new(0, symbol)], [], []);
}
