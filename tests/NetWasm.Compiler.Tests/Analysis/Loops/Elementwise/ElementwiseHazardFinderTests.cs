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
    public void ArraysAccessedAtOneOffsetMayBeTheSame() =>
        Assert.Empty(_finder.Find([new(Array(0), 0, Int32, Read(1, 0))])!);

    [Fact]
    public void AnArrayWrittenAtOneOffsetAndReadAtAnotherIsRefused() =>
        Assert.Null(_finder.Find([new(Array(0), 0, Int32, Read(0, 1))]));

    [Fact]
    public void ArraysAccessedAtDifferentOffsetsMustDiffer()
    {
        var pairs = _finder.Find([new(Array(0), 0, Int32, new Binary(CilOperation.Add, Read(1, 1), Read(1, 2)))])!;

        var (written, read) = Assert.Single(pairs);
        Assert.Equal(Array(0), written);
        Assert.Equal(Array(1), read);
    }

    // a[i] = 0; b[i + 1] = 0: each store finds the other, and the pair is tested once.
    [Fact]
    public void TwoStoresAreOnePair() =>
        Assert.Single(_finder.Find([new(Array(0), 0, Int32, new Linear(0, 0)), new(Array(1), 1, Int32, new Linear(0, 0))])!);

    [Fact]
    public void RejectsMissingStores() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!));

    private static CilInstruction Array(int argument) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(argument));

    private static Element Read(int argument, int offset) => new(Array(argument), offset, Int32);
}
