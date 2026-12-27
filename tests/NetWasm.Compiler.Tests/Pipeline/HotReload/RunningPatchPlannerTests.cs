// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningPatchPlannerTests
{
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);
    private static readonly PatchStartCall Registration = new(3, [new(4)]);
    private static readonly PatchSymbolNames Told = new([new(9, [])], []);

    // The running program calls functions 5 and 6 through its table and has 10; function 7 is a library's.
    private readonly RunningProgram _running = new([1, 2, 3], new() { NextFunction = 10 }, UnitKeptLayouts.None, [5, 6]);
    private string? _moved;
    private CutoffFinding<PatchStartCalls> _registered = new PatchStartCalls([Registration]);
    private static readonly ProgramTypeNames Names = new(new(new("NetWasm.CoreLib"), 0x06000123), []);
    private CutoffFinding<PatchSymbolNames> _named = new PatchSymbolNames([], []);
    private int[] _entries = [];

    [Fact]
    public void ThePatchTakesTheChangedFunctionsAndTheAddedOnesButNotThoseThatStartAProgram()
    {
        var content = Plan(_running, [5, 8, 10, 11], starts: [8]);

        Assert.Equal([5, 10, 11], content.Functions);
        Assert.Equal(64, Assert.Single(content.Data).Address);
        Assert.Equal([Registration], content.Registrations);
        Assert.Equal(8, content.StateInitializer);
        Assert.Equal(HotReloadBuild.Identify([1, 2, 3]), content.From);
        Assert.Null(content.Names);
    }

    [Fact]
    public void AFunctionTheRunningProgramCallsDirectlyStartsItAgain() =>
        Assert.Equal("the edit changes 2 functions of its libraries, a first", Obstacle(_running, [5, 7, 9]));

    // The program is past them: what the edit adds there should have run before Main.
    [Theory]
    [InlineData(5)]
    [InlineData(9)]
    [InlineData(10)]
    public void AnotherStartStartsItAgain(int entry)
    {
        _entries = [entry];

        Assert.Equal("the edit changes how the program starts: the form of its Main, or its module initializers", Obstacle(_running, [entry]));
    }

    [Fact]
    public void ATypeLaidOutDifferentlyStartsItAgain()
    {
        _moved = "Shape";

        Assert.Equal("the edit lays Shape out differently", Obstacle(_running, [5]));
    }

    [Fact]
    public void DataTheRuntimeCannotTakeStartsItAgain()
    {
        _registered = CutoffFinding<PatchStartCalls>.Blocked("no room");

        Assert.Equal("no room", Obstacle(_running, [5]));
    }

    [Fact]
    public void NamesTheRunningProgramLacksAreTold()
    {
        _named = Told;

        Assert.Same(Told, Plan(_running, [5], starts: [8]).Names);
    }

    [Fact]
    public void NamesWithoutRoomStartItAgain()
    {
        _named = CutoffFinding<PatchSymbolNames>.Blocked("no room for names");

        Assert.Equal("no room for names", Obstacle(_running, [5]));
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var (layouts, registrations, names) = Collaborators();
        var planner = new RunningPatchPlanner(layouts, registrations, names);
        PatchContent changed = new([], []);

        Assert.Throws<ArgumentNullException>("layouts", () => new RunningPatchPlanner(null!, registrations, names));
        Assert.Throws<ArgumentNullException>("registrations", () => new RunningPatchPlanner(layouts, null!, names));
        Assert.Throws<ArgumentNullException>("names", () => new RunningPatchPlanner(layouts, registrations, null!));
        Assert.Throws<ArgumentNullException>("running", () => planner.Plan(null!, Placed([]), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, changed, null));
        Assert.Throws<ArgumentNullException>("placed", () => planner.Plan(_running, null!, EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, changed, null));
        Assert.Throws<ArgumentNullException>("layouts", () => planner.Plan(_running, Placed([]), null!, UnitKeptLayouts.None, Imports, changed, null));
        Assert.Throws<ArgumentNullException>("changed", () => planner.Plan(_running, Placed([]), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, null!, null));
    }

    private PatchContent Plan(RunningProgram running, ImmutableArray<int> changed, params int[] starts)
    {
        Assert.True(Find(running, changed, starts).Holds(out var content, out var obstacle), obstacle);
        return content;
    }

    private string Obstacle(RunningProgram running, ImmutableArray<int> changed)
    {
        Assert.False(Find(running, changed, [8]).Holds(out _, out var obstacle));
        return obstacle!;
    }

    private CutoffFinding<PatchContent> Find(RunningProgram running, ImmutableArray<int> changed, int[] starts)
    {
        var (layouts, registrations, names) = Collaborators();
        return new RunningPatchPlanner(layouts, registrations, names)
            .Plan(running, Placed(starts), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, new(changed, [new(64, [1])]), Names);
    }

    private (IRunningLayoutComparer, IRunningRegistrationPlanner, IRunningNamePlanner) Collaborators() => (
        EmissionFixtures.Fake<IRunningLayoutComparer>((_, _) => _moved),
        EmissionFixtures.Fake<IRunningRegistrationPlanner>((_, _) => _registered),
        EmissionFixtures.Fake<IRunningNamePlanner>((_, arguments) =>
        {
            Assert.Equal([_running, Imports, Names], [arguments[0], arguments[2], arguments[3]]);
            return _named;
        }));

    private WasmModuleEmissionResult Placed(int[] starts) => new([], 256)
    {
        Parts = new(ImmutableDictionary<string, int>.Empty.Add("b", 7).Add("a", 9).Add("own", 5), [], [], 128) { StartFunctions = [.. starts], EntryFunctions = [.. _entries] },
    };
}
