// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Globalization;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A store finds a query by kind and key without reading the others, and only one that a unit of the last compile asked.
public sealed class UnitQueryIndexTests
{
    private const UnitQueryKind Kind = UnitQueryKind.StringLayout;

    private static UnitDependency Query(string key, ulong answer = 1, UnitQueryKind kind = Kind) => new(kind, key, GivenAnswer.Of(answer, answer));

    private static CompiledUnit Unit(string identity, params UnitDependency[] queries) =>
        new(identity, new(1, 1), [.. queries], [0x00, 0x0B], [], 1) { FunctionName = identity };

    private static ulong? Answer(UnitStore store, string key, UnitQueryKind kind = Kind) =>
        store.TryFindQuery(kind, key, out var query) ? query.Answer.Fingerprint.First : null;

    private static string Key(int index) => index.ToString(CultureInfo.InvariantCulture);

    // Publishes the units after those the store holds, of which the named ones are restored.
    private static UnitStore Next(UnitStore store, Dictionary<int, byte[]> bytes, string[] restored, params CompiledUnit[] emitted)
    {
        var state = new CompiledUnitState("units") { Store = store };
        foreach (var identity in restored) state.Carried.Add(store.Find(identity)!.Value);
        foreach (var unit in emitted) state.EmittedSegments.Add(unit);
        UnitActorFixture.Publisher(state).Publish();
        foreach (var segment in state.Change!.Value.Segments) bytes[segment.Sequence] = UnitActorFixture.Pinned(segment.Writer!);
        return UnitStoreReader.Read(state.Change.Value.Manifest!, sequence => new PinnedUnitSegmentMemory(bytes[sequence]));
    }

    [Fact]
    public void EveryQueryIsFoundByItsKindAndKey()
    {
        using var store = UnitActorFixture.Store(Unit("A",
            [.. Enumerable.Range(0, 1000).Select(index => Query(Key(index), (ulong)index + 1)), Query("0", 5000, UnitQueryKind.StringTypeId)]));

        Assert.All(Enumerable.Range(0, 1000), index => Assert.Equal((ulong)index + 1, Answer(store, Key(index))));
        Assert.Equal(5000UL, Answer(store, "0", UnitQueryKind.StringTypeId));
        Assert.Null(Answer(store, "1", UnitQueryKind.StringTypeId));
        Assert.All(Enumerable.Range(1000, 1000), index => Assert.Null(Answer(store, Key(index))));
    }

    [Fact]
    public void AStoreWithNoQueriesFindsNone()
    {
        using var store = UnitActorFixture.Store(Unit("A"));

        Assert.Null(Answer(store, "a"));
        Assert.Null(Answer(UnitStore.Empty, "a"));
        Assert.Equal(0, UnitQueryIndexFormat.Length(0));
    }

    // The unit that asked is gone, so nobody checked its answer since; the segment still holds it.
    [Fact]
    public void AQueryOnlyADroppedUnitAskedIsNotFound()
    {
        var (store, bytes) = UnitActorFixture.Segments([Unit("Kept", Query("both"), Query("kept", 2)),
            Unit("Dropped", Query("both"), Query("stale", 3))]);

        using var next = Next(store, bytes, ["Kept"], Unit("New", Query("new", 4)));

        Assert.Equal([1, 2], next.Segments.Select(segment => segment!.Sequence));
        Assert.Equal(1UL, Answer(next, "both"));
        Assert.Equal(2UL, Answer(next, "kept"));
        Assert.Equal(4UL, Answer(next, "new"));
        Assert.Null(Answer(next, "stale"));
    }

    [Fact]
    public void TheAnswerOfTheLastCompileIsFoundWhereADroppedUnitHadAnother()
    {
        var (store, bytes) = UnitActorFixture.Segments([Unit("Kept", Query("kept")), Unit("Changed", Query("moved", 7))]);

        using var next = Next(store, bytes, ["Kept"], Unit("Changed", Query("moved", 8)));

        Assert.Equal(8UL, Answer(next, "moved"));
    }

    // The units a dropped one is no longer among.
    [Fact]
    public void ListsTheUnitsOfTheLastCompile()
    {
        var (store, bytes) = UnitActorFixture.Segments([Unit("Kept"), Unit("Dropped")]);

        using var next = Next(store, bytes, ["Kept"], Unit("New"));

        Assert.Equal(["Kept", "New"], next.LiveUnits()
            .Select(unit => next.Segments[unit.Segment]!.Record(unit.Offset).Identity.ToString()).Order(StringComparer.Ordinal));
    }

    // What no method asked, a hot-reload build keeps beside the units.
    [Fact]
    public void AnAnswerKeptBesideTheUnitsIsFound()
    {
        var layouts = new UnitKeptLayouts(new Dictionary<(UnitQueryKind Kind, string Key), ReadOnlyMemory<byte>>
        {
            [(UnitQueryKind.StringTypeId, "")] = WholeUnitAnswers.Encode(UnitQueryKind.StringTypeId, "", Numbers.Type(7)),
        });
        var answers = UnitAnswers.Over(UnitStore.Empty, new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields(), layouts);

        Assert.True(answers.Holds(UnitQueryKind.StringTypeId, ""));
        Assert.Equal(Numbers.Type(7), answers.Get<ProgramNumber>(UnitQueryKind.StringTypeId, ""));
    }

    // A root map's facts are asked as the body's are.
    [Fact]
    public void AQueryOfARootMapIsAsked()
    {
        var rooted = Unit("Rooted", Query("body")) with { RootMap = [1], RootMapDependencies = [Query("map", 9)] };
        var (store, bytes) = UnitActorFixture.Segments([rooted, Unit("Dropped", Query("stale"))]);

        using var next = Next(store, bytes, ["Rooted"], Unit("New"));

        Assert.Equal(9UL, Answer(next, "map"));
        Assert.Null(Answer(next, "stale"));
    }

    // A slot that names another query, as a hash two queries share would, and an index with no empty slot.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASlotOfAnotherQueryIsPassed(bool full)
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("A", Query("first", 1), Query("second", 2))));
        var bytes = UnitActorFixture.Pinned(writer);
        var index = bytes.AsSpan((int)BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(48)) + 2 * UnitStoreFormat.QuerySize,
            (int)UnitQueryIndexFormat.Length(2));
        var missing = UnitStoreFormat.HashOf(Kind, "missing");
        for (var slot = 0; slot < index.Length / UnitStoreFormat.QuerySlotSize; slot++)
        {
            var entry = index[(slot * UnitStoreFormat.QuerySlotSize)..];
            if (BinaryPrimitives.ReadInt32LittleEndian(entry) != 0 || !full && slot != (int)(missing & 15)) continue;
            BinaryPrimitives.WriteInt32LittleEndian(entry, 1);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[4..], (uint)(missing >> 32));
        }
        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(bytes))!;

        Assert.Null(segment.FindQuery(Kind, "missing"));
        Assert.Equal(0, segment.FindQuery(Kind, "first"));
        Assert.Equal(1, segment.FindQuery(Kind, "second"));
    }

    // Another kind's key text, where only the kind tells them apart.
    [Fact]
    public void ASlotOfAnotherKindIsPassed()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("A", Query("key"))));
        var bytes = UnitActorFixture.Pinned(writer);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan((int)BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(48))), (ushort)UnitQueryKind.StringTypeId);
        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(bytes))!;

        Assert.Null(segment.FindQuery(Kind, "key"));
    }

    // An index that names a query the segment does not hold: the store answers nothing, and says so.
    [Fact]
    public void ADamagedIndexIsAMiss()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("A", Query("key"))));
        var bytes = UnitActorFixture.Pinned(writer);
        var index = (int)BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(48)) + UnitStoreFormat.QuerySize;
        for (var at = index; at < index + UnitQueryIndexFormat.Length(1); at += UnitStoreFormat.QuerySlotSize)
        {
            if (BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at)) != 0) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), 100);
        }
        using var store = UnitStoreReader.Read(UnitManifestFormat.Write([UnitActorFixture.Listed(1, writer)], [], 2),
            _ => new PinnedUnitSegmentMemory(bytes));
        var answers = UnitAnswers.Over(store, new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields());

        var miss = Assert.Throws<UnitReplayMissException>(() => answers.Holds(Kind, "key"));

        Assert.Contains("is damaged", miss.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidDataException>(miss.InnerException);
    }

    // The asked queries follow the manifest's index, as many bytes as its segments' query counts say.
    [Theory]
    [InlineData("negative")]
    [InlineData("more")]
    [InlineData("trailing")]
    [InlineData("other count")]
    public void AManifestWhoseAskedQueriesDoNotFitReadsAsNoUnits(string damage)
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit("A", Query("key"))));
        var entries = writer.Entries.Select(entry => new UnitManifestEntry(entry.Hash, 0, entry.Offset)).ToArray();
        var manifest = UnitManifestFormat.Write([UnitActorFixture.Listed(1, writer)], entries, 2);
        var count = manifest.AsSpan(UnitStoreFormat.ManifestHeaderSize + 16);
        if (damage == "trailing") manifest = [.. manifest, 0];
        else BinaryPrimitives.WriteInt32LittleEndian(count, damage switch { "negative" => -1, "more" => 1000, _ => 2 });

        using var store = UnitStoreReader.Read(manifest, _ => new PinnedUnitSegmentMemory(UnitActorFixture.Pinned(writer)));

        Assert.Null(store.Find("A"));
        Assert.Empty(store.LiveUnits());
    }

    [Fact]
    public void NeedsItsArguments()
    {
        using var store = UnitActorFixture.Store(Unit("A"));
        Assert.Throws<ArgumentNullException>(() => UnitQueryIndexFormat.Write(null!));
        Assert.Throws<ArgumentNullException>(() => new UnitAskedQueryReader().Read(null!, []));
        Assert.Throws<ArgumentNullException>(() => new UnitAskedQueryReader().Read(store.Segments[0]!, null!));
        Assert.Throws<ArgumentNullException>("askedQueries", () => new CompiledUnitPublisher(new(null), null!, null!));
        Assert.Throws<ArgumentNullException>("records", () => new CompiledUnitPublisher(new(null), new UnitAskedQueryReader(), null!));
    }
}
