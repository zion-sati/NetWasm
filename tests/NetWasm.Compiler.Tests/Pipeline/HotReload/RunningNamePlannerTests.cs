// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Results;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningNamePlannerTests
{
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);
    private static readonly EntityKey Receiver = new(new("NetWasm.CoreLib"), 0x06000123);
    private static readonly WasmModuleEmissionResult Placed = new([], 256, StackTraceSymbols: [new(1, "M"), new(2, "N"), new(3, "O")])
    {
        Parts = new(ImmutableDictionary<string, int>.Empty, [], [], 128),
        FunctionIndices = new(ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Receiver, new(77)), [], [], []),
    };

    private readonly RunningProgram _running = new([1, 2, 3], "running", new(), UnitKeptLayouts.None, []);
    private readonly List<ImmutableArray<WasmStackTraceSymbol>> _renamed = [];
    private readonly List<(int[] Types, int Address)> _added = [];
    private PatchSymbolNames? _lines = new([new(9, [])], []);
    private PatchSymbolNames? _types = new([new(77, [])], [new(200, [1])]);

    [Fact]
    public void AProgramThatNamesNothingIsToldNothing()
    {
        Assert.Empty(Plan(_running, null).Calls);
        Assert.Empty(_renamed);
        Assert.Empty(_added);
    }

    // Symbol 1 keeps its name, 2 has another and 3 is new.
    [Fact]
    public void LinesTheRunningProgramNamesDifferentlyAreTold()
    {
        Assert.Equal(_lines!.Calls, Plan(Traced(), null).Calls);
        Assert.Equal([2, 3], Assert.Single(_renamed).Select(static symbol => symbol.Id));
    }

    [Fact]
    public void ALineNameThatHoldsIsNotTold()
    {
        Assert.Empty(Plan(Traced((1, "M"), (2, "N"), (3, "O")), null).Calls);
        Assert.Empty(_renamed);
    }

    [Fact]
    public void LineNamesWithoutRoomStartItAgain()
    {
        _lines = null;

        Assert.Equal("the names of the lines the edit moved do not fit the room for edits", Obstacle(Traced(), null));
    }

    // The program's file names types 4 and 5. What the lines' names take of the room, the types' names start after.
    [Fact]
    public void TypesTheRunningProgramCannotNameAreTold()
    {
        var running = Traced() with { NamedTypes = [4, 5] };
        var named = Named(4, 5, 6, 8);

        var both = Plan(running, named);
        Assert.Equal([.. _lines!.Calls, .. _types!.Calls], both.Calls);
        Assert.Equal(_types.Texts, both.Texts);
        _lines = new([new(9, [])], [new(130, [1, 2]), new(128, [1])]);
        Assert.Equal([130, 128, 200], Plan(running, named).Texts.Select(static text => text.Address));
        Assert.Equal(_types.Calls, Plan(_running with { NamedTypes = [4, 5] }, named).Calls);

        Assert.All(_added, static added => Assert.Equal([6, 8], added.Types));
        Assert.Equal([128, 132, 128], _added.Select(static added => added.Address));
    }

    [Fact]
    public void TypesTheRunningProgramNamesAreNotTold()
    {
        Assert.Empty(Plan(_running with { NamedTypes = [4, 5, 6] }, Named(4, 5)).Calls);
        Assert.Empty(_added);
    }

    [Fact]
    public void TypeNamesWithoutRoomStartItAgain()
    {
        _types = null;

        Assert.Equal("the names of the types the edit adds do not fit the room for edits", Obstacle(_running, Named(4)));
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        Assert.Throws<ArgumentNullException>("lines", () => new RunningNamePlanner(null!, Types()));
        Assert.Throws<ArgumentNullException>("types", () => new RunningNamePlanner(Lines(), null!));
        Assert.Throws<ArgumentNullException>("running", () => Planner().Plan(null!, Placed, Imports, null));
        Assert.Throws<ArgumentNullException>("placed", () => Planner().Plan(_running, null!, Imports, null));
    }

    private PatchSymbolNames Plan(RunningProgram running, ProgramTypeNames? types)
    {
        Assert.True(Planner().Plan(running, Placed, Imports, types).Holds(out var names, out var obstacle), obstacle);
        return names;
    }

    private string Obstacle(RunningProgram running, ProgramTypeNames? types)
    {
        Assert.False(Planner().Plan(running, Placed, Imports, types).Holds(out _, out var obstacle));
        return obstacle!;
    }

    private RunningNamePlanner Planner() => new(Lines(), Types());

    private IPatchSymbolNamePlanner Lines() => EmissionFixtures.Fake<IPatchSymbolNamePlanner>((_, arguments) =>
    {
        _renamed.Add((ImmutableArray<WasmStackTraceSymbol>)arguments[0]!);
        Assert.Equal((128, 256), ((int)arguments[1]!, (int)arguments[2]!));
        return _lines;
    });

    private IPatchTypeNamePlanner Types() => EmissionFixtures.Fake<IPatchTypeNamePlanner>((_, arguments) =>
    {
        Assert.Equal((77, 256), ((int)arguments[1]!, (int)arguments[3]!));
        _added.Add(([.. ((ImmutableArray<RuntimeTypeSymbol>)arguments[0]!).Select(static type => type.TypeId)], (int)arguments[2]!));
        return _types;
    });

    private static ProgramTypeNames Named(params int[] types) => new(Receiver, [.. types.Select(static type => new RuntimeTypeSymbol(type, "A", null, "A", "A"))]);

    private RunningProgram Traced(params (int Id, string Name)[] names) => _running with
    {
        Numbers = _running.Numbers with
        {
            StackTraces = new((names.Length == 0 ? [(1, "M"), (2, "N in a.cs:line 1")] : names).ToImmutableDictionary(static symbol => symbol.Item1, static symbol => symbol.Item2), [], [], []),
        },
    };
}
