// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Tests.Units;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RemovedTypePlacerTests
{
    private static readonly OlderImage Circle = new("App", new(1, 1), [1], [0x02000003]), Square = new("App", new(2, 2), [2], [0x02000004]);
    private static readonly WrittenMethods None = Written(Edited());
    private readonly List<object?[]> _written = [], _placed = [];
    private DataSegment[] _table = [new(300, [1])];

    // The runtime reads the table again, as after an edit that adds a type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEditThatTakesATypeAwayOrBringsItBackWritesTheTable(bool back)
    {
        var (kept, request) = (Kept(), back ? Request([Circle, Square], [Square]) : Request([Square], [Circle, Square]));

        Assert.True(Placer(kept).Place(request, kept, None, EditedMethodFixtures.Metadata()).Holds(out var placed, out var obstacle), obstacle);

        Assert.Equal(_table, placed.AppendedTypes!.Data);
        Assert.Empty(placed.AppendedTypes.Names);
        var call = Assert.Single(placed.AppendedTypes.Registrations);
        Assert.Equal(WasmRuntimeImports.CreateCatalog().Resolve(RuntimeImportSymbol.ExtendTypes, kept.Plans.Target.RuntimeImportSelection), call.Function);
        Assert.Equal([new PatchStartArgument(300, IsAddress: true)], call.Arguments);
        Assert.Equal((0, 0), (((AddedTypeRelations)_written[0][0]!).Types.Length, ((AddedTypeRelations)_written[0][0]!).Converted.Count));
        Assert.Equal([kept, request], _written[0][1..]);
        Assert.Same(request, _placed[0][0]);
    }

    // The same types in files of other builds: an edit may bring one back and take it away again before the next compile.
    [Fact]
    public void AnEditThatLeavesTheTypesWritesNone()
    {
        var kept = Kept();

        Assert.True(Placer(kept).Place(Request([Circle, Square], [new("App", new(3, 3), [3], [0x02000004, 0x02000003])]), kept, None, EditedMethodFixtures.Metadata()).Holds(out var placed, out _));

        Assert.Same(kept, placed);
        Assert.Empty(_written);
    }

    [Fact]
    public void AnEditThatAddsATypeHasWrittenIt()
    {
        var kept = Kept() with { AppendedTypes = new([], [], []) };

        Assert.True(Placer(kept).Place(Request([], [Circle]), Kept(), None, EditedMethodFixtures.Metadata()).Holds(out var placed, out _));

        Assert.Same(kept, placed);
        Assert.Empty(_written);
    }

    [Fact]
    public void ATypeTheProgramHadNoUseForChangesNothing()
    {
        _table = [];
        var kept = Kept();

        Assert.True(Placer(kept).Place(Request([], [Circle]), kept, None, EditedMethodFixtures.Metadata()).Holds(out var placed, out _));

        Assert.Same(kept, placed);
    }

    [Fact]
    public void WhatHasNoRoomSaysSo()
    {
        var (kept, request) = (Kept(), Request([], [Circle]));
        var registrations = new TypeRegistrationPlanner(WasmRuntimeImports.CreateCatalog());
        var full = StageFixtures.Recording<IAppendedTypeTableWriter>(_written, CutoffFinding<DataSegment[]>.Blocked("full"));
        var blocked = StageFixtures.Recording<IAppendedTypePlacer>(_placed, CutoffFinding<KeptCompilation>.Blocked("blocked"));

        Assert.False(new RemovedTypePlacer(Appended(kept), full, registrations).Place(request, kept, None, EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("full", obstacle);
        Assert.False(new RemovedTypePlacer(blocked, full, registrations).Place(request, kept, None, EditedMethodFixtures.Metadata()).Holds(out _, out obstacle));
        Assert.Equal("blocked", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (appended, tables, registrations) = (StageFixtures.Silent<IAppendedTypePlacer>(), StageFixtures.Silent<IAppendedTypeTableWriter>(), StageFixtures.Silent<ITypeRegistrationPlanner>());
        Assert.Throws<ArgumentNullException>("appended", () => new RemovedTypePlacer(null!, tables, registrations));
        Assert.Throws<ArgumentNullException>("tables", () => new RemovedTypePlacer(appended, null!, registrations));
        Assert.Throws<ArgumentNullException>("registrations", () => new RemovedTypePlacer(appended, tables, null!));
        Assert.Throws<ArgumentNullException>("request", () => new RemovedTypePlacer(appended, tables, registrations).Place(null!, Kept(), None, EditedMethodFixtures.Metadata()));
    }

    private RemovedTypePlacer Placer(KeptCompilation placed) => new(Appended(placed), StageFixtures.Recording<IAppendedTypeTableWriter>(_written, (CutoffFinding<DataSegment[]>)_table),
        new TypeRegistrationPlanner(WasmRuntimeImports.CreateCatalog()));

    private IAppendedTypePlacer Appended(KeptCompilation placed) => StageFixtures.Recording<IAppendedTypePlacer>(_placed, (CutoffFinding<KeptCompilation>)placed!);

    private static EarlyCutoffRequest Request(ImmutableArray<OlderImage> before, ImmutableArray<OlderImage> now) => RoundFixtures.Request() with
    {
        Inputs = EarlyCutoffFixtures.Observation(CompilationInputs.Empty with { OlderImages = before }, CompilationInputs.Empty with { OlderImages = now }),
    };

    private static KeptCompilation Kept() => RoundFixtures.Kept(ledger: new(100, 200, 1, 10, 20)) with
    {
        Plans = Plans(Program()) with
        {
            Target = Plans(Program()).Target with { RuntimeImportSelection = Plans(Program()).Target.RuntimeImportSelection with { IncludeTypeExtension = true } },
            Numbers = ProgramNumbers.None with { StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(new(StaticDataKind.TypeTable, ""), new(300, 64)) },
        },
    };
}
