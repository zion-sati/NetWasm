// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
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
    private PatchSymbolNames? _told = Told;
    private readonly List<ImmutableArray<WasmStackTraceSymbol>> _renamed = [];

    [Fact]
    public void ThePatchTakesTheChangedFunctionsAndTheAddedOnesButNotThoseThatStartAProgram()
    {
        var content = Plan(_running, [5, 8, 10, 11], starts: [8]);

        Assert.Equal([5, 10, 11], content.Functions);
        Assert.Equal(64, Assert.Single(content.Data).Address);
        Assert.Equal([Registration], content.Registrations);
        Assert.Equal(HotReloadBuild.Identify([1, 2, 3]), content.From);
        Assert.Null(content.Names);
        Assert.Empty(_renamed);
    }

    [Fact]
    public void AFunctionTheRunningProgramCallsDirectlyStartsItAgain() =>
        Assert.Equal("the edit changes 2 functions of its libraries, a first", Obstacle(_running, [5, 7, 9]));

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

    // Symbol 1 keeps its name, 2 has another and 3 is new.
    [Fact]
    public void SymbolsTheRunningProgramNamesDifferentlyAreTold()
    {
        var content = Plan(Traced(), [5]);

        Assert.Same(Told, content.Names);
        Assert.Equal([2, 3], Assert.Single(_renamed).Select(static symbol => symbol.Id));
    }

    [Fact]
    public void ANameThatHoldsIsNotTold()
    {
        Assert.Null(Plan(Traced((1, "M"), (2, "N"), (3, "O")), [5]).Names);
        Assert.Empty(_renamed);
    }

    [Fact]
    public void NamesWithoutRoomStartItAgain()
    {
        _told = null;

        Assert.Equal("the names of the lines the edit moved do not fit the room for edits", Obstacle(Traced(), [5]));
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
        Assert.Throws<ArgumentNullException>("running", () => planner.Plan(null!, Placed([]), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, changed));
        Assert.Throws<ArgumentNullException>("placed", () => planner.Plan(_running, null!, EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, changed));
        Assert.Throws<ArgumentNullException>("layouts", () => planner.Plan(_running, Placed([]), null!, UnitKeptLayouts.None, Imports, changed));
        Assert.Throws<ArgumentNullException>("changed", () => planner.Plan(_running, Placed([]), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, null!));
    }

    private PatchContent Plan(RunningProgram running, ImmutableArray<int> changed, params int[] starts)
    {
        Assert.True(Find(running, changed, starts).Holds(out var content, out var obstacle), obstacle);
        return content;
    }

    private string Obstacle(RunningProgram running, ImmutableArray<int> changed)
    {
        Assert.False(Find(running, changed, []).Holds(out _, out var obstacle));
        return obstacle!;
    }

    private CutoffFinding<PatchContent> Find(RunningProgram running, ImmutableArray<int> changed, int[] starts)
    {
        var (layouts, registrations, names) = Collaborators();
        return new RunningPatchPlanner(layouts, registrations, names)
            .Plan(running, Placed(starts), EmissionFixtures.Layouts(), UnitKeptLayouts.None, Imports, new(changed, [new(64, [1])]));
    }

    private (IRunningLayoutComparer, IRunningRegistrationPlanner, IPatchSymbolNamePlanner) Collaborators() => (
        EmissionFixtures.Fake<IRunningLayoutComparer>((_, _) => _moved),
        EmissionFixtures.Fake<IRunningRegistrationPlanner>((_, _) => _registered),
        EmissionFixtures.Fake<IPatchSymbolNamePlanner>((_, arguments) =>
        {
            _renamed.Add((ImmutableArray<WasmStackTraceSymbol>)arguments[0]!);
            Assert.Equal((128, 256), ((int)arguments[1]!, (int)arguments[2]!));
            return _told;
        }));

    private RunningProgram Traced(params (int Id, string Name)[] names) => _running with
    {
        Numbers = _running.Numbers with
        {
            StackTraces = new((names.Length == 0 ? [(1, "M"), (2, "N in a.cs:line 1")] : names).ToImmutableDictionary(static symbol => symbol.Item1, static symbol => symbol.Item2), [], [], []),
        },
    };

    private static WasmModuleEmissionResult Placed(int[] starts) => new([], 256, StackTraceSymbols: [new(1, "M"), new(2, "N"), new(3, "O")])
    {
        Parts = new(ImmutableDictionary<string, int>.Empty.Add("b", 7).Add("a", 9).Add("own", 5), [], [], 128) { StartFunctions = [.. starts] },
    };
}
