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
    private static readonly PatchContent Edit = new([4], [new(120, [1])]);
    private readonly List<object?[]> _collected = [];
    private readonly List<object?[]> _named = [];

    [Fact]
    public void TheRunningProgramTakesTheEditFromTheBuildItRuns()
    {
        var served = Plan(Moved, Names);

        Assert.Equal(Ledger with { Symbols = Symbols }, served.Ledger);
        Assert.Equal(Edit with { From = HotReloadBuild.Identify(Running), Names = Names }, served.Content);
        Assert.Null(served.RestartReason);
        Assert.Same(Later, served.BaseChanges);
        Assert.Equal(["whole", Earlier, served.Content], Assert.Single(_collected));
        Assert.Equal((100, 200), (Assert.Single(_named)[1], _named[0][2]));
    }

    // The running program is told only the names it lacks.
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
        var own = Assert.Single(Plan(null, null, new([1], [2, 3])).Content!.OwnData);
        Assert.Equal(42 + SidecarDescriptor.BuildIdOffset, own.Address);
        Assert.Equal([2, 3], own.Data);

        var target = Kept.Plans.Target;
        var plans = Kept.Plans with { Target = target with { ModuleData = target.ModuleData with { SidecarDescriptorAddress = null } } };
        Assert.True(Planner(null).Plan(Options, Kept with { Plans = plans }, new(new(Kept.Facts, new([1], [2])), null), Edit, Ledger).Holds(out var undescribed, out _));
        Assert.Empty(undescribed.Content!.OwnData);
    }

    [Fact]
    public void AnEditOfAFunctionCalledDirectlyStartsTheProgramAgain()
    {
        Assert.True(Planner(null).Plan(Options, Kept, new(new(Kept.Facts, null), null), Edit with { Functions = [4, 5] }, Ledger).Holds(out var served, out _));

        Assert.Equal("the edit changes a function that the running app calls directly", served.RestartReason);
        Assert.Same(Ledger, served.Ledger);
        Assert.Null(served.Content);
        Assert.Null(served.BaseChanges);
        Assert.Empty(_collected);
    }

    [Fact]
    public void NullsAreRefused()
    {
        var names = new KeptSymbolNames(new(Kept.Facts, null), null);
        Assert.Throws<ArgumentNullException>("names", () => new ServedPatchPlanner(null!, StageFixtures.Silent<IBaseModuleChangeCollector>()));
        Assert.Throws<ArgumentNullException>("changes", () => new ServedPatchPlanner(StageFixtures.Silent<IPatchSymbolNamePlanner>(), null!));
        Assert.Throws<ArgumentNullException>("options", () => Planner(null).Plan(null!, Kept, names, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("kept", () => Planner(null).Plan(Options, null!, names, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("names", () => Planner(null).Plan(Options, Kept, null!, Edit, Ledger));
        Assert.Throws<ArgumentNullException>("edit", () => Planner(null).Plan(Options, Kept, names, null!, Ledger));
        Assert.Throws<ArgumentNullException>("ledger", () => Planner(null).Plan(Options, Kept, names, Edit, null!));
    }

    private static KeptCompilation Kept => new(new(Running, [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = Ledger, BaseChanges = Earlier, SlottedFunctions = [3, 4] },
        EditedMethodFixtures.Plans(Program()), new(new(UnitStore.Empty), new(EditedMethodFixtures.Last())), UnitFunctionIndices.Empty);

    private static EarlyCutoffStackTraces Moved => new([], ImmutableDictionary<TracedMethod, UnitLookup<ImmutableArray<StackTraceLocationSymbol>>>.Empty)
    {
        Renamed = [new(5, "Unit::M6000001 in a.cs:line 4")],
        Ledger = Symbols,
    };

    private ServedPatch Plan(EarlyCutoffStackTraces? stackTraces, PatchSymbolNames? told, BuildIdChange? buildId = null)
    {
        Assert.True(Planner(told).Plan(Options, Kept, new(new(Kept.Facts, buildId), stackTraces), Edit, Ledger).Holds(out var served, out _));
        return served;
    }

    private ServedPatchPlanner Planner(PatchSymbolNames? told) => new(
        StageFixtures.Recording<IPatchSymbolNamePlanner>(_named, told), StageFixtures.Recording<IBaseModuleChangeCollector>(_collected, Later));
}
