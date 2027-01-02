// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningRegistrationPlannerTests
{
    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(EmissionFixtures.App, "", "Shape", isValueType: false);
    private static readonly (int, string) Types = ((int)RuntimeImportSymbol.ExtendTypes, "4096a");
    private static readonly StaticDataKey Roots = new(StaticDataKind.StaticRootTable, "");

    // The last build may have been without a type that one before it had.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTypesAreRegisteredAgain(bool numbered) => Assert.Equal([((int)RuntimeImportSymbol.ExtendTypes, "4096a")],
        Calls(Layouts(static data => data, Shape), Running(types: numbered ? [Shape.CanonicalName] : [])));

    // The runtime keeps the address and length of the table, which any edit may have moved.
    [Fact]
    public void TheSharedArraysAreRegisteredAgain() => Assert.Equal([Types, ((int)RuntimeImportSymbol.RegisterSharedArrays, "512a 3")],
        Calls(Layouts(static data => data with { SharedArrayTargetsAddress = 512, SharedArrayTargetCount = 3 }), Running()));

    [Fact]
    public void TheTypeObjectsAreRegisteredAgain() => Assert.Equal(
        [Types, ((int)RuntimeImportSymbol.RegisterTypeObjects, "8a 1 16"), ((int)RuntimeImportSymbol.RegisterTypeObjects, "40a 2 16")],
        Calls(Layouts(static data => data with { TypeObjectRuns = [new(8, 1, 16), new(40, 2, 16)] }), Running(data: [(new(StaticDataKind.TypeObject, "Kept"), 8)])));

    // The program told its collector where the table is as it started.
    [Theory]
    [InlineData(64)]
    [InlineData(null)]
    public void TheStaticRootsStayWhereTheyAre(int? before)
    {
        var layouts = Layouts(data => data with { Placements = [KeyValuePair.Create(Roots, new StaticDataPlacement(128, 8))] });
        var running = Running(data: before is { } address ? [(Roots, address)] : []);

        Assert.False(Planner().Plan(running, layouts, Imports).Holds(out _, out var found));
        Assert.Equal("the edit adds more static fields that hold references than there is room for", found);
        Assert.Equal([Types], Calls(layouts, Running(data: [(Roots, 128)])));
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        Assert.Throws<ArgumentNullException>("types", () => new RunningRegistrationPlanner(null!, Resolver()));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new RunningRegistrationPlanner(new TypeRegistrationPlanner(Resolver()), null!));
        Assert.Throws<ArgumentNullException>("running", () => Planner().Plan(null!, EmissionFixtures.Layouts(), Imports));
        Assert.Throws<ArgumentNullException>("layouts", () => Planner().Plan(Running(), null!, Imports));
    }

    // Each call's function and its arguments, an address with an a after it.
    private static (int Function, string Arguments)[] Calls(ManagedLayoutSnapshot layouts, RunningProgram running)
    {
        Assert.True(Planner().Plan(running, layouts, Imports).Holds(out var calls, out var obstacle), obstacle);
        return [.. calls.Calls.Select(static call => (call.Function,
            string.Join(' ', call.Arguments.Select(static argument => argument.IsAddress ? $"{argument.Value}a" : $"{argument.Value}"))))];
    }

    private static RunningRegistrationPlanner Planner() => new(new TypeRegistrationPlanner(Resolver()), Resolver());

    // Each import has its symbol's number for an index.
    private static IRuntimeImportResolver Resolver() => EmissionFixtures.Fake<IRuntimeImportResolver>(static (_, arguments) =>
    {
        Assert.Equal(Imports, arguments[1]);
        return (int)(RuntimeImportSymbol)arguments[0]!;
    });

    private static RunningProgram Running(string[]? types = null, (StaticDataKey Key, int Address)[]? data = null) => new([], "running", new()
    {
        Types = (types ?? []).ToImmutableDictionary(static type => type, static _ => new TypeNumber(1, 1)),
        StaticData = (data ?? []).ToImmutableDictionary(static piece => piece.Key, static piece => new StaticDataPlacement(piece.Address, 8)),
    }, UnitKeptLayouts.None, []);

    private static ManagedLayoutSnapshot Layouts(Func<ManagedStaticData, ManagedStaticData> change, params CliTypeIdentity[] constructed)
    {
        var layouts = EmissionFixtures.Layouts();
        return new(layouts.TypeLayouts with
        {
            ConstructedObjects = constructed.ToImmutableDictionary(static type => type, static _ => new ObjectLayout(1, 8, [])),
        }, change(layouts.StaticData with { TypeTableAddress = 4096 }));
    }
}
