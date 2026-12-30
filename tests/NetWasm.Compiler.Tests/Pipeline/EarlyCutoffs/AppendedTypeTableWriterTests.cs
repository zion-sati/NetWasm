// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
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
    private static readonly RuntimeTypeTableFacts Facts = new(true, true, default);
    private static readonly AddedType Added = new(new(new(App, 0x02000005), "", "Added", false, [], []), CliTypeIdentity.Named(App, "", "Added", false), 1, new(2, 24, [8]));
    private readonly List<object?[]> _asked = [];
    private readonly List<object?[]> _askedGone = [];
    private readonly HashSet<int> _gone = [];

    // Read from the module and written where it is: the patch holds only the bytes that differ.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 8)]
    public void TheTableStaysInItsPlace(WasmTarget target, int reference)
    {
        var table = Encode(reference, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []));
        var image = new byte[Table + 32768];
        table.CopyTo(image, Table);

        Assert.True(Writer(image).Write(Edit(Added), Kept(image.Length - Table), Request(target)).Holds(out var data, out var obstacle), obstacle);

        foreach (var piece in data) piece.Data.CopyTo(image, piece.Address);
        Assert.NotEmpty(data);
        var expected = Encode(reference, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []), Entry);
        Assert.Equal(expected, image[Table..(Table + expected.Length)]);
        Assert.Equal([Items], _asked[0]);
        Assert.Equal((Added, Facts), (_asked[1][0], _asked[1][1]));
    }

    // The types that are gone are marked, whether the edit adds one or not.
    [Fact]
    public void ATypeThatIsGoneIsMarked()
    {
        var before = new RuntimeTypeTableEntry(1, 1, 8, [], 0, []);
        var image = new byte[Table + 32768];
        Encode(4, before).CopyTo(image, Table);
        _gone.Add(1);
        var (kept, request) = (Kept(image.Length - Table), Request(WasmTarget.Wasm32));

        Assert.True(Writer(image).Write(Edit(), kept, request).Holds(out var data, out var obstacle), obstacle);

        foreach (var piece in data) piece.Data.CopyTo(image, piece.Address);
        var expected = Encode(4, before with { Flags = before.Flags | (uint)RuntimeTypeFactsFlags.Removed });
        Assert.Equal(expected, image[Table..(Table + expected.Length)]);
        Assert.Equal([request.Metadata, kept.Plans.Program, kept.Plans.Numbers], _askedGone[0]);
    }

    [Fact]
    public void ATypeOfTheProgramThatConvertsToAnAddedOneSaysSo()
    {
        var before = new RuntimeTypeTableEntry(1, 1, 8, [], 0, []);
        var image = new byte[Table + 32768];
        Encode(4, before).CopyTo(image, Table);
        var edit = Edit(Added) with { Converted = new Dictionary<int, ImmutableArray<int>> { [1] = [2] } };

        Assert.True(Writer(image).Write(edit, Kept(image.Length - Table), Request(WasmTarget.Wasm32)).Holds(out var data, out var obstacle), obstacle);

        foreach (var piece in data) piece.Data.CopyTo(image, piece.Address);
        var expected = Encode(4, before with { AssignableTypeIds = [2] }, Entry);
        Assert.Equal(expected, image[Table..(Table + expected.Length)]);
    }

    [Fact]
    public void ATableWithoutRoomIsAnObstacle()
    {
        var table = Encode(4, new RuntimeTypeTableEntry(1, 1, 8, [], 0, []));
        var image = new byte[Table + table.Length];
        table.CopyTo(image, Table);

        Assert.False(Writer(image, Entry with { TypeId = 90 }).Write(Edit(Added), Kept(table.Length), Request(WasmTarget.Wasm32)).Holds(out _, out var full));
        Assert.Equal("the type table has no room for the types the edit adds", full);
        Assert.False(Writer(image, null).Write(Edit(Added), Kept(table.Length), Request(WasmTarget.Wasm32)).Holds(out _, out var untold));
        Assert.Equal("untold", untold);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (facts, entries, images) = (StageFixtures.Silent<IRuntimeTypeTableFactReader>(), StageFixtures.Silent<IAddedTypeEntryReader>(), StageFixtures.Silent<IStaticImageReader>());
        var removed = StageFixtures.Silent<IRemovedTypeNumberReader>();
        var (tables, differences) = (new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()), new DataDifferenceFinder());

        Assert.Throws<ArgumentNullException>("facts", () => new AppendedTypeTableWriter(null!, entries, images, removed, tables, differences));
        Assert.Throws<ArgumentNullException>("entries", () => new AppendedTypeTableWriter(facts, null!, images, removed, tables, differences));
        Assert.Throws<ArgumentNullException>("images", () => new AppendedTypeTableWriter(facts, entries, null!, removed, tables, differences));
        Assert.Throws<ArgumentNullException>("tables", () => new AppendedTypeTableWriter(facts, entries, images, removed, null!, differences));
        Assert.Throws<ArgumentNullException>("removed", () => new AppendedTypeTableWriter(facts, entries, images, null!, tables, differences));
        Assert.Throws<ArgumentNullException>("differences", () => new AppendedTypeTableWriter(facts, entries, images, removed, tables, null!));
        Assert.Throws<ArgumentNullException>("types", () => Writer([]).Write(null!, Kept(1), Request(WasmTarget.Wasm32)));
        Assert.Throws<ArgumentNullException>("kept", () => Writer([]).Write(Edit(), null!, Request(WasmTarget.Wasm32)));
        Assert.Throws<ArgumentNullException>("request", () => Writer([]).Write(Edit(), Kept(1), null!));
    }

    private static AddedTypeRelations Edit(params AddedType[] types) => new([.. types], ImmutableDictionary<int, ImmutableArray<int>>.Empty);

    private static readonly RuntimeTypeTableEntry Entry = new(2, 1, 24, [8], 1, []);

    private static EarlyCutoffRequest Request(WasmTarget target) => RoundFixtures.Request() with
    {
        Options = EmissionFixtures.Options with { Target = target },
        Inputs = Units.EarlyCutoffFixtures.Observation(CompilationInputs.Empty with { Items = Items.ToFrozenSet() }, CompilationInputs.Empty),
    };

    private AppendedTypeTableWriter Writer(byte[] image) => Writer(image, Entry);

    private AppendedTypeTableWriter Writer(byte[] image, RuntimeTypeTableEntry? entry) => new(
        StageFixtures.Recording<IRuntimeTypeTableFactReader>(_asked, Facts),
        StageFixtures.Recording<IAddedTypeEntryReader>(_asked, entry is null ? CutoffFinding<RuntimeTypeTableEntry>.Blocked("untold") : (CutoffFinding<RuntimeTypeTableEntry>)entry),
        EmissionFixtures.Fake<IStaticImageReader>((_, _) => image),
        StageFixtures.Recording<IRemovedTypeNumberReader>(_askedGone, _gone), new RuntimeTypeTableExtender(new RuntimeTypeTableDecoder(), new RuntimeTypeTableEncoder()), new DataDifferenceFinder());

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
