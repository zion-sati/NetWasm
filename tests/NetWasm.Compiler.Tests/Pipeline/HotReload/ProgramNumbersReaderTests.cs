// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class ProgramNumbersReaderTests
{
    private static readonly StaticDataKey Kept = new(StaticDataKind.StaticField, "kept");
    private static readonly StaticDataKey Laid = new(StaticDataKind.StringLiteral, "laid out");
    private static readonly StaticDataKey Emitted = new(StaticDataKind.StaticInitializerGuard, "emitted");
    private static readonly StackTraceNumbers Symbols = new([], [], [], []);

    private static readonly WasmModuleEmissionResult Placed = new([], 9000)
    {
        FunctionCount = 40,
        Parts = new(ImmutableDictionary<string, int>.Empty.Add("a", 3), [], [KeyValuePair.Create(Emitted, new StaticDataPlacement(300, 4))], 800)
        {
            StackTraces = Symbols,
            Filters = ImmutableDictionary<string, int>.Empty.Add("M@4", 2),
        },
    };

    [Fact]
    public void AnotherBuildsProgramHasNoNumbers() => Assert.Same(ProgramNumbers.None,
        new ProgramNumbersReader().Read(new([], 0), EmissionFixtures.Layouts(), new() { NextFunction = 3 }));

    [Fact]
    public void TheNumbersAreThoseTheCompileGaveAndWhatIsGoneKeepsItsOwn()
    {
        var layouts = EmissionFixtures.Layouts();
        var data = layouts.StaticData with
        {
            Placements = [KeyValuePair.Create(Laid, new StaticDataPlacement(200, 8))],
            StringLiteralsStart = 200,
            StringLiteralsEnd = 208,
            TypeCapacity = 64,
            StaticRootCapacity = 32,
            StaticRootAddresses = [100],
            RuntimeAssemblies = [EmissionFixtures.App],
        };
        var rooms = ImmutableDictionary<StaticDataKind, int>.Empty.Add(StaticDataKind.TypeTable, 128);
        var given = new ProgramNumbers
        {
            Types = ImmutableDictionary<string, TypeNumber>.Empty.Add("Gone", new(7, 7)),
            StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(Kept, new(100, 4)),
            Filters = ImmutableDictionary<string, int>.Empty.Add("Gone@1", 1),
            Rooms = rooms,
        };

        var numbers = new ProgramNumbersReader().Read(Placed, new(layouts.TypeLayouts, data), given);

        Assert.Equal(new(7, 7), numbers.Types["Gone"]);
        Assert.Equal([(Kept, 100), (Laid, 200), (Emitted, 300)],
            numbers.StaticData.OrderBy(static piece => piece.Value.Address).Select(static piece => (piece.Key, piece.Value.Address)));
        Assert.Equal((800, 9000, 40), (numbers.NextAddress, numbers.EndAddress, numbers.NextFunction));
        Assert.Equal(new(200, 8), numbers.StringLiterals);
        Assert.Equal((64, 32, 100), (numbers.TypeCapacity, numbers.StaticRootCapacity, Assert.Single(numbers.StaticRoots)));
        Assert.Equal([EmissionFixtures.App], numbers.Assemblies);
        Assert.Equal(3, numbers.Functions["a"]);
        Assert.Equal((1, 2), (numbers.Filters["Gone@1"], numbers.Filters["M@4"]));
        Assert.Same(Symbols, numbers.StackTraces);
        Assert.Same(rooms, numbers.Rooms);
    }

    // The table is as big as it was when the program started.
    [Fact]
    public void TheRoomForFunctionsStaysThatOfTheFirstCompile()
    {
        Assert.Equal(40 + PatchReserve.HotReload.Functions, new ProgramNumbersReader().Read(Placed, EmissionFixtures.Layouts(), ProgramNumbers.None).EndFunction);
        Assert.Equal(500, new ProgramNumbersReader().Read(Placed, EmissionFixtures.Layouts(), new() { EndFunction = 500 }).EndFunction);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("placed", () => new ProgramNumbersReader().Read(null!, EmissionFixtures.Layouts(), ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("layouts", () => new ProgramNumbersReader().Read(Placed, null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("given", () => new ProgramNumbersReader().Read(Placed, EmissionFixtures.Layouts(), null!));
    }
}
