// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A program gains types, so what a unit's queries answer has other numbers: the segment holds the old ones, this compile
// gives the new ones, and the unit's code takes them.
public sealed class UnitRenumberingTests
{
    // A unit that asked two queries; its body is call 7; i32.const <the first's number>; call 9; end, its constant made as asked.
    private static CompiledUnit Unit(NumberConstant constant, ImmutableArray<ImmutableArray<ProgramNumber>> orders = default,
        params UnitDependency[] queries)
    {
        var encoded = new byte[UnitLeb128.MaximumLength];
        var length = UnitLeb128.WriteSigned(constant.Value, encoded);
        return new("Program::Run", new(1, 2), [.. queries],
            [0x00, 0x10, 0x07, 0x41, .. encoded[..length], 0x10, 0x09, 0x0B],
            [new(2, 1, WasmIndexSpace.Function, "method:A", false), new(5 + length, 1, WasmIndexSpace.Function, "method:B", false)], 3)
        {
            FunctionName = "f",
            Numbers = new([new(4, length, constant)], orders.IsDefault ? [] : orders),
        };
    }

    private static UnitDependency Asked(string key, params ProgramNumber[] numbers) => new(UnitQueryKind.ObjectLayout, key, GivenAnswer.Of(1, 1, numbers));

    private static UnitSegment Segment(CompiledUnit unit) => UnitActorFixture.Store(unit).Segments[0]!;

    private static UnitRecord Record(UnitSegment segment) => segment.Record(0);

    private static UnitRenumbering Renumber(UnitSegment segment) => UnitActorFixture.Renumberer.Renumber(segment, Record(segment));

    // Two methods that order the same numbers: the segment has the order once, and each reads it.
    [Fact]
    public void MethodsWithTheSameOrderShareIt()
    {
        ImmutableArray<ProgramNumber> Order() => [Numbers.Type(5), Numbers.Type(6), Numbers.Type(7)];
        var units = Enumerable.Range(0, 2).Select(index => Unit(new(Numbers.Type(5)), [Order()]) with { Identity = "M" + index }).ToArray();
        using var segment = UnitActorFixture.Store(units).Segments[0]!;
        var writer = new UnitSegmentWriter();
        foreach (var unit in units) Assert.True(writer.Add(unit, out _));

        var read = writer.Entries.Select(entry => segment.Record(entry.Offset).Numbers.Orders.Single()).ToArray();

        Assert.Equal(Order().AsEnumerable(), read[0]);
        Assert.True(read[0] == read[1]);
    }

    // An order can take more than the whole unit beside it, so a segment that has no room for it is full; one that holds it is not.
    [Fact]
    public void AnOrderNeedsRoomInTheSegmentOnce()
    {
        const int Limit = 40_000;
        ImmutableArray<ProgramNumber> order = [.. Enumerable.Range(1, 1_500).Select(Numbers.Type)];
        CompiledUnit Of(string identity) => Unit(new(Numbers.Type(5)), [order]) with { Identity = identity };
        var writer = new UnitSegmentWriter(Limit);

        Assert.True(writer.Add(Of("A"), out _));
        Assert.True(writer.Add(Of("B"), out _));
        Assert.False(new UnitSegmentWriter(Limit / 2).Add(Of("A"), out var full));
        Assert.True(full);
        Assert.True(new UnitSegmentWriter(Limit / 2).Add(Unit(new(Numbers.Type(5))), out _));
    }

    [Fact]
    public void AnAnswerWhoseNumbersMovedHoldsWithTheNewOnes()
    {
        using var segment = Segment(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.Type(5), Numbers.LastSubtype(6)), Asked("B", Numbers.Type(8))]));

        Assert.False(segment.Numbers.HasMoved);
        Assert.Equal(UnitQueryMarks.Valid, segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(5), Numbers.LastSubtype(6))));
        Assert.Equal(UnitQueryMarks.Changed, segment.Take(0, GivenAnswer.Of(1, 2, Numbers.Type(5), Numbers.LastSubtype(6))));
        Assert.Equal(UnitQueryMarks.Changed, segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(5))));
        Assert.False(segment.Numbers.HasGiven);
        Assert.Empty(segment.Numbers.Kept());

        Assert.Equal(UnitQueryMarks.Renumbered, segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(5), Numbers.LastSubtype(70))));

        Assert.True(segment.Numbers.HasGiven);
        Assert.Equal([5, 70, 8], Enumerable.Range(0, 3).Select(segment.Numbers.Now));
        Assert.Equal([Numbers.Type(5), Numbers.LastSubtype(70)], segment.Query(0).Answer.Numbers);
        // The segment itself never changes.
        Assert.Equal(Numbers.LastSubtype(6), segment.Number(1).Number);
        Assert.Equal([5, 0, 0, 0, 70, 0, 0, 0, 8, 0, 0, 0], segment.Numbers.Kept());
        Assert.Throws<InvalidDataException>(() => segment.Number(3));
        Assert.Throws<InvalidDataException>(() => segment.Number(-1));
    }

    // The next compile starts from the manifest's values, and numbers moved back need none.
    [Fact]
    public void TheNextCompileGoesOnFromTheValuesTheManifestHolds()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.Type(5)), Asked("B", Numbers.Type(8))])));
        var bytes = UnitActorFixture.Pinned(writer);
        var listed = UnitActorFixture.Listed(1, writer) with { Numbers = [70, 0, 0, 0, 8, 0, 0, 0] };
        using var store = UnitStoreReader.Read(UnitManifestFormat.Write([listed], [new(writer.Entries[0].Hash, 0, 0)], 2), _ => new PinnedUnitSegmentMemory(bytes));
        var segment = store.Segments[0]!;

        Assert.True(segment.Numbers.HasMoved);
        Assert.False(segment.Numbers.HasGiven);
        Assert.Equal([70, 8], Enumerable.Range(0, 2).Select(segment.Numbers.Now));
        Assert.Equal(UnitQueryMarks.Renumbered, segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70))));
        Assert.False(segment.Numbers.HasGiven);
        Assert.Equal(listed.Numbers, segment.Numbers.Kept());

        Assert.Equal(UnitQueryMarks.Valid, segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(5))));
        Assert.Empty(segment.Numbers.Kept());
    }

    // As many as the segment has, or the manifest is not this segment's.
    [Fact]
    public void ManifestValuesOfAnotherCountAreRefused()
    {
        var writer = new UnitSegmentWriter();
        Assert.True(writer.Add(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.Type(5))])));

        Assert.Null(UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(UnitActorFixture.Pinned(writer)), new byte[8]));
    }

    // An encoded answer is read with the numbers it has now.
    [Fact]
    public void AKeptAnswerIsReadWithItsNumbersNow()
    {
        var answer = new UnitDependency(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(1, 1, Numbers.Type(5))) { Value = Numbers.Type(5) };
        using var segment = Segment(Unit(new(Numbers.Type(5)), queries: [answer]));
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70)));

        var query = segment.Query(0);
        var value = UnitAnswerCodec.Decode(query.Kind, "", query.Value, new UnitModelEdgeTests.NoMethods(), new UnitModelEdgeTests.NoFields());

        Assert.Equal(Numbers.Type(70), value);
        Assert.Equal([new(1, Numbers.Type(70))], Assert.IsType<UnitEncodedValue>(query.ToDependency().Value).Numbers);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void ANumberOutsideItsAnswerIsCorrupt(int position)
    {
        var writer = new UnitSegmentWriter();
        var answer = new UnitDependency(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(1, 1, Numbers.Type(5))) { Value = Numbers.Type(5) };
        Assert.True(writer.Add(Unit(new(Numbers.Type(5)), queries: [answer])));
        var bytes = UnitActorFixture.Pinned(writer);
        // The number's row: its place in the answer, its value and its kind.
        var row = bytes.AsSpan().LastIndexOf((ReadOnlySpan<byte>)[1, 0, 0, 0, 5, 0, 0, 0, (byte)ProgramNumberKind.Type]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(row), position);
        using var segment = UnitSegmentReader.Read(1, new PinnedUnitSegmentMemory(bytes))!;
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70)));

        Assert.Throws<InvalidDataException>(() => segment.Query(0));
    }

    // Emission and the encoding must name the same numbers, or a moved one would go unseen.
    [Fact]
    public void AnAnswerEncodedWithOtherNumbersThanRecordedIsRefused()
    {
        var answer = new UnitDependency(UnitQueryKind.StringTypeId, "", GivenAnswer.Of(1, 1)) { Value = Numbers.Type(5) };

        Assert.Contains("StringTypeId ''", Assert.Throws<InvalidOperationException>(() =>
            new UnitSegmentWriter().Add(Unit(new(Numbers.Type(5)), queries: [answer]))).Message, StringComparison.Ordinal);
    }

    // Written again, into the next segment, a unit has the numbers of now, and its calls moved with them.
    [Fact]
    public void AUnitIsReadWithTheNumbersOfNow()
    {
        var unit = Unit(new(Numbers.Type(5)), [[Numbers.Type(5), Numbers.Type(8)]], Asked("A", Numbers.Type(5)), Asked("B", Numbers.Type(8)));
        using var segment = Segment(unit);
        Assert.Equal(unit.Body, UnitActorFixture.Read(segment, Record(segment)).Body);
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70)));
        segment.Take(1, GivenAnswer.Of(1, 1, Numbers.Type(80)));

        var read = UnitActorFixture.Read(segment, Record(segment));

        Assert.Equal([0x00, 0x10, 0x07, 0x41, 0xC6, 0x00, 0x10, 0x09, 0x0B], read.Body);
        Assert.Equal([new(2, 1, WasmIndexSpace.Function, "method:A", false), new(7, 1, WasmIndexSpace.Function, "method:B", false)], read.Relocations);
        Assert.Equal([new(4, 2, new(Numbers.Type(70)))], read.Numbers.Places);
        Assert.Equal([Numbers.Type(70), Numbers.Type(80)], Assert.Single(read.Numbers.Orders));
        Assert.Equal([Numbers.Type(70)], read.Dependencies[0].Answer.Numbers);
    }

    // A unit kept without renumbering would be written with code of another program.
    [Fact]
    public void AUnitThatCannotBeRenumberedIsNotRead()
    {
        using var segment = Segment(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.Type(5)), Asked("B", Numbers.Type(5))]));
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70)));

        Assert.Contains("Program::Run was kept but cannot be renumbered: Split",
            Assert.Throws<InvalidOperationException>(() => UnitActorFixture.Read(segment, Record(segment))).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("offset", 78)]
    [InlineData("length", 7)]
    [InlineData("upper half", 70L << 32 | 9)]
    public void AConstantIsMadeAgainFromTheNumbersNow(string form, long expected)
    {
        NumberConstant constant = form switch
        {
            "offset" => new(Numbers.Type(5).Plus(8)),
            "length" => new(Numbers.LastSubtype(6)) { From = Numbers.Type(5) },
            _ => new(Numbers.Type(5)) { Lower = 9 },
        };
        using var segment = Segment(Unit(constant, queries: [Asked("A", Numbers.Type(5), Numbers.LastSubtype(6))]));
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70), Numbers.LastSubtype(76)));

        Assert.Equal(expected, Assert.Single(Renumber(segment).Numbers!.Places).Constant.Value);
    }

    // One number was two things' and now they have two: the code does not say whose it took.
    [Fact]
    public void ANumberThatWasTwoThingsIsNotRenumberedOnceTheyPart()
    {
        using var segment = Segment(Unit(new(Numbers.LastSubtype(5)), queries: [Asked("A", Numbers.LastSubtype(5)), Asked("B", Numbers.LastSubtype(5))]));
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.LastSubtype(70)));

        Assert.Equal(UnitRenumberingFailure.Split, Renumber(segment).Failure);

        segment.Take(1, GivenAnswer.Of(1, 1, Numbers.LastSubtype(70)));

        Assert.Equal(Numbers.LastSubtype(70), Assert.Single(Renumber(segment).Numbers!.Places).Constant.Number);
    }

    // A number of the same value but another kind is another thing's.
    [Fact]
    public void ANumberNoAnswerGaveIsNotRenumbered()
    {
        using var segment = Segment(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.LastSubtype(5))]));

        var renumbering = Renumber(segment);

        Assert.Null(renumbering.Numbers);
        Assert.Equal(UnitRenumberingFailure.Unanswered, renumbering.Failure);
    }

    // The code was laid out by how the numbers compared: the same order, the same neighbors, the same equal ones.
    [Theory]
    [InlineData(5, 6, 7, 8, true)]
    [InlineData(5, 6, 8, 7, false)]
    [InlineData(5, 6, 7, 9, false)]
    [InlineData(5, 8, 7, 20, true)]
    [InlineData(5, 8, 7, 8, false)]
    [InlineData(5, 8, 7, 7, false)]
    [InlineData(5, 5, 7, 7, true)]
    public void CodeLaidOutByAnOrderNeedsTheSameOne(int first, int second, int firstNow, int secondNow, bool renumbered)
    {
        // Kinds that share values, as only a class's last subtype may be another type's number.
        using var segment = Segment(Unit(new(Numbers.Type(first)), [[Numbers.Type(first), Numbers.LastSubtype(second)]],
            Asked("A", Numbers.Type(first)), Asked("B", Numbers.LastSubtype(second))));
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(firstNow)));
        segment.Take(1, GivenAnswer.Of(1, 1, Numbers.LastSubtype(secondNow)));

        var renumbering = Renumber(segment);

        Assert.Equal(renumbered, renumbering.Numbers is not null);
        if (renumbered) Assert.Equal([Numbers.Type(firstNow), Numbers.LastSubtype(secondNow)], Assert.Single(renumbering.Numbers!.Orders));
        else Assert.Equal(UnitRenumberingFailure.Reordered, renumbering.Failure);
    }

    [Fact]
    public void CodeWithoutNumbersIsAsItWas()
    {
        using var segment = Segment(Unit(new(Numbers.Type(5)), queries: [Asked("A", Numbers.Type(5))]) with { Numbers = UnitCodeNumbers.None });
        segment.Take(0, GivenAnswer.Of(1, 1, Numbers.Type(70)));

        Assert.True(Renumber(segment).Numbers!.IsEmpty);
    }

    [Fact]
    public void NeedsItsParts()
    {
        Assert.Throws<ArgumentNullException>("orderer", () => new UnitCodeRenumberer(null!));
        Assert.Throws<ArgumentNullException>("segment", () => UnitActorFixture.Renumberer.Renumber(null!, default));
        Assert.Throws<ArgumentNullException>("renumberer", () => new UnitRecordReader(null!, new UnitBodyRewriter()));
        Assert.Throws<ArgumentNullException>("rewriter", () => new UnitRecordReader(UnitActorFixture.Renumberer, null!));
        Assert.Throws<ArgumentNullException>("segment", () => UnitActorFixture.Read(null!, default));
        Assert.Throws<ArgumentNullException>("inner", () => new RecordingProgramNumberOrderer(null!, new NumberOrderLog()));
        Assert.Throws<ArgumentNullException>("log", () => new RecordingProgramNumberOrderer(new ProgramNumberOrderer(), null!));
    }
}
