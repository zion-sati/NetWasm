// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.LocalValues;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

public sealed class HeldValueJoinerTests
{
    private static readonly HeldValueJoiner Joiner = new();

    private static ImmutableArray<HeldValue> Held(params (int Class, int Offset)[] values) => [.. values.Select(static value => new HeldValue(value.Class, value.Offset))];

    [Fact]
    public void AConstantBothWaysStaysOne() =>
        Assert.Equal(Held((HeldValue.Constant, 3)), Joiner.Join(Held((HeldValue.Constant, 3)), Held((HeldValue.Constant, 3))));

    [Fact]
    public void ConstantsThatDifferKeepTheirDistance() => Assert.Equal(Held((0, 0), (0, 1)),
        Joiner.Join(Held((HeldValue.Constant, 3), (HeldValue.Constant, 4)), Held((HeldValue.Constant, 7), (HeldValue.Constant, 8))));

    [Fact]
    public void AConstantOneWayIsNone() => Assert.Equal(Held((0, 0)), Joiner.Join(Held((HeldValue.Constant, 3)), Held((9, 3))));

    [Fact]
    public void ADistanceThatDiffersSplitsTheClass() =>
        Assert.Equal(Held((0, 0), (1, 0)), Joiner.Join(Held((5, 0), (5, 1)), Held((9, 0), (9, 2))));

    [Fact]
    public void OneClassOneWaySplitsIntoTheOtherWaysClasses() =>
        Assert.Equal(Held((0, 0), (1, 0), (0, 4)), Joiner.Join(Held((5, 0), (5, 0), (5, 4)), Held((8, 0), (9, 0), (8, 4))));

    [Fact]
    public void ClassesAreNamedAfterTheirFirstLocal()
    {
        var held = Held((40, 3), (41, 0), (40, 5));

        Assert.Equal(Held((0, 0), (1, 0), (0, 2)), Joiner.Join(held, held));
    }

    [Fact]
    public void AClassNamedAfterALocalInItBothWaysKeepsItsName()
    {
        var held = Held((1, 7), (1, 0), (2, 0));

        Assert.Equal(held, Joiner.Join(held, held));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(0, 1)]
    public void AClassWhoseLocalLeftItOneWayGetsAnother(int leftFor, int offset)
    {
        var together = Held((0, 0), (0, 0));
        var apart = Held((leftFor, offset), (0, 0));

        Assert.Equal(Held((0, 0), (1, 0)), Joiner.Join(together, apart));
        Assert.Equal(Held((0, 0), (1, 0)), Joiner.Join(apart, together));
    }

    [Fact]
    public void ADistanceWraps()
    {
        var held = Held((5, int.MaxValue), (5, int.MinValue));

        Assert.Equal(Held((0, 0), (0, 1)), Joiner.Join(held, held));
        Assert.Equal(Held((0, 0), (0, 1)), Joiner.Join(held, Held((6, 1), (6, 2))));
    }
}
