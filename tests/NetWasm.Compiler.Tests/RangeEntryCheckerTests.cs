// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.Tests;

// A range of instructions is entered from outside where a branch that is not in it lands on one that is.
public sealed class RangeEntryCheckerTests
{
    private readonly RangeEntryChecker _checker = new();

    // The branches at 1 and 3 land at 4; the branch at 5 lands at 0.
    private static BranchLandings Landings() => new(new Dictionary<int, ImmutableArray<int>>
    {
        [4] = [1, 3],
        [0] = [5],
    });

    [Theory]
    [InlineData(4, 5, true)]
    [InlineData(2, 5, true)]
    [InlineData(1, 4, false)]
    [InlineData(0, 1, true)]
    [InlineData(0, 6, false)]
    [InlineData(4, 6, true)]
    [InlineData(5, 7, false)]
    [InlineData(2, 2, false)]
    public void ARangeIsEnteredFromOutsideWhereABranchOutsideItLandsInIt(int start, int end, bool expected)
    {
        Assert.Equal(expected, _checker.IsEnteredFromOutside(Landings(), start, end));
    }

    // A branch inside the range that lands inside it does not count, whichever end of the range it is at.
    [Fact]
    public void ABranchInsideTheRangeThatLandsInsideItIsNotFromOutside()
    {
        var landings = new BranchLandings(new Dictionary<int, ImmutableArray<int>> { [3] = [1] });

        Assert.False(_checker.IsEnteredFromOutside(landings, 1, 4));
        Assert.True(_checker.IsEnteredFromOutside(landings, 2, 4));
    }

    [Fact]
    public void ABodyNothingLandsInIsEnteredNowhere()
    {
        Assert.False(_checker.IsEnteredFromOutside(new BranchLandings(new Dictionary<int, ImmutableArray<int>>()), 0, 9));
    }
}
