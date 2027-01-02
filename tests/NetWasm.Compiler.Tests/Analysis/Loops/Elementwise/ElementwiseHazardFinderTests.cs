// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseHazardFinderTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly SpanIndexer Indexer = new(new(0, 1, CilOperation.Call, new CilOperand.None()), null);
    private readonly ElementwiseHazardFinder _finder = new();

    // a[i] = b[i]: whatever a and b are, each iteration reads what it writes.
    [Fact]
    public void ArraysAccessedAtOneOffsetMayBeTheSame() => Assert.Empty(Find([Write(0, 0, Read(1, 0))])!);

    [Fact]
    public void AnArrayWrittenAtOneOffsetAndReadAtAnotherIsRefused() => Assert.Null(Find([Write(0, 0, Read(0, 1))]));

    [Fact]
    public void ArraysAccessedAtDifferentOffsetsMustDiffer() =>
        Assert.Equal([new SameArrayHazard(Pushed(0), Pushed(1))],
            Find([Write(0, 0, new Binary(CilOperation.Add, Read(1, 1), Read(1, 2)))])!);

    // a[i] = 0; b[i + 1] = 0: each store finds the other, and the pair is tested once.
    [Fact]
    public void TwoStoresAreOnePair() => Assert.Single(Find([Write(0, 0, Zero), Write(1, 1, Zero)])!);

    // a[i] = b[i + 1]; b[i + 1] = a[i]: either way round, one test.
    [Fact]
    public void APairFoundEitherWayRoundIsTestedOnce() =>
        Assert.Equal([new SameArrayHazard(Pushed(0), Pushed(1))], Find([Write(0, 0, Read(1, 1)), Write(1, 1, Read(0, 0, storesBefore: 1))])!);

    // sum += b[i], then a[i] = 0: the vector loop stores first, so a and b must differ. After the store, the fold reads
    // what it wrote either way.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AFoldsElementReadBeforeAStoreMustBeAnothers(int storesBefore, bool tested)
    {
        var hazards = Find([Write(0, 0, Zero)], [new(5, CilOperation.Add, Read(1, 0, storesBefore))])!;

        Assert.Equal(tested ? [new SameArrayHazard(Pushed(0), Pushed(1))] : [], hazards);
    }

    // x = a[i]; a[i] = 0: x is read again after the loop.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void ACopyOfAnElementAStoreThenWritesIsRefused(int storesBefore, bool refused) =>
        Assert.Equal(refused, Find([Write(0, 0, Zero)], copies: new() { [3] = Read(0, 0, storesBefore) }) is null);

    // x = b[i]; a[i] = 0; c[i] = x: the second store's vector reads b after the first store.
    [Fact]
    public void AnElementUsedPastALaterStoreMustBeAnothers() =>
        Assert.Equal([new SameArrayHazard(Pushed(0), Pushed(1))], Find([Write(0, 0, Zero), Write(2, 0, Read(1, 0))])!);

    // A span may start anywhere in the array or the other span: at the very same element each iteration reads what it
    // writes, and nearer than a vector it does not.
    [Theory]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 0)]
    public void ASpanAndAnotherAccessAreTestedByAddress(bool storeSpan, bool readSpan, int offset) =>
        Assert.Equal([new OverlapHazard(new(Pushed(0), Int32, storeSpan), new(Pushed(1), Int32, readSpan), -offset, MayCoincide: true)],
            Find([Write(0, 0, Read(1, offset, span: readSpan), storeSpan)])!);

    [Fact]
    public void ASpansElementReadBeforeAStoreMayNotEvenCoincide() =>
        Assert.Equal([new OverlapHazard(new(Pushed(0), Int32, true), new(Pushed(1), Int32, true), 0, MayCoincide: false)],
            Find([Write(0, 0, Zero, span: true)], [new(5, CilOperation.Add, Read(1, 0, span: true))])!);

    // r[i] = r[i] + 1 against r[i] = r[i - 1] + 1.
    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, true)]
    public void OneSpanIsWrittenAndReadAtOneOffset(int offset, bool refused) =>
        Assert.Equal(refused, Find([Write(0, 0, Read(0, offset, span: true), span: true)]) is not []);

    [Fact]
    public void OneOverlapIsTestedOnce() =>
        Assert.Single(Find([Write(0, 0, new Binary(CilOperation.Add, Read(1, 0, span: true), new Unary(CilOperation.Negate, Read(1, 0, span: true))), true)])!);

    // Tests ahead of the loop cost a call that runs few iterations: at most eight.
    [Theory]
    [InlineData(ElementwiseHazardFinder.MaximumOverlapTests, false)]
    [InlineData(ElementwiseHazardFinder.MaximumOverlapTests + 1, true)]
    public void MoreOverlapsThanTheTestsAllowedAreRefused(int spans, bool refused) =>
        Assert.Equal(refused, Find([Write(0, 0, Sum(spans), span: true)]) is null);

    [Fact]
    public void TwoSpanStoresPastTheTestsAllowedAreRefused() =>
        Assert.Null(Find([.. Enumerable.Range(0, 10).Select(static index => Write(index, 0, Zero, span: true))]));

    [Fact]
    public void ABodyOfTooManyPairsIsRefused()
    {
        Store[] stores = [.. Enumerable.Range(0, 64).Select(static index => Write(index, 0, Zero))];

        Assert.Empty(Find(stores)!);
        Assert.Null(Find([.. stores, Write(64, 0, Zero)]));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find([], null!, []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find([], [], null!));
    }

    private static readonly Linear Zero = new(0, 0);

    private List<ElementwiseHazard>? Find(Store[] stores, Fold[]? folds = null, Dictionary<int, Element>? copies = null) =>
        _finder.Find([.. stores], [.. folds ?? []], copies ?? []);

    // The sum of the first elements of `count` spans.
    private static ElementwiseNode Sum(int count) => Enumerable.Range(1, count).Select(static index => (ElementwiseNode)Read(index, 0, span: true))
        .Aggregate(static (left, right) => new Binary(CilOperation.Add, left, right));

    private static CilInstruction Pushed(int argument) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(argument));

    // The body's instructions stand at their own offsets.
    private static CilInstruction Array(int argument) => Pushed(argument) with { Offset = argument + 7, NextOffset = argument + 8 };

    private static Element Read(int argument, int offset, int storesBefore = 0, bool span = false) =>
        new(Array(argument), offset, Int32, Span: span ? Indexer : null, StoresBefore: storesBefore);

    private static Store Write(int argument, int offset, ElementwiseNode value, bool span = false) =>
        new(Array(argument), offset, Int32, value, span ? Indexer : null);
}
