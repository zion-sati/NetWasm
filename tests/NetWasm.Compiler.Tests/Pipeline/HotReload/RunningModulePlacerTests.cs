// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningModulePlacerTests
{
    private static readonly ProgramTypeNames Names = new(default, []);
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);
    private static readonly RunningDataChanges Data = new([new(8, [1])], [new(12, [2])], [new(16, [3])]);
    private static readonly PatchContent Taken = new([3, 10], []);
    private static readonly BaseModuleChanges Earlier = new("base", [], [], null), Later = new("base", [3, 10], [], null);

    private static readonly ImmutableArray<GivenStaticConstructor> Given = [new(new(EmissionFixtures.App, 0x06000001), [])];

    // Functions a, gone and c, called through the table but for a, and room for 20.
    private static readonly RunningProgram Running = new([1], "running", new()
    {
        Functions = ImmutableDictionary<string, int>.Empty.Add("a", 0).Add("gone", 1).Add("c", 3),
        NextFunction = 10,
        EndFunction = 20,
        EndAddress = 100,
        TypeCapacity = 5,
    }, UnitKeptLayouts.None, [1, 3])
    { WholeModule = "whole", BaseChanges = Earlier, StaticConstructors = Given };

    private string? _differs;
    private CutoffFinding<PatchContent> _patch = Taken;
    private readonly List<object?[]> _written = [];
    private readonly List<object?[]> _planned = [];
    private ImmutableDictionary<int, int>? _relocated;

    // The compiled module's c, b, a are 0 to 2. The emission gave b an index already, which a delegate holds.
    [Fact]
    public void EachFunctionGoesWhereTheRunningProgramHasItOrAfterItsOwn()
    {
        var placed = Place(Emission(("c", 0), ("b", 1), ("a", 2), ("d", 3)), given: (1, 12));

        Assert.Equal(new Dictionary<int, int> { [0] = 3, [1] = 12, [2] = 0, [3] = 13 }, _relocated!.OrderBy(static pair => pair.Key).ToDictionary());
        Assert.Equal(new Dictionary<string, int> { ["a"] = 0, ["gone"] = 1, ["c"] = 3, ["b"] = 12, ["d"] = 13 },
            placed.Emission.Parts!.Functions.OrderBy(static pair => pair.Value).ToDictionary());
        Assert.Equal([3], placed.Emission.Parts.StartFunctions);
        Assert.Equal([13], placed.Emission.Parts.EntryFunctions);
        Assert.Equal([3], placed.Emission.Parts.RuntimeDispatchers);
        Assert.Equal([3], placed.Emission.Parts.AddedTypeObjectFunctions);
        Assert.Equal([9, 9], placed.Emission.Module);
        Assert.Equal(14, placed.Emission.FunctionCount);
        Assert.Same(Taken, placed.Content);
        Assert.Equal(Given, placed.StaticConstructors);
        Assert.Equal("running program: takes 2 functions of an ordinary compile\n", placed.Account);
        // Those of the running program, and every one edits added.
        Assert.Equal([1, 3, 10, 11, 12, 13], placed.SlottedFunctions);
        var request = Assert.IsType<RunningModuleRequest>(Assert.Single(_written)[0]);
        Assert.Equal((Running.Module, Data.Module), (request.Running, request.Data));
        var changed = Assert.IsType<PatchContent>(Assert.Single(_planned)[5]);
        Assert.Equal([3, 12], changed.Functions);
        Assert.Equal(Data.Patch, changed.Data);
        Assert.Equal(Data.Own, changed.OwnData);
        Assert.Same(Later, placed.BaseChanges);
    }

    // The compile's filter dispatcher does not ask a filter that is gone, so its function is not the program's any more; its number stays given.
    [Fact]
    public void AFilterThatIsGoneIsNotAmongTheFunctions()
    {
        var filters = ImmutableDictionary<string, int>.Empty.Add("Stays", 1).Add("Gone", 2);
        var functions = Running.Numbers.Functions.Add(AddedFilterFunctionEmitter.FilterSymbol(1), 4).Add(AddedFilterFunctionEmitter.FilterSymbol(2), 5);

        var placed = Place(Emission(("a", 0), (AddedFilterFunctionEmitter.FilterSymbol(1), 1)), running: Running with { Numbers = Running.Numbers with { Functions = functions, Filters = filters } });

        Assert.Equal(functions.Remove(AddedFilterFunctionEmitter.FilterSymbol(2)).OrderBy(static pair => pair.Value), placed.Emission.Parts!.Functions.OrderBy(static pair => pair.Value));
    }

    [Fact]
    public void AnEditWithoutNewFunctionsLeavesTheCount() => Assert.Equal(10, Place(Emission(("a", 0))).Emission.FunctionCount);

    // The module takes the edit, for a program that starts again from it.
    [Fact]
    public void APatchTheRunningProgramCannotTakeStartsItAgain()
    {
        _patch = CutoffFinding<PatchContent>.Blocked("why");

        var placed = Place(Emission(("a", 0)));

        Assert.Null(placed.Content);
        Assert.Null(placed.BaseChanges);
        // In a program that starts anew nothing was stored before a static constructor could run.
        Assert.Empty(placed.StaticConstructors);
        Assert.Equal("why", placed.RestartReason);
        Assert.Equal("running program: starts again (why)\n", placed.Account);
        Assert.Equal([1, 3], placed.SlottedFunctions);
    }

    [Fact]
    public void AModuleWithAnotherInterfaceCannotTakeItsPlace()
    {
        _differs = "exports";

        Assert.Equal("the edit changes the module's exports", Assert.Throws<RunningProgramObstacleException>(() => Place(Emission(("a", 0)))).Message);
    }

    // The runtime is linked for what the program used of it.
    [Fact]
    public void AnEditThatNeedsMoreOfTheRuntimeCannotTakeItsPlace() =>
        Assert.Equal("the edit needs another of the runtime", Assert.Throws<RunningProgramObstacleException>(() =>
            Place(Emission(("a", 0)) with { RuntimeFeatures = ["had", "another"] }, running: Running with { RuntimeFeatures = ["had"] })).Message);

    [Theory]
    [InlineData(11, 50, 4)]
    [InlineData(1, 101, 4)]
    [InlineData(1, 50, 5)]
    public void WhatDoesNotFitTheRoomForEditsCannotTakeItsPlace(int added, int nextAddress, int types)
    {
        var emission = Emission([.. Enumerable.Range(0, added).Select(static index => ($"new{index}", index))]);
        emission = emission with { Parts = emission.Parts! with { NextAddress = nextAddress } };

        Assert.Equal("the room for what edits add is full",
            Assert.Throws<RunningProgramObstacleException>(() => Place(emission, layouts: Layouts(types))).Message);
    }

    [Fact]
    public void AProgramThatStartsByItselfKeepsItsModule()
    {
        var emission = Emission(("a", 0));
        var factory = Factory();

        var placed = Assert.IsType<StartingModulePlacer>(factory.Create(null)).Place(emission, EmissionFixtures.Layouts(), null, null);

        Assert.Equal(new(emission), placed);
        Assert.IsType<RunningModulePlacer>(factory.Create(Running));
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var (interfaces, data, modules, layouts, relocator, patches, changes) = Collaborators();
        var placer = Factory().Create(Running);
        using var units = new CompiledUnitState(null);

        Assert.Throws<ArgumentNullException>("running", () => new RunningModulePlacer(null!, interfaces, data, modules, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("interfaces", () => new RunningModulePlacer(Running, null!, data, modules, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("data", () => new RunningModulePlacer(Running, interfaces, null!, modules, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("modules", () => new RunningModulePlacer(Running, interfaces, data, null!, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("layouts", () => new RunningModulePlacer(Running, interfaces, data, modules, null!, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("units", () => new RunningModulePlacer(Running, interfaces, data, modules, layouts, null!, patches, changes));
        Assert.Throws<ArgumentNullException>("patches", () => new RunningModulePlacer(Running, interfaces, data, modules, layouts, relocator, null!, changes));
        Assert.Throws<ArgumentNullException>("interfaces", () => new ModulePlacerFactory(null!, data, modules, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("data", () => new ModulePlacerFactory(interfaces, null!, modules, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("modules", () => new ModulePlacerFactory(interfaces, data, null!, layouts, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("layouts", () => new ModulePlacerFactory(interfaces, data, modules, null!, relocator, patches, changes));
        Assert.Throws<ArgumentNullException>("units", () => new ModulePlacerFactory(interfaces, data, modules, layouts, null!, patches, changes));
        Assert.Throws<ArgumentNullException>("patches", () => new ModulePlacerFactory(interfaces, data, modules, layouts, relocator, null!, changes));
        Assert.Throws<ArgumentNullException>("baseChanges", () => new RunningModulePlacer(Running, interfaces, data, modules, layouts, relocator, patches, null!));
        Assert.Throws<ArgumentNullException>("baseChanges", () => new ModulePlacerFactory(interfaces, data, modules, layouts, relocator, patches, null!));
        Assert.Throws<ArgumentNullException>("emission", () => placer.Place(null!, EmissionFixtures.Layouts(), units, null));
        Assert.Throws<ArgumentNullException>("layouts", () => placer.Place(Emission(("a", 0)), null!, units, null));
        Assert.Throws<ArgumentNullException>("units", () => placer.Place(Emission(("a", 0)), EmissionFixtures.Layouts(), null, null));
    }

    private PlacedModule Place(WasmModuleEmissionResult emission, (int Index, int Running)? given = null, ManagedLayoutSnapshot? layouts = null,
        RunningProgram? running = null)
    {
        using var units = new CompiledUnitState(null) { Target = EmittedUnitRelocatorTests.Target(Imports) };
        return Factory().Create(running ?? Running).Place(emission with
        {
            FunctionIndices = new([], [], [], [])
            {
                RunningIndices = given is { } known ? ImmutableDictionary<int, int>.Empty.Add(known.Index, known.Running) : [],
            },
        }, layouts ?? EmissionFixtures.Layouts(), units, Names);
    }

    private ModulePlacerFactory Factory()
    {
        var (interfaces, data, modules, layouts, units, patches, changes) = Collaborators();
        return new(interfaces, data, modules, layouts, units, patches, changes);
    }

    private (IModuleInterfaceComparer, IRunningDataComparer, IRunningModuleWriter, IKeptLayoutReader, IEmittedUnitRelocator, IRunningPatchPlanner,
        IBaseModuleChangeCollector) Collaborators() => (
        EmissionFixtures.Fake<IModuleInterfaceComparer>((_, _) => _differs),
        EmissionFixtures.Fake<IRunningDataComparer>(static (_, _) => Data),
        EmissionFixtures.Fake<IRunningModuleWriter>((_, arguments) =>
        {
            _written.Add(arguments);
            return new RunningModule([9, 9], [3, 12]);
        }),
        EmissionFixtures.Fake<IKeptLayoutReader>(static (_, _) => UnitKeptLayouts.None),
        EmissionFixtures.Fake<IEmittedUnitRelocator>((_, arguments) =>
        {
            _relocated = (ImmutableDictionary<int, int>)arguments[1]!;
            return null;
        }),
        EmissionFixtures.Fake<IRunningPatchPlanner>((_, arguments) =>
        {
            _planned.Add(arguments);
            Assert.Equal(Imports, arguments[4]);
            Assert.Same(Names, arguments[6]);
            return _patch;
        }),
        EmissionFixtures.Fake<IBaseModuleChangeCollector>(static (_, arguments) =>
        {
            Assert.Equal(["whole", Earlier, Taken], arguments);
            return Later;
        }));

    // Function 0 starts the program.
    private static WasmModuleEmissionResult Emission(params (string Name, int Index)[] functions) => new([4], 100)
    {
        FunctionCount = functions.Length,
        Parts = new(functions.ToImmutableDictionary(static function => function.Name, static function => function.Index), [], [], 50) { StartFunctions = [0], EntryFunctions = [functions.Length - 1], RuntimeDispatchers = [0], AddedTypeObjectFunctions = [0] },
    };

    private static ManagedLayoutSnapshot Layouts(int types)
    {
        var layouts = EmissionFixtures.Layouts();
        return new(layouts.TypeLayouts, layouts.StaticData with { TypeDescriptors = [new(default, types, 0, 8, [], null)] });
    }
}
