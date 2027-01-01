// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Emission;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class SharedArrayTypePlacerTests
{
    private static readonly CliTypeIdentity Leaf = CliTypeIdentity.Named(App, "", "Leaf", false), Unnumbered = CliTypeIdentity.Named(App, "", "Unnumbered", false);
    private static readonly WrittenMethods None = Written(Edited());
    private readonly List<object?[]> _placed = [];

    // The program makes vectors and arrays of two dimensions, and one target follows the shapes: type 30, which a vector of type 5 converts to.
    private static readonly int[] Table = [10, 0, 11, 0, 30, 10, 5];

    // Those of every edit since the last full compile, for the page may start with the module of this one.
    [Fact]
    public void WhatASharedArrayConvertsToFollowsWhatTheTableHas()
    {
        var types = new[] { CliTypeIdentity.SzArray(Leaf), Leaf, CliTypeIdentity.Array(Leaf, 2), CliTypeIdentity.SzArray(CliTypeIdentity.FromStackKind(CliValueKind.I4)) };

        var placed = Place(Kept(100, 200, types));

        var data = Assert.Single(placed.AppendedTypes!.Data);
        Assert.Equal(104, data.Address);
        Assert.Equal([10, 0, 11, 0, 30, 10, 5, 90, 10, 6, 92, 11, 6], Words(data.Data));
        Assert.Equal(new SharedArrayTargetTable(104, 3), placed.AppendedTypes.SharedArrays);
        Assert.Equal(156, placed.Facts.PatchLedger!.NextAddress);
        var call = Assert.Single(placed.AppendedTypes.Registrations);
        Assert.Equal(WasmRuntimeImports.CreateCatalog().Resolve(RuntimeImportSymbol.RegisterSharedArrays, placed.Plans.Target.RuntimeImportSelection), call.Function);
        Assert.Equal([new PatchStartArgument(104, IsAddress: true), new PatchStartArgument(3)], call.Arguments);
    }

    [Fact]
    public void AnEditThatBringsNoneLeavesTheTable()
    {
        foreach (var types in new CliTypeIdentity[][]
        {
            [Leaf],
            // The program makes no such array, it has no table for the rank, or no object of the element.
            [CliTypeIdentity.Array(Leaf, 3), CliTypeIdentity.Array(Leaf, 4), CliTypeIdentity.SzArray(Unnumbered)],
        })
        {
            var kept = Kept(100, 200, types);
            Assert.Same(kept, Place(kept));
        }
        var added = Kept(100, 200, CliTypeIdentity.SzArray(Leaf));
        var without = added with { Plans = added.Plans with { Numbers = added.Plans.Numbers with { StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty } } };
        Assert.Same(without, Place(without));
        var typeless = added with { AppendedTypes = null };
        Assert.Same(typeless, Place(typeless));
    }

    [Fact]
    public void WhatHasNoRoomSaysSo()
    {
        // 28 bytes and the 12 of the entry, from 104.
        Assert.True(Placer(Kept(100, 144, CliTypeIdentity.SzArray(Leaf))).Place(RoundFixtures.Request(), RoundFixtures.Kept(), None, EditedMethodFixtures.Metadata()).Holds(out _, out _));
        Assert.False(Placer(Kept(100, 143, CliTypeIdentity.SzArray(Leaf))).Place(RoundFixtures.Request(), RoundFixtures.Kept(), None, EditedMethodFixtures.Metadata()).Holds(out _, out var obstacle));
        Assert.Equal("the room for the static data of edits is full", obstacle);
        Assert.False(new SharedArrayTypePlacer(StageFixtures.Recording<IAppendedTypePlacer>(_placed, CutoffFinding<KeptCompilation>.Blocked("blocked")), Tables, new Image(), WasmRuntimeImports.CreateCatalog())
            .Place(RoundFixtures.Request(), RoundFixtures.Kept(), None, EditedMethodFixtures.Metadata()).Holds(out _, out obstacle));
        Assert.Equal("blocked", obstacle);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (types, images, imports) = (StageFixtures.Recording<IAppendedTypePlacer>(_placed, CutoffFinding<KeptCompilation>.Blocked("")), new Image(), WasmRuntimeImports.CreateCatalog());

        Assert.Throws<ArgumentNullException>("targets", () => new SharedArrayTableExtender(null!));
        Assert.Throws<ArgumentNullException>("types", () => Tables.Extend([], null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => Tables.Extend([], [], null!));
        Assert.Throws<ArgumentNullException>("types", () => new SharedArrayTypePlacer(null!, Tables, images, imports));
        Assert.Throws<ArgumentNullException>("tables", () => new SharedArrayTypePlacer(types, null!, images, imports));
        Assert.Throws<ArgumentNullException>("images", () => new SharedArrayTypePlacer(types, Tables, null!, imports));
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new SharedArrayTypePlacer(types, Tables, images, null!));
    }

    private static SharedArrayTableExtender Tables => new(new SharedArrayTargetReader(new ArrayInterfaceClassifier()));

    private KeptCompilation Place(KeptCompilation kept)
    {
        Assert.True(Placer(kept).Place(RoundFixtures.Request(), RoundFixtures.Kept(), None, EditedMethodFixtures.Metadata()).Holds(out var placed, out var obstacle), obstacle);
        return placed;
    }

    private SharedArrayTypePlacer Placer(KeptCompilation placed) =>
        new(StageFixtures.Recording<IAppendedTypePlacer>(_placed, (CutoffFinding<KeptCompilation>)placed), Tables, new Image(), WasmRuntimeImports.CreateCatalog());

    // The edits' types have the numbers from 90.
    private static KeptCompilation Kept(int next, int end, params CliTypeIdentity[] types)
    {
        var plans = Plans(Program());
        return RoundFixtures.Kept(ledger: new(next + 1, end, 1, 10, 20) { Types = [.. types.Select(static (type, at) => new AppendedType(type, 90 + at, []))] }) with
        {
            AppendedTypes = new([], [], []),
            Plans = plans with
            {
                Target = plans.Target with { RuntimeImportSelection = plans.Target.RuntimeImportSelection with { IncludeSharedArrays = true } },
                Numbers = ProgramNumbers.None with
                {
                    Types = ProgramNumbers.None.Types.Add(Leaf.CanonicalName, new(6, 6)),
                    StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(new(StaticDataKind.SharedArrayTargets, ""), new(8, Table.Length * sizeof(int))),
                },
            },
        };
    }

    private static int[] Words(ImmutableArray<byte> data) => [.. Enumerable.Range(0, data.Length / sizeof(int)).Select(at => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan()[(at * sizeof(int))..]))];

    // The table is at 8.
    private sealed class Image : IStaticImageReader
    {
        public byte[] Read(byte[] application, int size)
        {
            var image = new byte[size];
            for (var at = 0; at < Table.Length; at++) BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(8 + at * sizeof(int)), Table[at]);
            return image;
        }
    }
}
