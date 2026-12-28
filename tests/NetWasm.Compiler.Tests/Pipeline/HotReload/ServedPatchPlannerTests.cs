// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class ServedPatchPlannerTests
{
    private static readonly byte[] Running = [1];
    private static readonly CompilerOptions Options = EmissionFixtures.Options with { HotReloadBase = "whole" };
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);
    private static readonly PatchSymbolLedger Symbols = new(9, []);
    private static readonly PatchSymbolNames Names = new([], []);
    private static readonly BaseModuleChanges Earlier = new("base", [3], [], null), Later = new("base", [3, 4], [], null);
    private static readonly EditedMethodPatch Edit = new(new Dictionary<int, byte[]> { [2] = [7] }, new([4], [new(120, [1])]));
    private readonly List<object?[]> _collected = [];
    private readonly List<object?[]> _named = [];
    private readonly List<object?[]> _identified = [];
    private readonly List<object?[]> _types = [];

    [Fact]
    public void TheRunningProgramTakesTheEditFromTheBuildItRuns()
    {
        var served = Plan(Moved, Names);

        Assert.Equal(Ledger with { Symbols = Symbols }, served.Ledger);
        Assert.Equal(Edit.Content with { From = HotReloadBuild.Identify(Running), Names = Names }, served.Content);
        Assert.Equal("next", served.Id);
        Assert.Equal([HotReloadBuild.Identify(Running), Edit, null], Assert.Single(_identified));
        Assert.Null(served.RestartReason);
        Assert.Same(Later, served.BaseChanges);
        Assert.Equal(["whole", Earlier, served.Content], Assert.Single(_collected));
        Assert.Equal((100, 200), (Assert.Single(_named)[1], _named[0][2]));
    }

    // The names of the types the edit adds lie behind those of the lines it moved.
    [Theory]
    [InlineData(false, 100)]
    [InlineData(true, 114)]
    public void TheNamesOfAddedTypesAreTold(bool movesLines, int next)
    {
        var lines = new PatchSymbolNames([new(1, [])], [new(110, [1, 2, 3, 4])]);
        var types = new PatchSymbolNames([new(2, [])], [new(150, [5])]);
        var kept = Kept with { AppendedTypes = new([], [new(8, [])], [new(41, "Added", null, "Added", "Added")]) { NameReceiver = 6 } };

        Assert.True(Planner(lines, types).Plan(Options, kept, new(new(Kept.Facts, null), movesLines ? Moved : null), Edit, Ledger).Holds(out var served, out _));

        Assert.Equal(movesLines ? [1, 2] : [2], served.Content!.Names!.Calls.Select(static call => call.Function));
        Assert.Equal(movesLines ? [110, 150] : [150], served.Content.Names.Texts.Select(static text => text.Address));
        Assert.Equal([kept.AppendedTypes.Names, 6, next, 200], Assert.Single(_types));
    }

    [Fact]
    public void NamesOfAddedTypesThatDoNotFitAreAnObstacle()
    {
        var kept = Kept with { AppendedTypes = new([], [new(8, [])], []) { NameReceiver = 6 } };

        Assert.False(Planner(null).Plan(Options, kept, new(new(Kept.Facts, null), null), Edit, Ledger).Holds(out _, out var obstacle));
        Assert.Equal("the names of the types the edit adds do not fit the room for edits", obstacle);
        // A program without names is told none.
        Assert.True(Planner(null).Plan(Options, Kept with { AppendedTypes = kept.AppendedTypes with { NameReceiver = null } }, new(new(Kept.Facts, null), null), Edit, Ledger)
            .Holds(out var served, out _));
        Assert.Null(served.Content!.Names);
    }

    [Fact]
    public void OnlyNewNamesAreTold()
    {
        var unmoved = Plan(Moved with { Renamed = [] }, null);
        Assert.Null(unmoved.Content!.Names);
        Assert.Same(Symbols, unmoved.Ledger.Symbols);

        Assert.Same(Ledger, Plan(null, null).Ledger);
        Assert.Empty(_named);
    }

    [Fact]
    public void NamesThatDoNotFitTakeAFullCompile()
    {
        Assert.False(Planner(null).Plan(Options, Kept, new(new(Kept.Facts, null), Moved), Edit, Ledger).Holds(out _, out var obstacle));
        Assert.Equal("the names of the lines the edit moved do not fit the room for edits", obstacle);
    }

    // Its files of names belong to the build it started from.
    [Fact]
    public void WhichBuildItIsStaysTheRunningProgramsOwn()
    {
        var symbols = new BuildIdChange([1], [2, 3]);
        var own = Assert.Single(Plan(null, null, symbols).Content!.OwnData);
        Assert.Same(symbols, Assert.Single(_identified)[2]);
        Assert.Equal(42 + SidecarDescriptor.BuildIdOffset, own.Address);
        Assert.Equal([2, 3], own.Data);

        var target = Kept.Plans.Target;
        var plans = Kept.Plans with { Target = target with { ModuleData = target.ModuleData with { SidecarDescriptorAddress = null } } };
        Assert.True(Planner(null).Plan(Options, Kept with { Plans = plans }, new(new(Kept.Facts, new([1], [2])), null), Edit, Ledger).Holds(out var undescribed, out _));
        Assert.Empty(undescribed.Content!.OwnData);
    }

    // The build of an edit is not the digest of its module.
    [Fact]
    public void ALaterEditGoesOnFromTheBuildOfTheLast()
    {
        var kept = Kept with { Facts = Kept.Facts with { HotReloadId = "last" } };

        Assert.True(Planner(null).Plan(Options, kept, new(new(kept.Facts, null), null), Edit, Ledger).Holds(out var served, out _));

        Assert.Equal("last", served.Content!.From);
        Assert.Equal("last", Assert.Single(_identified)[0]);
    }

    [Fact]
    public void AnEditOfAFunctionCalledDirectlyStartsTheProgramAgain()
    {
        Assert.True(Planner(null).Plan(Options, Kept, new(new(Kept.Facts, null), null), Edit with { Content = Edit.Content with { Functions = [4, 5] } }, Ledger).Holds(out var served, out _));

        Assert.Equal("the edit changes a function that the running app calls directly", served.RestartReason);
        Assert.Same(Ledger, served.Ledger);
        Assert.Null(served.Content);
        Assert.Null(served.BaseChanges);
        Assert.Equal("next", served.Id);
        Assert.Empty(_collected);
    }

    [Fact]
    public void NullsAreRefused()
    {
        var names = new KeptSymbolNames(new(Kept.Facts, null), null);
        Assert.Throws<ArgumentNullException>("names", () => new ServedPatchPlanner(null!, StageFixtures.Silent<IBaseModuleChangeCollector>(), StageFixtures.Silent<IServedBuildIdentifier>(), StageFixtures.Silent<IPatchTypeNamePlanner>()));
        Assert.Throws<ArgumentNullException>("changes", () => new ServedPatchPlanner(StageFixtures.Silent<IPatchSymbolNamePlanner>(), null!, StageFixtures.Silent<IServedBuildIdentifier>(), StageFixtures.Silent<IPatchTypeNamePlanner>()));
        Assert.Throws<ArgumentNullException>("builds", () => new ServedPatchPlanner(StageFixtures.Silent<IPatchSymbolNamePlanner>(), StageFixtures.Silent<IBaseModuleChangeCollector>(), null!, StageFixtures.Silent<IPatchTypeNamePlanner>()));
        Assert.Throws<ArgumentNullException>("types", () => new ServedPatchPlanner(StageFixtures.Silent<IPatchSymbolNamePlanner>(), StageFixtures.Silent<IBaseModuleChangeCollector>(), StageFixtures.Silent<IServedBuildIdentifier>(), null!));
        Assert.Throws<ArgumentNullException>("options", () => Planner(null).Plan(null!, Kept, names, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("kept", () => Planner(null).Plan(Options, null!, names, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("names", () => Planner(null).Plan(Options, Kept, null!, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("edit", () => Planner(null).Plan(Options, Kept, names, null!, Ledger));
        Assert.Throws<ArgumentNullException>("ledger", () => Planner(null).Plan(Options, Kept, names, Edit, null!));
    }

    private static KeptCompilation Kept => new(new(Running, [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = Ledger, BaseChanges = Earlier, SlottedFunctions = [3, 4] },
        EditedMethodFixtures.Plans(Program()), new(new(UnitStore.Empty), new(EditedMethodFixtures.Last())), UnitFunctionIndices.Empty);

    private static EarlyCutoffStackTraces Moved => new(ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty)
    {
        Renamed = [new(5, "Unit::M6000001 in a.cs:line 4")],
        Ledger = Symbols,
    };

    private ServedPatch Plan(EarlyCutoffStackTraces? stackTraces, PatchSymbolNames? told, BuildIdChange? buildId = null)
    {
        Assert.True(Planner(told).Plan(Options, Kept, new(new(Kept.Facts, buildId), stackTraces), Edit, Ledger).Holds(out var served, out _));
        return served;
    }

    private ServedPatchPlanner Planner(PatchSymbolNames? told, PatchSymbolNames? types = null) => new(
        StageFixtures.Recording<IPatchSymbolNamePlanner>(_named, told), StageFixtures.Recording<IBaseModuleChangeCollector>(_collected, Later),
        StageFixtures.Recording<IServedBuildIdentifier>(_identified, "next"), StageFixtures.Recording<IPatchTypeNamePlanner>(_types, types));
}
