// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// A rectangular access of two or more dimensions has its array type's rank; a rank-one rectangular array, an operand
// that is no array type and any other instruction have none.
public sealed class RectangularRankFinderTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    [Theory]
    [InlineData(CilOperation.LoadRectangularArrayElement, 2, 2)]
    [InlineData(CilOperation.StoreRectangularArrayElement, 3, 3)]
    [InlineData(CilOperation.LoadRectangularArrayElementAddress, 2, 2)]
    [InlineData(CilOperation.LoadRectangularArrayElement, 1, null)]
    [InlineData(CilOperation.LoadArrayElement, 2, null)]
    public void ARectangularAccessHasItsArraysRank(CilOperation operation, int rank, int? found) =>
        Assert.Equal(found, new RectangularRankFinder().Find(At(0, operation, new CilOperand.TypeIdentity(CliTypeIdentity.Array(Int, rank)))));

    [Fact]
    public void AnOperandThatIsNoArrayTypeHasNoRank()
    {
        var finder = new RectangularRankFinder();

        Assert.Null(finder.Find(At(0, CilOperation.LoadRectangularArrayElement, new CilOperand.TypeIdentity(Int))));
        Assert.Null(finder.Find(At(0, CilOperation.LoadRectangularArrayElement, new CilOperand.None())));
    }
}
