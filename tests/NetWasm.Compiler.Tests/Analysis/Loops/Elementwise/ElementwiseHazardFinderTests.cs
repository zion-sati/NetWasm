// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Elementwise;

public sealed class ElementwiseHazardFinderTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private readonly ElementwiseHazardFinder _finder = new();

    // a[i] = b[i]: whatever a and b are, each iteration reads what it writes.
    [Fact]
    public void ArraysAccessedAtOneOffsetMayBeTheSame() => Assert.Empty(Find([Write(0, 0, Read(1, 0))])!);

    [Fact]
    public void AnArrayWrittenAtOneOffsetAndReadAtAnotherIsRefused() => Assert.Null(Find([Write(0, 0, Read(0, 1))]));

    [Fact]
    public void ArraysAccessedAtDifferentOffsetsMustDiffer() =>
        Assert.Equal([(Array(0), Array(1))], Find([Write(0, 0, new Binary(CilOperation.Add, Read(1, 1), Read(1, 2)))])!);

    // a[i] = 0; b[i + 1] = 0: each store finds the other, and the pair is tested once.
    [Fact]
    public void TwoStoresAreOnePair() => Assert.Single(Find([Write(0, 0, Zero), Write(1, 1, Zero)])!);

    // sum += b[i]; a[i] = 0 needs a and b to differ, as the vector loop stores first; a[i] = 0; sum += b[i] does not.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AFoldsElementReadBeforeAStoreMustBeAnothers(int storesBefore, bool differ) =>
        Assert.Equal(differ ? [(Array(0), Array(1))] : [], Find([Write(0, 0, Zero)], [new(5, CilOperation.Add, Read(1, 0, storesBefore))])!);

    // The same of an element copied into a local, which is read again once the vector loop ends.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void ACopiedElementReadBeforeAStoreMustBeAnothers(int storesBefore, bool differ) =>
        Assert.Equal(differ ? [(Array(0), Array(1))] : [], Find([Write(0, 0, Zero)], copies: [Read(1, 0, storesBefore)])!);

    // A fold's element at another offset than a store's.
    [Fact]
    public void AFoldsElementAtAnotherOffsetMustBeAnothers() =>
        Assert.Equal([(Array(0), Array(1))], Find([Write(0, 0, Zero)], [new(5, CilOperation.Add, Read(1, 1, storesBefore: 1))])!);

    // x = b[i]; a[i] = 0; c[i] = x needs a and b to differ, as the vector loop reads b just before it stores into c;
    // a[i] = 0; c[i] = b[i] does not.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void AnElementStoredPastAnotherStoreMustBeAnothers(int storesBefore, bool differ) =>
        Assert.Equal(differ ? [(Array(0), Array(1))] : [], Find([Write(0, 0, Zero), Write(2, 0, Read(1, 0, storesBefore))])!);

    // b[i] = a[i] + (a[i] = i): one array, named once.
    [Fact]
    public void AnElementReadBeforeItsOwnArraysStoreAndStoredAfterItIsRefused()
    {
        Assert.Null(Find([Write(0, 0, Zero), Write(1, 0, Read(0, 0))]));
        Assert.Empty(Find([Write(0, 0, Zero), Write(1, 0, Read(0, 0, storesBefore: 1))])!);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find([], null!, []));
        Assert.Throws<ArgumentNullException>(() => _finder.Find([], [], null!));
    }

    private static readonly Linear Zero = new(0, 0);

    private List<(CilInstruction, CilInstruction)>? Find(Store[] stores, Fold[]? folds = null, Element[]? copies = null) =>
        _finder.Find([.. stores], folds ?? [], copies ?? []);

    private static CilInstruction Array(int argument) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(argument));

    private static Element Read(int argument, int offset, int storesBefore = 0) => new(Array(argument), offset, Int32, StoresBefore: storesBefore);

    private static Store Write(int argument, int offset, ElementwiseNode value) => new(Array(argument), offset, Int32, value);
}
