// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeTableWriterTests
{
    private const int Table = 64;
    private static readonly HashSet<InputFingerprint> Items = [new(1, 2)];
    private static readonly RuntimeTypeTableFacts Facts = new(true, false, true, false);
    private static readonly AddedType Added = new(new(new(App, 0x02000005), "", "Added", false, [], []), CliTypeIdentity.Named(App, "", "Added", false), 1, new(2, 24, [8]));
    private readonly List<object?[]> _asked = [];

    // Read from the module and written where it is: the patch holds only the bytes that differ.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 8)]
    public void TheTableStaysInItsPlace(WasmTarget target, int reference)
    {
        var table = Encode(reference, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []));
        var image = new byte[Table + 32768];
        table.CopyTo(image, Table);

        Assert.True(Writer(image).Write([Added], Kept(image.Length - Table), Items, target).Holds(out var data, out var obstacle), obstacle);

        foreach (var piece in data) piece.Data.CopyTo(image, piece.Address);
        Assert.NotEmpty(data);
        var expected = Encode(reference, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []), Entry);
        Assert.Equal(expected, image[Table..(Table + expected.Length)]);
        Assert.Equal([Items], _asked[0]);
        Assert.Equal((Added, Facts), (_asked[1][0], _asked[1][1]));
    }

    [Fact]
    public void ATableWithoutRoomIsAnObstacle()
    {
        var table = Encode(4, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []));
        var image = new byte[Table + table.Length];
        table.CopyTo(image, Table);

        Assert.False(Writer(image, Entry with { TypeId = 90 }).Write([Added], Kept(table.Length), Items, WasmTarget.Wasm32).Holds(out _, out var full));
        Assert.Equal("the type table has no room for the types the edit adds", full);
        Assert.False(Writer(image, null).Write([Added], Kept(table.Length), Items, WasmTarget.Wasm32).Holds(out _, out var untold));
        Assert.Equal("untold", untold);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (facts, entries, images) = (StageFixtures.Silent<IRuntimeTypeTableFactReader>(), StageFixtures.Silent<IAddedTypeEntryReader>(), StageFixtures.Silent<IStaticImageReader>());
        var (tables, differences) = (new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()), new DataDifferenceFinder());

        Assert.Throws<ArgumentNullException>("facts", () => new AppendedTypeTableWriter(null!, entries, images, tables, differences));
        Assert.Throws<ArgumentNullException>("entries", () => new AppendedTypeTableWriter(facts, null!, images, tables, differences));
        Assert.Throws<ArgumentNullException>("images", () => new AppendedTypeTableWriter(facts, entries, null!, tables, differences));
        Assert.Throws<ArgumentNullException>("tables", () => new AppendedTypeTableWriter(facts, entries, images, null!, differences));
        Assert.Throws<ArgumentNullException>("differences", () => new AppendedTypeTableWriter(facts, entries, images, tables, null!));
        Assert.Throws<ArgumentNullException>("kept", () => Writer([]).Write([], null!, Items, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("items", () => Writer([]).Write([], Kept(1), null!, WasmTarget.Wasm32));
    }

    private static readonly RuntimeTypeTableEntry Entry = new(2, 1, 24, [8], 1, []);

    private AppendedTypeTableWriter Writer(byte[] image) => Writer(image, Entry);

    private AppendedTypeTableWriter Writer(byte[] image, RuntimeTypeTableEntry? entry) => new(
        StageFixtures.Recording<IRuntimeTypeTableFactReader>(_asked, Facts),
        StageFixtures.Recording<IAddedTypeEntryReader>(_asked, entry is null ? CutoffFinding<RuntimeTypeTableEntry>.Blocked("untold") : (CutoffFinding<RuntimeTypeTableEntry>)entry),
        EmissionFixtures.Fake<IStaticImageReader>((_, _) => image), new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()), new DataDifferenceFinder());

    private static KeptCompilation Kept(int room) => new(new([1], [], [], []),
        new("", 96, StageFixtures.Manifest, [], [], null, false, null, null) { PatchLedger = new(100, 200, 1, 10, 20) },
        Plans(Program()) with
        {
            Numbers = ProgramNumbers.None with
            {
                StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(new(StaticDataKind.TypeTable, ""), new(Table, room)),
            },
        }, null!, null!);

    private static ImmutableArray<byte> Encode(int reference, params RuntimeTypeTableEntry[] entries) => new RuntimeTypeTableEncoder().Encode(new([.. entries], reference, false, false, false)
    {
        Capacity = 64,
        SectionMultiple = RuntimeTypeTableForm.EditedSectionMultiple,
        IncludeTypeAttributes = true,
    });
}
