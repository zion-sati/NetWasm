// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class UnsignedBranchNarrowerTests
{
    // Narrows the two slots that hold the compared values, and says what they can hold after.
    private static string Narrow(IntegerRange? a, IntegerRange? b, RangeComparison relation)
    {
        var slots = new RangeSlotsBuilder([a, b]);
        return new UnsignedBranchNarrower(new BranchNarrower()).Narrow(slots, [new(a, 0), new(b, 1)], relation) ? Show(slots.Slots) : "no";
    }

    [Theory]
    [InlineData(-5, 20, 3, 9, RangeComparison.LessUnsigned, "[0,8] [3,9]")]
    [InlineData(-5, 20, 3, 9, RangeComparison.LessOrEqualUnsigned, "[0,9] [3,9]")]
    [InlineData(3, 9, -5, 20, RangeComparison.GreaterUnsigned, "[3,9] [0,8]")]
    [InlineData(3, 9, -5, 20, RangeComparison.GreaterOrEqualUnsigned, "[3,9] [0,9]")]
    // A negative value is below none that isn't, and nothing is below 0.
    [InlineData(-5, -1, 3, 9, RangeComparison.LessUnsigned, "no")]
    [InlineData(-5, 20, 0, 0, RangeComparison.LessUnsigned, "no")]
    [InlineData(-5, 20, 0, 0, RangeComparison.LessOrEqualUnsigned, "[0,0] [0,0]")]
    // The greater one may be negative, and then lies above every other.
    [InlineData(3, 9, -1, 5, RangeComparison.LessUnsigned, "[3,9] [-1,5]")]
    [InlineData(3, 9, -1, 5, RangeComparison.LessOrEqualUnsigned, "[3,9] [-1,5]")]
    [InlineData(-1, 5, 3, 9, RangeComparison.GreaterUnsigned, "[-1,5] [3,9]")]
    [InlineData(-1, 5, 3, 9, RangeComparison.GreaterOrEqualUnsigned, "[-1,5] [3,9]")]
    // Comparisons with a sign are the other narrower's.
    [InlineData(-5, 20, 3, 9, RangeComparison.Less, "[-5,8] [3,9]")]
    public void NarrowsWhatAnUnsignedTestSays(long low, long high, long otherLow, long otherHigh, object relation, string expected) =>
        Assert.Equal(expected, Narrow(R(low, high), R(otherLow, otherHigh), (RangeComparison)relation));

    [Fact]
    public void AValueThatIsNotKnownNarrowsNothing()
    {
        Assert.Equal("? [3,9]", Narrow(null, R(3, 9), RangeComparison.LessUnsigned));
        Assert.Equal("[-5,20] ?", Narrow(R(-5, 20), null, RangeComparison.LessUnsigned));
    }

    [Fact]
    public void ComparedValuesAreRequired() => Assert.Throws<ArgumentNullException>("compared",
        () => new UnsignedBranchNarrower(new BranchNarrower()).Narrow(new RangeSlotsBuilder([]), null!, RangeComparison.Less));

    // Every pair of small numbers an edge lets through stays within what the slots hold after it.
    [Fact]
    public void KeepsEveryPairTheComparisonAllows()
    {
        (RangeComparison Relation, Func<uint, uint, bool> Holds)[] relations =
        [
            (RangeComparison.LessUnsigned, static (a, b) => a < b), (RangeComparison.LessOrEqualUnsigned, static (a, b) => a <= b),
            (RangeComparison.GreaterUnsigned, static (a, b) => a > b), (RangeComparison.GreaterOrEqualUnsigned, static (a, b) => a >= b),
        ];
        IntegerRange[] ranges = [.. from low in Enumerable.Range(-2, 5) from high in Enumerable.Range(low, 3 - low) select R(low, high)];
        foreach (var (relation, holds) in relations)
        {
            foreach (var (left, right) in from left in ranges from right in ranges select (left, right))
            {
                var slots = new RangeSlotsBuilder([left, right]);
                var reached = new UnsignedBranchNarrower(new BranchNarrower()).Narrow(slots, [new(left, 0), new(right, 1)], relation);
                foreach (var (a, b) in from a in Values(left) from b in Values(right) where holds((uint)a, (uint)b) select (a, b))
                {
                    Assert.True(reached);
                    Assert.Contains(a, Values(slots.Slots[0]!.Value));
                    Assert.Contains(b, Values(slots.Slots[1]!.Value));
                }
            }
        }

        static IEnumerable<int> Values(IntegerRange range) => Enumerable.Range((int)range.Low, (int)(range.High - range.Low) + 1);
    }
}
