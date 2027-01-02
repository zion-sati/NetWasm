// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypePlacerTests
{
    private static readonly TypeDefinitionModel Definition = new(new(App, 0x02000005), "", "Added", true, [], []);
    private static readonly AddedType Added = new(Definition, CliTypeIdentity.Named(App, "", "Added", true), 1, new(8, 24, [8]));
    private static readonly AppendedType Earlier = new(CliTypeIdentity.Named(App, "", "Earlier", false), 7, []) { Definition = new(App, 0x02000004) };
    private static readonly EntityKey Receiver = new(new("Library"), 0x06000009);
    private static readonly ImmutableArray<DataSegment> Table = [new(300, [1])];
    private static readonly DataSegment Objects = new(100, [2]);
    private static readonly ImmutableArray<RuntimeTypeSymbol> Names = [new(8, "Added", null, "Added", "Added")];
    private readonly List<object?[]> _laidOut = [];
    private readonly List<object?[]> _written = [];
    private readonly List<object?[]> _sidecars = [];
    private ImmutableArray<CliTypeIdentity> _missing = [Added.Identity];
    private string? _obstacle;
    private CutoffFinding<AddedTypeLayouts> _layouts = new AddedTypeLayouts([Added], [], [], []);
    private CutoffFinding<DataSegment[]> _table = Table.ToArray();
    private CutoffFinding<AppendedTypeObjects>? _objects;
    private CutoffFinding<AddedTypeRelations>? _related;

    [Fact]
    public void TheProgramHasTheTypesFromNowOn()
    {
        var kept = Kept();

        Assert.True(Place(kept, takesNames: true).Holds(out var placed, out var obstacle), obstacle);

        Assert.Equal([Earlier.Definition, Definition.Key], placed.Facts.PatchLedger!.Types.Select(static type => type.Definition));
        Assert.Equal(new TypeNumber(8, 8), placed.Plans.Numbers.Types[Added.Identity.CanonicalName]);
        Assert.Equal(24, placed.Units.Answers.Get<ObjectLayout>(UnitQueryKind.ObjectLayout, Added.Identity.CanonicalName).Size);
        // The next number, and the layouts of what the program had.
        Assert.Equal((8, WasmTarget.Wasm32), (_laidOut[0][1], _laidOut[0][2]));
        Assert.Same(kept.Units.Answers, _laidOut[0][3]);
        Assert.Equal(new TypeNumber(8, 8), ((KeptCompilation)_written[0][1]!).Plans.Numbers.Types[Added.Identity.CanonicalName]);
        Assert.Equal([.. Table, Objects], placed.AppendedTypes!.Data);
        Assert.Equal(Names, placed.AppendedTypes.Names);
        Assert.Equal(6, placed.AppendedTypes.NameReceiver);
        // The runtime learns the types before their Type objects. A page that opens later has read the table.
        var (imports, selection) = (WasmRuntimeImports.CreateCatalog(), kept.Plans.Target.RuntimeImportSelection);
        var (types, objects) = (placed.AppendedTypes.Registrations[0], placed.AppendedTypes.Registrations[1]);
        Assert.Equal(2, placed.AppendedTypes.Registrations.Length);
        Assert.Equal(imports.Resolve(RuntimeImportSymbol.ExtendTypes, selection), types.Function);
        Assert.Equal([new PatchStartArgument(300, IsAddress: true)], types.Arguments);
        Assert.Equal(imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, selection), objects.Function);
        Assert.Equal([new PatchStartArgument(100, IsAddress: true), new(1), new(16)], objects.Arguments);
        Assert.Equal([new TypeObjectRun(100, 1, 16)], placed.AppendedTypes.Objects);
    }

    // The files a page that opens after the edit reads have the names too; a program may have none, or a method for them the
    // compile left out.
    [Fact]
    public void TheFileOfNamesTakesThem()
    {
        var file = new byte[SymbolSidecarWriter.HeaderSize];

        Assert.True(Place(Kept(file), takesNames: false).Holds(out var named, out _));
        Assert.Equal([9], named.Facts.TypeSymbols!);
        Assert.Equal([file, Names], Assert.Single(_sidecars));
        Assert.Null(named.AppendedTypes!.NameReceiver);
        Assert.True(Place(Kept([]), takesNames: true).Holds(out var nameless, out _));
        Assert.Empty(nameless.Facts.TypeSymbols!);
        Assert.True(Place(Kept() with { Plans = Kept().Plans with { Target = Kept().Plans.Target with { FunctionIndices = Plans(Program()).Target.FunctionIndices } } }, takesNames: true).Holds(out var unheard, out _));
        Assert.Null(unheard.AppendedTypes!.NameReceiver);
    }

    [Fact]
    public void AnEditThatAddsNoneChangesNothing()
    {
        var (kept, unpatched) = (Kept(), Kept() with { Facts = Kept().Facts with { PatchLedger = null } });

        Assert.True(Place(unpatched, true).Holds(out var same, out _));
        Assert.Same(unpatched, same);
        _missing = [];
        Assert.True(Place(kept, true).Holds(out same, out _));
        Assert.Same(kept, same);
    }

    [Fact]
    public void WhatStandsInTheWayIsSaid()
    {
        _obstacle = "is generic";
        Assert.Equal("is generic", Obstacle());
        (_obstacle, _layouts) = (null, CutoffFinding<AddedTypeLayouts>.Blocked("no base"));
        Assert.Equal("no base", Obstacle());
        (_layouts, _table) = (new AddedTypeLayouts([Added], [], [], []), CutoffFinding<DataSegment[]>.Blocked("full"));
        Assert.Equal("full", Obstacle());
        _objects = CutoffFinding<AppendedTypeObjects>.Blocked("crowded");
        Assert.Equal("crowded", Obstacle());
        _related = CutoffFinding<AddedTypeRelations>.Blocked("an interface is gone");
        Assert.Equal("an interface is gone", Obstacle());

        string Obstacle()
        {
            Assert.False(Place(Kept(), true).Holds(out _, out var obstacle));
            return obstacle;
        }
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var parts = new object?[]
        {
            StageFixtures.Silent<IAddedTypeReader>(), Array.Empty<IAddedTypeObstacleFinder>(),
            StageFixtures.Silent<IAddedTypeLayouter>(), StageFixtures.Silent<IAddedTypeRelationReader>(), new AppendedTypeEncoder(), StageFixtures.Silent<IAppendedTypeObjectPlacer>(), new AppendedTypeJoiner(new NullableTypeResolver()), StageFixtures.Silent<IAppendedTypeTableWriter>(),
            StageFixtures.Silent<IAppendedTypeNamer>(), StageFixtures.Silent<ITypeSymbolSidecarExtender>(), StageFixtures.Silent<ITypeRegistrationPlanner>(),
        };
        string[] names = ["types", "obstacles", "layouter", "relations", "encoder", "objects", "joiner", "tables", "namer", "sidecars", "registrations"];
        for (var part = 0; part < parts.Length; part++)
        {
            var some = parts.Select((value, at) => at == part ? null : value).ToArray();
            Assert.Throws<ArgumentNullException>(names[part], () => Made(some));
        }
        var (placer, request, written, metadata) = (Made(parts), Request(false), Written(Edited()), EditedMethodFixtures.Metadata());
        Assert.Throws<ArgumentNullException>("request", () => placer.Place(null!, Kept(), written, metadata));
        Assert.Throws<ArgumentNullException>("kept", () => placer.Place(request, null!, written, metadata));
        Assert.Throws<ArgumentNullException>("written", () => placer.Place(request, Kept(), null!, metadata));
        Assert.Throws<ArgumentNullException>("metadata", () => placer.Place(request, Kept(), written, null!));

        static AppendedTypePlacer Made(object?[] part) => new((IAddedTypeReader)part[0]!, (IEnumerable<IAddedTypeObstacleFinder>)part[1]!,
            (IAddedTypeLayouter)part[2]!, (IAddedTypeRelationReader)part[3]!, (IAppendedTypeEncoder)part[4]!, (IAppendedTypeObjectPlacer)part[5]!, (IAppendedTypeJoiner)part[6]!,
            (IAppendedTypeTableWriter)part[7]!, (IAppendedTypeNamer)part[8]!, (ITypeSymbolSidecarExtender)part[9]!, (ITypeRegistrationPlanner)part[10]!);
    }

    private CutoffFinding<KeptCompilation> Place(KeptCompilation kept, bool takesNames) => new AppendedTypePlacer(
        EmissionFixtures.Fake<IAddedTypeReader>((_, _) => _missing), [EmissionFixtures.Fake<IAddedTypeObstacleFinder>((_, _) => null), EmissionFixtures.Fake<IAddedTypeObstacleFinder>((_, _) => _obstacle)],
        StageFixtures.Recording<IAddedTypeLayouter>(_laidOut, _layouts),
        EmissionFixtures.Fake<IAddedTypeRelationReader>((_, given) => _related ?? new AddedTypeRelations((ImmutableArray<AddedType>)given![0]!, ImmutableDictionary<int, ImmutableArray<int>>.Empty)),
        new AppendedTypeEncoder(), EmissionFixtures.Fake<IAppendedTypeObjectPlacer>((_, given) => _objects ?? new AppendedTypeObjects(
            ((PatchLedger)given![1]!) with { Types = [Earlier, .. (ImmutableArray<AppendedType>)given[0]!] }, (ImmutableArray<AppendedType>)given[0]!, [Objects], [new(100, 1, 16)])),
        new AppendedTypeJoiner(new NullableTypeResolver()), StageFixtures.Recording<IAppendedTypeTableWriter>(_written, _table),
        EmissionFixtures.Fake<IAppendedTypeNamer>((_, _) => Names), StageFixtures.Recording<ITypeSymbolSidecarExtender>(_sidecars, new byte[] { 9 }),
        new TypeRegistrationPlanner(WasmRuntimeImports.CreateCatalog())).Place(Request(takesNames), kept, Written(Edited()),
            EditedMethodFixtures.Metadata(EmissionFixtures.Fake<ITypeRepository>((_, _) => Definition)));

    private static EarlyCutoffRequest Request(bool takesNames) => new(EmissionFixtures.Options with { Target = WasmTarget.Wasm32 }, EmissionFixtures.Snapshot,
        EmissionFixtures.Preparation(StageFixtures.Program) with { TypeNameReceiver = takesNames ? Receiver : null }, StageFixtures.Inputs);

    private static KeptCompilation Kept(byte[]? typeSymbols = null)
    {
        var plans = Plans(Program());
        return new(new([1], [], [], []),
            new("", 96, StageFixtures.Manifest, [], [], null, false, typeSymbols, null) { PatchLedger = new(100, 200, 1, 10, 20) { Types = [Earlier] } },
            plans with
            {
                Target = plans.Target with
                {
                    FunctionIndices = plans.Target.FunctionIndices with { DirectMethods = ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Receiver, new(6)) },
                    RuntimeImportSelection = plans.Target.RuntimeImportSelection with { IncludeTypeExtension = true },
                },
                Numbers = ProgramNumbers.None with
                {
                    Types = ImmutableDictionary<string, TypeNumber>.Empty.Add("object", new(1, 6)).Add("earlier", new(7, 7)),
                    StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(new(StaticDataKind.TypeTable, ""), new(300, 64)),
                },
            }, new(new(UnitStore.Empty), new(Last())), UnitFunctionIndices.Empty);
    }
}
