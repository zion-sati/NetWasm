// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedFilterPlacerTests
{
    private static readonly MethodInstanceModel Edit = Method(0x06000001);
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 13);
    private static readonly ProgramNumbers Running = ProgramNumbers.None with
    {
        Filters = ImmutableDictionary<string, int>.Empty.Add("first", 4).Add("gone", 3),
        Functions = ImmutableDictionary<string, int>.Empty.Add("generated:filter.4#1", 8),
    };

    private ImmutableDictionary<string, int>? _asked;

    // Its number follows those of the program, its function those that edits added, and the dispatcher that was comes after it.
    [Fact]
    public void ANewFilterGetsANumberAndAFunction()
    {
        Assert.True(Place(Ledger, ("first", 4), ("second", 5)).Holds(out var placed, out _));

        Assert.Equal((10, 11), (placed.Added!.FirstFunction, placed.Added.Earlier));
        Assert.Equal([5], placed.Added.Filters.Select(static filter => filter.Id));
        Assert.Equal(12, placed.Ledger!.NextFunction);
        Assert.Equal([new AppendedFilter("second", 5)], placed.Ledger.Filters);
        Assert.Single(placed.Numbers);
        Assert.Same(Running.Filters, _asked);
    }

    // So it is after an undo, whichever compile gave the filter its number.
    [Fact]
    public void AFilterThatTheProgramHasIsNotAdded()
    {
        var ledger = Ledger with { Filters = [new("second", 5)] };

        Assert.True(Place(ledger, ("first", 4), ("second", 5)).Holds(out var placed, out _));

        Assert.Null(placed.Added);
        Assert.Same(ledger, placed.Ledger);
        Assert.Equal([("gone", 3), ("first", 4), ("second", 5)], _asked!.OrderBy(static filter => filter.Value).Select(static filter => (filter.Key, filter.Value)));
    }

    // It has its number again, for the calls that have it still.
    [Fact]
    public void AFilterThatAFullCompileDidWithoutIsAddedAgain()
    {
        Assert.True(Place(Ledger, ("gone", 3), ("first", 4)).Holds(out var placed, out _));

        Assert.Equal([3], placed.Added!.Filters.Select(static filter => filter.Id));
        Assert.Equal([new AppendedFilter("gone", 3)], placed.Ledger!.Filters);
    }

    // A later edit may be undone to any of the code before.
    [Fact]
    public void TheLedgerKeepsTheFiltersOfEarlierEdits()
    {
        Assert.True(Place(Ledger with { Filters = [new("second", 5)] }, ("third", 6)).Holds(out var placed, out _));

        Assert.Equal([new("second", 5), new("third", 6)], placed.Ledger!.Filters);
    }

    [Fact]
    public void AMethodWithoutAFilterNeedsNothing()
    {
        Assert.True(Place(null).Holds(out var placed, out _));

        Assert.Null(placed.Added);
        Assert.Null(placed.Ledger);
    }

    [Fact]
    public void WhatOnlyAFullCompileMakesIsNamed()
    {
        Assert.Equal("Edit has an exception filter", Obstacle(null, ("first", 4)));
        // One place is for the filter, and one for the dispatcher that was.
        Assert.Equal("the room for the functions of edits is full", Obstacle(Ledger with { EndFunction = 11 }, ("second", 5)));
        Assert.True(Place(Ledger with { EndFunction = 12 }, ("second", 5)).Holds(out _, out _));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (placer, written, lowering) = (Placer(), Written(Edited()), Lowering());

        Assert.Throws<ArgumentNullException>("written", () => placer.Place(null!, lowering, Running, Ledger));
        Assert.Throws<ArgumentNullException>("lowering", () => placer.Place(written, null!, Running, Ledger));
        Assert.Throws<ArgumentNullException>("numbers", () => placer.Place(written, lowering, null!, Ledger));
        Assert.Throws<ArgumentNullException>("filters", () => new EditedFilterPlacer(null!));
    }

    private string? Obstacle(PatchLedger? ledger, params (string Name, int Number)[] filters)
    {
        Assert.False(Place(ledger, filters).Holds(out _, out var obstacle));
        return obstacle;
    }

    private CutoffFinding<EditedFilters> Place(PatchLedger? ledger, params (string Name, int Number)[] filters) =>
        Placer(filters).Place(Written(Edited(EditedMethodFixtures.Analysis(Edit))), Lowering(), Running, ledger);

    private EditedFilterPlacer Placer(params (string Name, int Number)[] filters) => new(EmissionFixtures.Fake<IFilterFuncletPlanner>((_, arguments) =>
    {
        Assert.Equal([Edit.CanonicalName], ((IEnumerable<StructuredMethodEmission>)arguments[0]!).Select(static method => method.Identity.CanonicalName));
        _asked = (ImmutableDictionary<string, int>)arguments[1]!;
        return new FilterFuncletPlan([.. filters.Select(static filter => new FilterFunclet(filter.Number, new("Edit"), null!, null!))],
            new Dictionary<ExceptionClauseKey, int> { [default] = 1 })
        { Numbers = filters.ToImmutableDictionary(static filter => filter.Name, static filter => filter.Number) };
    }));

    private static WasmMethodLoweringResult Lowering() => new(ImmutableDictionary<EntityKey, StructuredMethod>.Empty.Add(Edit.Definition.Key, null!), ImmutableDictionary<string, StructuredMethod>.Empty);
}
